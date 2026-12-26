using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;

namespace DoorToHeaven.Campaign
{
    /// <summary>Peut-on apprendre cette compétence ? Sinon, pourquoi.</summary>
    public enum LearnCheck
    {
        Ok = 0,
        /// <summary>Déjà acquise, grade pas encore atteint, ou de l'autre spécialisation : rien à proposer.</summary>
        NotOffered = 1,
        NoRoom = 2,
        NotEnoughPoints = 3,
        /// <summary>Le soldat n'est pas à la base.</summary>
        Away = 4
    }

    /// <summary>
    /// Points de tactique (étape 114), comme les points de compétence de XCOM 2 : l'escouade en gagne par ses faits d'armes, et les dépense dans
    /// la fiche d'un soldat pour lui apprendre une compétence qu'il avait laissée de côté. Il faut un centre d'entraînement.
    /// </summary>
    public static class CampaignTactics
    {
        /// <summary>Prix d'une compétence du premier rang, et supplément par rang suivant.</summary>
        public const int BaseCost = 6;
        public const int CostPerRank = 2;

        public static int GetCost(int rank) => BaseCost + CostPerRank * Math.Max(0, rank - 1);

        public static string FormatPoints(int points) => points + (points > 1 ? " points" : " point") + " de tactique";

        /// <summary>Retour de mission : les faits d'armes du combat, complétés par ceux qui se jugent à la fin, deviennent des points.</summary>
        internal static void ApplyMission(CampaignState state, MissionReport report)
        {
            if (state == null || report == null)
            {
                return;
            }
            if (report.capturedEnemies.Count > 0)
            {
                report.feats |= TacticalFeat.Capture;
            }
            if (IsUntouched(report))
            {
                report.feats |= TacticalFeat.Untouched;
            }
            state.tacticsPoints += FeatRules.Count(report.feats);
        }

        /// <summary>Victoire, et personne n'a perdu un point de vie.</summary>
        internal static bool IsUntouched(MissionReport report)
        {
            if (!report.victory || report.sentSoldierIds.Count < FeatRules.MinUntouchedSquad || report.deadSoldierIds.Count > 0
                || report.capturedSoldierIds.Count > 0)
            {
                return false;
            }
            foreach (SoldierMissionResult result in report.soldierResults)
            {
                if (result.downed || result.missingHealth > 0)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>« Faits d'armes : Embuscade, Prise de flanc (+2 points de tactique) », ou vide.</summary>
        public static string FormatReport(MissionReport report)
        {
            int points = report != null ? FeatRules.Count(report.feats) : 0;
            return points == 0 ? string.Empty : $"Faits d'armes : {FeatRules.FormatList(report.feats)} (+{FormatPoints(points)})";
        }

        /// <summary>Vrai s'il y a un centre d'entraînement en service.</summary>
        public static bool HasRoom(CampaignState state, TechnologyRules technology)
        {
            return state != null && technology != null && CampaignResearch.CountActiveRooms(state, RoomType.TrainingCenter, technology) > 0;
        }

        /// <summary>Compétence laissée de côté à une promotion déjà faite, du tronc commun ou de sa spécialisation.</summary>
        public static bool IsOffered(SoldierRecord soldier, SkillTreeNode node, ProgressionRules rules)
        {
            IReadOnlyList<SkillTreeNode> tree = CampaignProgression.GetSkillTree(soldier, rules);
            if (node == null || tree == null || soldier.skills == null || node.rank > soldier.skills.Count || CampaignProgression.Knows(soldier, node.id))
            {
                return false;
            }
            return node.branch == 0 || node.branch == SkillTreeRules.GetSpecializationBranch(tree, soldier.skills);
        }

        public static LearnCheck Check(CampaignState state, SoldierRecord soldier, SkillTreeNode node, ProgressionRules rules, TechnologyRules technology)
        {
            if (state == null || soldier == null || !soldier.IsInService || !IsOffered(soldier, node, rules))
            {
                return LearnCheck.NotOffered;
            }
            if (soldier.status == SoldierStatus.Away)
            {
                return LearnCheck.Away;
            }
            if (!HasRoom(state, technology))
            {
                return LearnCheck.NoRoom;
            }
            return state.tacticsPoints >= GetCost(node.rank) ? LearnCheck.Ok : LearnCheck.NotEnoughPoints;
        }

        /// <summary>Le soldat apprend cette compétence tout de suite, contre des points de tactique.</summary>
        public static LearnCheck TryLearn(CampaignState state, SoldierRecord soldier, string nodeId, ProgressionRules rules, TechnologyRules technology)
        {
            SkillTreeNode node = SkillTreeRules.FindNode(CampaignProgression.GetSkillTree(soldier, rules), nodeId);
            LearnCheck check = Check(state, soldier, node, rules, technology);
            if (check == LearnCheck.Ok)
            {
                state.tacticsPoints -= GetCost(node.rank);
                soldier.extraSkills ??= new List<string>();
                soldier.extraSkills.Add(node.id);
            }
            return check;
        }

        /// <summary>« Il faut un centre d'entraînement en service. », ou vide.</summary>
        public static string FormatCheck(LearnCheck check, int missingPoints)
        {
            switch (check)
            {
                case LearnCheck.NoRoom: return "Il faut un centre d'entraînement en service.";
                case LearnCheck.NotEnoughPoints: return $"Il manque {FormatPoints(missingPoints)}.";
                case LearnCheck.Away: return "Il n'est pas à la base.";
                default: return string.Empty;
            }
        }

        /// <summary>Vrai s'il y a de quoi payer n'importe quelle compétence, et quelqu'un pour l'apprendre (liste À FAIRE).</summary>
        public static bool ShouldRemind(CampaignState state, ProgressionRules rules, TechnologyRules technology)
        {
            if (state == null || rules == null || state.tacticsPoints < GetCost(rules.MaxRank) || !HasRoom(state, technology))
            {
                return false;
            }
            foreach (SoldierRecord soldier in state.soldiers)
            {
                IReadOnlyList<SkillTreeNode> tree = CampaignProgression.GetSkillTree(soldier, rules);
                for (int i = 0; tree != null && i < tree.Count; i++)
                {
                    if (Check(state, soldier, tree[i], rules, technology) == LearnCheck.Ok)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
