using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Réglages des séquelles (étape 96), créés par CampaignSettings et rangés dans MedicalRules.</summary>
    public sealed class TraumaRules
    {
        /// <summary>Chances sur 100 d'en garder une : revenu à terre, ou ayant perdu au moins la moitié de ses points de vie.</summary>
        public int DownedChance = 35;
        public int WoundedChance = 12;
        /// <summary>Chances en plus pour un soldat épuisé, blessé ou non.</summary>
        public int ExhaustedChance = 10;
        /// <summary>Chances pour un soldat libéré de l'ennemi.</summary>
        public int CaptiveChance = 50;
        public int TreatmentCost = 10000;
        /// <summary>Jours de soins dans un lit d'infirmerie.</summary>
        public int TreatmentDays = 6;
    }

    /// <summary>Pourquoi une séquelle peut ou ne peut pas être soignée.</summary>
    public enum TreatmentCheck
    {
        Ok = 0,
        NoTrauma,
        Unavailable,
        NotEnoughBudget
    }

    /// <summary>
    /// Séquelles des soldats (étape 96, comme les traits négatifs de XCOM 2), logique pure testée. Un soldat revenu gravement blessé, libéré
    /// de l'ennemi ou épuisé peut garder une séquelle : un petit malus, connu, avec lequel on peut jouer. L'infirmerie la soigne en quelques
    /// jours, et le soldat en sort endurci : il n'en aura plus jamais. Une mission n'en donne jamais plus d'une.
    /// </summary>
    public static class CampaignTrauma
    {
        public const string TraumaColor = "#D98CB3";
        private static readonly Random SharedRandom = new Random();

        /// <summary>Chances sur 100 que cette mission laisse une séquelle à ce soldat (0 : il en a déjà une, ou il est endurci).</summary>
        public static int GetChance(SoldierRecord soldier, SoldierMissionResult result, bool exhausted, TraumaRules rules)
        {
            if (soldier == null || rules == null || !soldier.IsInService || soldier.trauma != SoldierTrauma.None || soldier.hardened)
            {
                return 0;
            }
            int chance = 0;
            if (result != null)
            {
                chance = result.downed ? rules.DownedChance
                    : result.maxHealth > 0 && result.missingHealth * 2 >= result.maxHealth ? rules.WoundedChance : 0;
            }
            return Math.Min(100, chance + (exhausted ? rules.ExhaustedChance : 0));
        }

        /// <summary>
        /// Retour de mission, avant d'ajouter la fatigue de cette mission : une séquelle au plus, notée dans le rapport.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, MedicalRules medical, Random random = null)
        {
            TraumaRules rules = medical?.Trauma;
            if (state == null || report?.sentSoldierIds == null || rules == null)
            {
                return;
            }
            random ??= SharedRandom;
            report.traumaNews = string.Empty;
            var marked = new List<SoldierRecord>();
            foreach (int id in report.sentSoldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                bool exhausted = CampaignFatigue.GetLevel(soldier, medical.Fatigue) == FatigueLevel.Exhausted;
                if (random.Next(100) < GetChance(soldier, report.FindResult(id), exhausted, rules))
                {
                    marked.Add(soldier);
                }
            }
            SoldierRecord freed = report.captiveOutcome == CaptiveOutcome.Freed ? state.FindSoldier(report.captiveSoldierId) : null;
            if (freed != null && freed.IsInService && freed.trauma == SoldierTrauma.None && !freed.hardened && random.Next(100) < rules.CaptiveChance)
            {
                marked.Add(freed);
            }
            if (marked.Count == 0)
            {
                return;
            }
            SoldierRecord chosen = marked[random.Next(marked.Count)];
            chosen.trauma = (SoldierTrauma)(1 + random.Next(TraumaEffects.Count));
            report.traumaNews = $"{chosen.ShortName} garde une séquelle, <color={TraumaColor}>{TraumaEffects.GetLabel(chosen.trauma)}</color> : "
                + $"{TraumaEffects.GetEffect(chosen.trauma)}. Elle se soigne à l'infirmerie, depuis sa fiche.";
        }

        public static TreatmentCheck Check(CampaignState state, SoldierRecord soldier, TraumaRules rules)
        {
            if (state == null || soldier == null || rules == null || soldier.trauma == SoldierTrauma.None || soldier.treating)
            {
                return TreatmentCheck.NoTrauma;
            }
            if (!soldier.IsAvailable)
            {
                return TreatmentCheck.Unavailable;
            }
            return state.budget < rules.TreatmentCost ? TreatmentCheck.NotEnoughBudget : TreatmentCheck.Ok;
        }

        /// <summary>Envoie le soldat se faire soigner : payé tout de suite, quelques jours dans un lit (deux fois plus sans lit).</summary>
        public static TreatmentCheck TryTreat(CampaignState state, SoldierRecord soldier, MedicalRules medical)
        {
            TreatmentCheck check = Check(state, soldier, medical?.Trauma);
            if (check != TreatmentCheck.Ok)
            {
                return check;
            }
            state.budget -= medical.Trauma.TreatmentCost;
            soldier.treating = true;
            soldier.status = SoldierStatus.Wounded;
            soldier.woundPoints = Math.Max(1, medical.Trauma.TreatmentDays * BaseConstruction.HoursPerDay * medical.NoBedSlowdown);
            return TreatmentCheck.Ok;
        }

        /// <summary>Fin d'un séjour à l'infirmerie : si le soldat y soignait sa séquelle, il en sort endurci.</summary>
        public static void OnHealed(SoldierRecord soldier)
        {
            if (soldier.treating)
            {
                soldier.treating = false;
                soldier.sarcophagusUses = 0; // étape 115 : une vraie cure
                soldier.trauma = SoldierTrauma.None;
                soldier.hardened = true;
            }
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>« séquelle : Nerfs à vif », en couleur, pour les listes ; vide sans séquelle.</summary>
        public static string FormatMark(SoldierRecord soldier)
        {
            return soldier == null || soldier.trauma == SoldierTrauma.None ? string.Empty
                : $"<color={TraumaColor}>séquelle : {TraumaEffects.GetLabel(soldier.trauma)}</color>";
        }

        /// <summary>Ligne de la fiche : la séquelle et son effet, ou « Endurci » ; vide sinon.</summary>
        public static string FormatSheet(SoldierRecord soldier)
        {
            if (soldier == null)
            {
                return string.Empty;
            }
            return soldier.trauma != SoldierTrauma.None
                ? $"<color={TraumaColor}>Séquelle, {TraumaEffects.GetLabel(soldier.trauma)}</color> : {TraumaEffects.GetEffect(soldier.trauma)}"
                : soldier.hardened ? $"Endurci : ne garde plus de séquelle, {TraumaEffects.HardenedShaken} % de chances en moins d'être secoué" : string.Empty;
        }

        /// <summary>Texte du bouton de la fiche.</summary>
        public static string FormatButton(TraumaRules rules)
        {
            return $"SOIGNER LA SÉQUELLE\n{CampaignRules.FormatBudget(rules.TreatmentCost)}, {rules.TreatmentDays} jours";
        }
    }
}
