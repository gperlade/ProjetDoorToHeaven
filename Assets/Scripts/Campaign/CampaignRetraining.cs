using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Skills;

namespace DoorToHeaven.Campaign
{
    /// <summary>Pourquoi un soldat ne peut pas être réentraîné.</summary>
    public enum RetrainCheck
    {
        Ok,
        /// <summary>Rien à oublier (aucune compétence choisie), ou plus en service : le bouton n'est pas montré.</summary>
        NotOffered,
        /// <summary>Blessé, ou en expédition.</summary>
        NotAvailable,
        NoRoom,
        NotEnoughMoney
    }

    /// <summary>Réglages du réentraînement (étape 148), créés par CampaignSettings.RetrainRules.</summary>
    public sealed class RetrainRules
    {
        public int Cost = 20000;
        /// <summary>Jours de repos à prendre ensuite, ajoutés à sa fatigue (étape 86).</summary>
        public int RestDays = 5;
    }

    /// <summary>
    /// Réentraînement (étape 148), logique pure et testable, comme au centre d'entraînement de XCOM 2 : un soldat oublie les compétences choisies
    /// à ses promotions, et les choisit à nouveau. Grade, expérience, décorations, gène et séquelles ne changent pas ; les points de tactique
    /// dépensés pour lui (étape 114) sont rendus, car sa nouvelle spécialisation peut être l'autre.
    /// </summary>
    public static class CampaignRetraining
    {
        public static RetrainCheck Check(CampaignState state, SoldierRecord soldier, RetrainRules rules, ProgressionRules progression, TechnologyRules technology)
        {
            if (state == null || rules == null || soldier == null || !soldier.IsInService || soldier.skills == null || soldier.skills.Count == 0
                || !CampaignProgression.HasSkillTree(soldier, progression))
            {
                return RetrainCheck.NotOffered;
            }
            if (!soldier.IsAvailable)
            {
                return RetrainCheck.NotAvailable;
            }
            if (!CampaignTactics.HasRoom(state, technology))
            {
                return RetrainCheck.NoRoom;
            }
            return state.budget >= rules.Cost ? RetrainCheck.Ok : RetrainCheck.NotEnoughMoney;
        }

        /// <summary>Il oublie tout : ses promotions attendent de nouveau un choix.</summary>
        public static RetrainCheck TryRetrain(CampaignState state, SoldierRecord soldier, RetrainRules rules, ProgressionRules progression,
            TechnologyRules technology, FatigueRules fatigue)
        {
            RetrainCheck check = Check(state, soldier, rules, progression, technology);
            if (check != RetrainCheck.Ok)
            {
                return check;
            }
            state.budget -= rules.Cost;
            state.tacticsPoints += GetRefund(soldier, progression);
            soldier.skills.Clear();
            soldier.extraSkills?.Clear();
            if (fatigue != null && fatigue.IsEnabled)
            {
                soldier.fatigueHours = Math.Min(Math.Max(fatigue.MaxHours, soldier.fatigueHours),
                    soldier.fatigueHours + Math.Max(0, rules.RestDays) * BaseConstruction.HoursPerDay);
            }
            return RetrainCheck.Ok;
        }

        /// <summary>Points de tactique rendus à l'équipe : le prix de chaque compétence apprise en plus.</summary>
        public static int GetRefund(SoldierRecord soldier, ProgressionRules progression)
        {
            IReadOnlyList<SkillTreeNode> tree = CampaignProgression.GetSkillTree(soldier, progression);
            int points = 0;
            foreach (string id in soldier?.extraSkills ?? new List<string>())
            {
                SkillTreeNode node = SkillTreeRules.FindNode(tree, id);
                points += node != null ? CampaignTactics.GetCost(node.rank) : 0;
            }
            return points;
        }

        /// <summary>Ligne sous le détail d'une compétence : ce que fait le bouton, et ce qui l'empêche.</summary>
        public static string FormatDetails(SoldierRecord soldier, RetrainCheck check, RetrainRules rules, ProgressionRules progression)
        {
            if (check == RetrainCheck.NotOffered || rules == null)
            {
                return string.Empty;
            }
            int refund = GetRefund(soldier, progression);
            string text = $"Réentraîner : ses {(soldier.skills.Count > 1 ? soldier.skills.Count + " compétences sont" : "compétence est")} à choisir de nouveau"
                + (rules.RestDays > 0 ? $", contre {rules.RestDays} jours de repos." : ".")
                + (refund > 0 ? $" {CampaignTactics.FormatPoints(refund)} rendu{(refund > 1 ? "s" : string.Empty)}." : string.Empty);
            switch (check)
            {
                case RetrainCheck.NoRoom: return text + " Il faut un centre d'entraînement en service.";
                case RetrainCheck.NotEnoughMoney: return text + " Budget insuffisant.";
                case RetrainCheck.NotAvailable: return text + " Il n'est pas disponible.";
                default: return text;
            }
        }
    }
}
