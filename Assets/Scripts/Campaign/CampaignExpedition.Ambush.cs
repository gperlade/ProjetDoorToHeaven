using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Maps;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>Monde où une expédition est tombée dans une embuscade (étape 122) : la « destination » du combat, sans adresse à composer.</summary>
    public sealed class AmbushDestination : IGateDestination
    {
        public AmbushDestination(ExpeditionOffer offer)
        {
            Designation = offer != null ? offer.world : string.Empty;
            Description = offer != null ? offer.description : string.Empty;
        }

        public string Designation { get; }
        public string Description { get; }
        public int[] Address => Array.Empty<int>();
        public string SceneName => string.Empty;
    }

    /// <summary>
    /// Embuscade au retour d'une expédition (étape 122). Comme dans les opérations secrètes de XCOM 2, le joueur choisit : jouer le combat avec
    /// ces deux soldats, ou les laisser fuir en abandonnant ce qu'ils rapportaient. Tant qu'il n'a pas choisi, la nouvelle reste à l'écran et
    /// le temps est arrêté.
    /// </summary>
    public static partial class CampaignExpedition
    {
        public const string FightLabel = "COMBATTRE";
        public const string AbandonLabel = "TOUT ABANDONNER";

        /// <summary>Vrai entre l'embuscade et sa fin (décision prise, ou combat terminé).</summary>
        public static bool IsAmbushed(CampaignState state) => state?.expedition != null && state.expedition.ambushed;

        /// <summary>Vrai si la première nouvelle à lire est une embuscade à jouer ou à fuir.</summary>
        public static bool IsAmbushDecision(CampaignState state)
        {
            return IsAmbushed(state) && !state.missionInProgress && state.storyNews != null && state.storyNews.Count > 0
                && state.storyNews[0].type == StoryNewsType.ExpeditionAmbush;
        }

        private static void BeginAmbush(CampaignState state)
        {
            state.expedition.ambushed = true;
            AddNews(state, StoryNewsType.ExpeditionAmbush, string.Empty);
        }

        /// <summary>TOUT ABANDONNER : ils rentrent sans rien, et l'un d'eux est blessé.</summary>
        public static bool AbandonAmbush(CampaignState state, StoryRules story, Random random = null)
        {
            if (!IsAmbushed(state) || state.missionInProgress)
            {
                return false;
            }
            RemoveAmbushNews(state);
            Return(state, story?.Expedition ?? new ExpeditionRules(), story, random ?? SharedRandom, ReturnKind.Fled);
            return true;
        }

        /// <summary>
        /// COMBATTRE : retourne les soldats de l'équipe, de nouveau disponibles pour une mission. L'expédition reste en attente jusqu'au rapport
        /// de cette mission (ApplyMission).
        /// </summary>
        public static List<int> StartAmbush(CampaignState state)
        {
            var team = new List<int>();
            if (!IsAmbushed(state) || state.missionInProgress)
            {
                return team;
            }
            RemoveAmbushNews(state);
            foreach (SoldierRecord soldier in TakeBackTeam(state))
            {
                team.Add(soldier.id);
            }
            return team;
        }

        /// <summary>COMBATTRE, dans le jeu : sauvegarde de départ, puis chargement du combat. L'équipe se bat avec ce qu'elle a emporté.</summary>
        public static bool LaunchAmbush(CampaignSettings settings)
        {
            CampaignState state = CampaignSession.Current;
            if (settings == null || !IsAmbushed(state))
            {
                return false;
            }
            var destination = new AmbushDestination(state.expedition.active);
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, settings, destination);
            List<int> team = StartAmbush(state);
            if (team.Count == 0)
            {
                Debug.LogWarning("[CampaignExpedition] Embuscade sans équipe : elle est annulée.");
                Clear(state.expedition);
                return false;
            }
            string scene = settings.GetMissionScene(destination);
            CampaignSession.BeginMission(team, destination.Designation, scene, plan);
            if (!CampaignSession.Checkpoint(SaveTrigger.MissionStart, settings, destination.Designation))
            {
                Debug.LogWarning("[CampaignExpedition] La sauvegarde du départ en mission a échoué.");
            }
            SceneManager.LoadScene(scene);
            return true;
        }

        /// <summary>Fin du combat : au moins un soldat rentré rapporte ce qu'ils étaient allés chercher. L'expérience est celle de la mission.</summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, Random random = null)
        {
            if (!IsAmbushed(state) || report == null || report.missionType != MissionType.Ambush)
            {
                return;
            }
            ExpeditionRules rules = story?.Expedition ?? new ExpeditionRules();
            ExpeditionState expedition = state.expedition;
            ExpeditionTemplate template = rules.Find(expedition.active.type);
            var back = new List<SoldierRecord>();
            foreach (int id in expedition.team)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier != null && soldier.IsAlive && soldier.status != SoldierStatus.Captured)
                {
                    back.Add(soldier);
                }
            }
            var text = new StringBuilder();
            if (!report.victory || back.Count == 0)
            {
                text.Append($"L'expédition sur {expedition.active.world} est perdue, et ce qu'elle rapportait avec elle.");
            }
            else
            {
                text.Append($"{JoinNames(back)} {(back.Count > 1 ? "sont sortis" : "est sorti")} vivant{(back.Count > 1 ? "s" : string.Empty)} de l'embuscade "
                    + $"sur {expedition.active.world}, sans rien lâcher de ce {(back.Count > 1 ? "qu'ils étaient allés" : "que l'équipe était allée")} chercher.");
                if (template != null)
                {
                    text.Append($"\n\n<b>{template.title}</b> : {ApplyReward(state, template, rules, story, random ?? SharedRandom)}");
                    if (template.type == ExpeditionType.Training && rules.Progression != null)
                    {
                        AppendExperience(state, back, template.amount, rules, random ?? SharedRandom, text);
                    }
                }
            }
            Clear(expedition);
            AddNews(state, StoryNewsType.ExpeditionBack, text.ToString());
        }

        private static void RemoveAmbushNews(CampaignState state)
        {
            state.storyNews?.RemoveAll(news => news.type == StoryNewsType.ExpeditionAmbush);
        }

        /// <summary>« Alpha et Bravo rentraient de G4K-731 avec +8 naquadah… », et ce que chaque choix entraîne.</summary>
        private static string FormatAmbush(CampaignState state, StoryRules story)
        {
            ExpeditionState expedition = state?.expedition;
            if (expedition == null)
            {
                return string.Empty;
            }
            var team = new List<SoldierRecord>();
            foreach (int id in expedition.team)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier != null)
                {
                    team.Add(soldier);
                }
            }
            ExpeditionTemplate template = (story?.Expedition ?? new ExpeditionRules()).Find(expedition.active.type);
            string goal = template != null ? $" (<b>{template.title}</b> : {FormatReward(template)})" : string.Empty;
            return $"{JoinNames(team)} {(team.Count > 1 ? "rentraient" : "rentrait")} de {expedition.active.world}{goal}. Des Jaffas les attendaient "
                + "entre eux et la porte. " + (team.Count > 1 ? "Ils ont vu le piège à temps, et ne sont pas encore repérés" : "Le piège a été vu à temps") + ".\n\n"
                + $"<b>{FightLabel}</b> : jouer le combat avec {(team.Count > 1 ? "ces soldats" : "ce soldat")} et l'équipement emporté. Il suffit d'atteindre la porte. "
                + "S'ils rentrent, ils gardent tout ; s'ils tombent, ils sont perdus.\n\n"
                + $"<b>{AbandonLabel}</b> : ils s'enfuient sans rien rapporter, et l'un d'eux est blessé.";
        }
    }
}
