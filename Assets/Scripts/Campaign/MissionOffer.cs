using System.Collections.Generic;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Ce qu'une mission peut rapporter (étape 168), logique pure et testable : écrit dans la fenêtre de la porte, avant le départ. Les nombres
    /// viennent des mêmes réglages que les récompenses données au retour (MissionRewards et les systèmes de chaque destination spéciale).
    /// </summary>
    public static class MissionOffer
    {
        /// <summary>« une nouvelle adresse, 40 000 $ » ; vide sans destination, ou pour la carte de test.</summary>
        public static string Format(CampaignState state, IGateDestination destination, MissionRewardRules rewards, StoryRules story)
        {
            if (state == null || destination == null || MissionPlanner.UsesTestMap(destination))
            {
                return string.Empty;
            }
            rewards ??= MissionRewardRules.Default;
            if (CampaignFinale.IsFinale(state, story, destination.Designation))
            {
                return "la fin de la guerre"; // la campagne s'arrête là : le reste ne servirait plus
            }
            var parts = new List<string>(6);
            AddSpecial(parts, state, destination.Designation, story);
            bool captive = CampaignCaptivity.Find(state, destination.Designation) != null;
            bool infested = CampaignReplicators.IsTarget(state, destination.Designation);
            // La mission de l'histoire retarde l'invasion par son chapitre, pas par son objectif (CampaignStory.ApplyMission).
            bool chapter = CampaignStory.IsStoryDestination(state, story, destination.Designation);
            bool delays = !infested && !chapter && story != null && story.SabotageReduction > 0;
            AddObjective(parts, MissionAssignment.GetType(state, destination), rewards, captive, delays && IsInvasionSeen(state, story));
            if (chapter)
            {
                parts.Add(CampaignStory.GetCurrent(state, story).InvasionReduction > 0 && IsInvasionSeen(state, story)
                    ? "la suite de l'histoire, l'invasion prend du retard" : "la suite de l'histoire");
            }
            return string.Join(", ", parts);
        }

        /// <summary>Ce que donne l'objectif, quelle que soit la destination.</summary>
        private static void AddObjective(List<string> parts, MissionType type, MissionRewardRules rewards, bool captive, bool invasion)
        {
            switch (type)
            {
                case MissionType.Recovery:
                    parts.Add("une nouvelle adresse");
                    AddMoney(parts, rewards.RecoveryMoney);
                    break;
                case MissionType.Rescue:
                    parts.Add(captive ? "notre soldat rentre à la base" : "le prisonnier rejoint nos rangs");
                    break;
                case MissionType.Sabotage:
                    AddMoney(parts, rewards.SabotageMoney);
                    AddConfidence(parts, rewards.SabotageConfidence);
                    if (invasion)
                    {
                        parts.Add("l'invasion prend du retard");
                    }
                    break;
                case MissionType.Capture:
                    AddMoney(parts, rewards.CaptureMoney);
                    AddConfidence(parts, rewards.CaptureConfidence);
                    parts.Add("la moitié de l'argent si le chef est tué");
                    break;
                case MissionType.Escort:
                    AddMoney(parts, rewards.EscortMoney);
                    parts.Add("l'amitié du peuple de l'émissaire");
                    break;
                case MissionType.Study:
                    StudySettings study = rewards.Study ?? new StudySettings();
                    parts.Add($"{CampaignRules.FormatBudget(study.moneyPerSlab)} et {study.labDaysPerSlab} j de laboratoire par dalle lue, même après un repli");
                    break;
                case MissionType.Elimination:
                    parts.Add("les armes et les minerais de tous les ennemis");
                    break;
            }
        }

        /// <summary>Ce que la destination elle-même ajoute : appel à l'aide, vaisseau, épave, avant-poste, Trust, Réplicateurs, opération ennemie.</summary>
        private static void AddSpecial(List<string> parts, CampaignState state, string designation, StoryRules story)
        {
            if (CampaignDistress.IsDistress(state, designation))
            {
                DistressRules rules = story?.Distress ?? new DistressRules();
                AddMaterials(parts, rules.GiftNaquadah, rules.GiftTrinium);
                AddConfidence(parts, rules.SavedConfidence);
                parts.Add("un traité avec ce monde");
            }
            else if (CampaignOperations.IsTarget(state, designation))
            {
                parts.Add("l'opération ennemie est annulée");
                AddConfidence(parts, (story?.Operations ?? new OperationRules()).StoppedConfidence);
            }
            else if (CampaignTrails.IsTarget(state, designation))
            {
                parts.Add(state.trail.step + 1 < state.trail.stepCount ? "la suite de la piste" : "la récompense de la piste");
            }
            else if (CampaignShips.IsShip(state, designation))
            {
                ShipRules rules = story?.Ships ?? new ShipRules();
                AddMaterials(parts, rules.Naquadah, rules.Trinium);
                if (story?.Prometheus != null && (state.prometheus == null || !state.prometheus.engine))
                {
                    parts.Add("un hyperpropulseur"); // étape 164 : pour les moteurs du Prométhée
                }
            }
            else if (CampaignAirspace.IsWreck(state, designation))
            {
                AirspaceRules rules = story?.Airspace ?? new AirspaceRules();
                AddMaterials(parts, rules.WreckNaquadah, rules.WreckTrinium);
                parts.Add($"{rules.WreckLabDays} j de laboratoire");
            }
            else if (CampaignOutpost.IsTarget(state, designation))
            {
                parts.Add("l'E2PZ des Anciens");
            }
            else if (CampaignTrust.IsTarget(state, designation))
            {
                TrustRules rules = story?.Trust ?? new TrustRules();
                bool headquarters = CampaignTrust.IsHeadquarters(state, rules);
                AddMoney(parts, headquarters ? rules.HeadquartersMoney : rules.CellMoney);
                if (state.trust != null && state.trust.stolenMoney > 0)
                {
                    parts.Add($"l'argent volé ({CampaignRules.FormatBudget(state.trust.stolenMoney)})");
                }
                AddConfidence(parts, headquarters ? rules.HeadquartersConfidence : rules.CellConfidence);
            }
            else if (CampaignReplicators.IsTarget(state, designation))
            {
                AddMaterials(parts, 0, (story?.Replicators ?? new ReplicatorRules()).Trinium);
                parts.Add("l'essaim recule");
            }
        }

        /// <summary>L'invasion n'est annoncée au joueur qu'une fois sa jauge commencée.</summary>
        private static bool IsInvasionSeen(CampaignState state, StoryRules story) => story != null && CampaignStory.GetSegments(state, story) > 0;

        private static void AddMoney(List<string> parts, long money)
        {
            if (money > 0)
            {
                parts.Add(CampaignRules.FormatBudget(money));
            }
        }

        private static void AddConfidence(List<string> parts, int confidence)
        {
            if (confidence > 0)
            {
                parts.Add($"confiance +{confidence}");
            }
        }

        private static void AddMaterials(List<string> parts, int naquadah, int trinium)
        {
            string text = CampaignMaterials.Format(naquadah, trinium);
            if (text.Length > 0)
            {
                parts.Add(text);
            }
        }
    }
}
