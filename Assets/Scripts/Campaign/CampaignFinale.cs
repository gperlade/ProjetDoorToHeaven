using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>Aides de nos alliés pour le dernier assaut (étape 165). Les valeurs sont sauvegardées avec la mission : ne pas les renuméroter.</summary>
    [Flags]
    public enum FinaleHelp
    {
        None = 0,
        /// <summary>Tok'ra : le bouclier personnel de Montu commence à moitié vide.</summary>
        Tokra = 1,
        /// <summary>Jaffas libres : un groupe de gardes en moins.</summary>
        FreeJaffa = 2,
        /// <summary>Asgard : un point d'armure de plus pour chaque soldat.</summary>
        Asgard = 4,
        /// <summary>Mondes alliés par traité : une grenade de plus.</summary>
        Worlds = 8
    }

    /// <summary>
    /// Le dernier assaut (étape 165), logique pure et testable : tout ce que la campagne a construit compte dans la mission finale. Chaque allié assez
    /// proche apporte une aide, le Prométhée (étape 164) coupe les renforts. Le joueur voit la liste avant de partir, avec ce qui manque.
    /// </summary>
    public static class CampaignFinale
    {
        /// <summary>Palier d'alliance demandé, et nombre de traités.</summary>
        public const int AllianceLevel = 2;
        public const int Treaties = 3;
        private const string ReadyColor = "#8CFF8C";
        private const string MissingColor = "#9A9A9A";

        /// <summary>Le dernier chapitre est en cours, et c'est une mission.</summary>
        public static bool IsLastChapter(CampaignState state, StoryRules rules)
        {
            return rules != null && state != null && state.storyChapter == rules.Chapters.Count - 1 && CampaignStory.GetDestination(state, rules) != null;
        }

        /// <summary>Cette adresse est celle de la mission finale.</summary>
        public static bool IsFinale(CampaignState state, StoryRules rules, string designation)
        {
            return IsLastChapter(state, rules) && CampaignStory.IsStoryDestination(state, rules, designation);
        }

        public static FinaleHelp GetHelp(CampaignState state)
        {
            FinaleHelp help = FinaleHelp.None;
            help |= CampaignAlliances.GetLevel(state, AllyFaction.Tokra) >= AllianceLevel ? FinaleHelp.Tokra : FinaleHelp.None;
            help |= CampaignAlliances.GetLevel(state, AllyFaction.FreeJaffa) >= AllianceLevel ? FinaleHelp.FreeJaffa : FinaleHelp.None;
            help |= CampaignAlliances.GetLevel(state, AllyFaction.Asgard) >= AllianceLevel ? FinaleHelp.Asgard : FinaleHelp.None;
            help |= CampaignTreaties.Count(state) >= Treaties ? FinaleHelp.Worlds : FinaleHelp.None;
            return help;
        }

        /// <summary>Écrit les aides dans la mission finale. Peut être rappelé avant le départ.</summary>
        public static void PreparePlan(CampaignState state, StoryRules rules, IGateDestination destination, MissionPlan plan)
        {
            if (plan != null && destination != null)
            {
                plan.finaleHelp = IsFinale(state, rules, destination.Designation) ? GetHelp(state) : FinaleHelp.None;
            }
        }

        /// <summary>Jaffas libres : le dernier groupe de gardes est occupé ailleurs. Celui de la salle du trône (le premier) reste toujours.</summary>
        public static void Apply(MapGenerationSettings settings, MissionPlan plan)
        {
            if (settings == null || plan == null || (plan.finaleHelp & FinaleHelp.FreeJaffa) == 0 || settings.EnemyGroups.Count < 3)
            {
                return;
            }
            int last = settings.EnemyGroups.Count - 1;
            settings.EnemyGroups.RemoveAt(last);
            if (settings.GroupBehaviors != null && settings.GroupBehaviors.Count > last)
            {
                settings.GroupBehaviors.RemoveAt(last);
            }
        }

        /// <summary>Tok'ra : un bouclier personnel (celui de Montu) commence à moitié vide.</summary>
        public static void WeakenShield(GameObject enemy, bool isUnique, MissionPlan plan)
        {
            if (isUnique && (plan.finaleHelp & FinaleHelp.Tokra) != 0 && enemy.TryGetComponent(out UnitEnemyType type))
            {
                type.WeakenShield(50);
            }
        }

        /// <summary>Asgard et mondes alliés : ce que chaque soldat reçoit avant de partir.</summary>
        public static void CollectModifiers(MissionPlan plan, List<SkillModifier> modifiers)
        {
            if (plan == null)
            {
                return;
            }
            if ((plan.finaleHelp & FinaleHelp.Asgard) != 0)
            {
                modifiers.Add(new SkillModifier(PerkType.Armor, 1));
            }
            if ((plan.finaleHelp & FinaleHelp.Worlds) != 0)
            {
                modifiers.Add(new SkillModifier(PerkType.Grenades, 1));
            }
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>Aides acquises, sur cinq.</summary>
        public static int CountReady(CampaignState state, StoryRules rules)
        {
            FinaleHelp help = GetHelp(state);
            int count = rules?.Prometheus != null && CampaignPrometheus.IsArmed(state) ? 1 : 0;
            for (int bit = 1; bit <= (int)FinaleHelp.Worlds; bit <<= 1)
            {
                count += ((int)help & bit) != 0 ? 1 : 0;
            }
            return count;
        }

        /// <summary>Une ligne par allié : en vert ce qu'il apporte, en gris ce qu'il faudrait pour le convaincre.</summary>
        public static string FormatSupports(CampaignState state, StoryRules rules)
        {
            FinaleHelp help = GetHelp(state);
            int treaties = CampaignTreaties.Count(state);
            var lines = new List<string>
            {
                Format("Tok'ra", (help & FinaleHelp.Tokra) != 0, "le bouclier de Montu est saboté, il commence à moitié vide", FormatLevel(state, AllyFaction.Tokra)),
                Format("Jaffas libres", (help & FinaleHelp.FreeJaffa) != 0, "ils attaquent les hangars, un groupe de gardes en moins", FormatLevel(state, AllyFaction.FreeJaffa)),
                Format("Asgard", (help & FinaleHelp.Asgard) != 0, "un champ de protection, +1 armure pour chaque soldat", FormatLevel(state, AllyFaction.Asgard)),
                Format("Mondes alliés", (help & FinaleHelp.Worlds) != 0, "une grenade de plus pour ceux qui en portent", (treaties == 0 ? "aucun traité signé" : treaties == 1 ? "1 traité signé" : treaties + " traités signés") + $", il en faut {Treaties}")
            };
            if (rules?.Prometheus != null)
            {
                lines.Add(Format("Prométhée", CampaignPrometheus.IsArmed(state), "aucun renfort n'arrivera à bord", "son armement n'est pas terminé"));
            }
            return string.Join("\n", lines);
        }

        private static string Format(string name, bool ready, string gift, string missing)
        {
            return ready ? $"<color={ReadyColor}><b>{name}</b> : {gift}</color>" : $"<color={MissingColor}><b>{name}</b> : {missing}</color>";
        }

        private static string FormatLevel(CampaignState state, AllyFaction faction)
        {
            return $"palier {CampaignAlliances.GetLevel(state, faction)} de l'alliance, il faut le palier {AllianceLevel}";
        }

        /// <summary>Annonce de la fenêtre de la porte : « DERNIÈRE MISSION — réussie, elle termine la campagne », puis les aides.</summary>
        public static string FormatDestination(CampaignState state, StoryRules rules)
        {
            int total = rules?.Prometheus != null ? 5 : 4;
            return $"<b>DERNIÈRE MISSION</b> — réussie, elle termine la campagne\nAlliés qui nous aident : {CountReady(state, rules)} sur {total} (voir JOURNAL)";
        }

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.Finale;

        public static string FormatNewsTitle() => "LE DERNIER ASSAUT";

        public static string FormatNewsBody(CampaignState state, StoryRules rules)
        {
            return "Nous savons où est Montu. Un message est parti vers tous ceux que nous avons aidés depuis le premier jour. Voici les réponses :\n\n"
                + FormatSupports(state, rules)
                + "\n\nRéussie, cette mission <b>termine la campagne</b>. Tant que la flotte ne part pas, rien n'oblige à y aller demain : "
                + "une alliance, un traité ou un vaisseau de plus peuvent tout changer. La liste reste dans le JOURNAL.";
        }
    }
}
