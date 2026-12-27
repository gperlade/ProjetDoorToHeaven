using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>Soldat dont parle une décision (étape 161). L'ordre est enregistré dans les fichiers de décisions : ne jamais renuméroter.</summary>
    public enum DecisionSubject
    {
        [InspectorName("Personne")] None = 0,
        [InspectorName("Un soldat qui a déjà combattu")] Fighter = 1,
        [InspectorName("Le Terrien qui a le plus besoin de repos")] Tired = 2,
        [InspectorName("Le plus aguerri")] Veteran = 3,
        [InspectorName("Un soldat marqué par ses missions, pas encore endurci")] Haunted = 4,
        [InspectorName("Un Jaffa")] Jaffa = 5,
        [InspectorName("Le Terrien le plus aguerri, volontaire pour un symbiote")] Volunteer = 6
    }

    /// <summary>
    /// Décisions personnelles (étape 161), logique pure et testable : une décision peut parler d'un soldat de la base. Il est choisi quand
    /// elle arrive, son nom remplace « {soldat} » dans les textes, et certains effets ne touchent que lui.
    /// </summary>
    public static class DecisionSubjects
    {
        /// <summary>Mot des textes remplacé par le grade et le nom du soldat.</summary>
        public const string Placeholder = "{soldat}";
        public const int VeteranMissions = 6;
        public const int HauntedMissions = 4;
        public const int VolunteerMissions = 3;
        /// <summary>Jours de repos en retard à partir desquels un soldat « a besoin de repos ».</summary>
        public const int TiredDays = 4;

        /// <summary>Le soldat dont la décision parlera ; null si personne ne convient : elle attendra.</summary>
        public static SoldierRecord Find(CampaignState state, DecisionSubject subject, Random random)
        {
            if (subject == DecisionSubject.None || state?.soldiers == null || (subject == DecisionSubject.Volunteer && CampaignHosts.Find(state) != null))
            {
                return null;
            }
            List<SoldierRecord> possible = state.soldiers.FindAll(soldier => soldier.IsAvailable && Matches(soldier, subject));
            if (possible.Count == 0)
            {
                return null;
            }
            switch (subject)
            {
                case DecisionSubject.Tired: return FindGreatest(possible, soldier => soldier.fatigueHours);
                case DecisionSubject.Veteran:
                case DecisionSubject.Volunteer: return FindGreatest(possible, soldier => soldier.missions);
                default: return possible[random.Next(possible.Count)];
            }
        }

        private static bool Matches(SoldierRecord soldier, DecisionSubject subject)
        {
            bool isJaffa = !string.IsNullOrEmpty(soldier.formerGod);
            switch (subject)
            {
                case DecisionSubject.Fighter: return soldier.missions > 0;
                case DecisionSubject.Tired: return !isJaffa && soldier.fatigueHours >= TiredDays * BaseConstruction.HoursPerDay;
                case DecisionSubject.Veteran: return soldier.missions >= VeteranMissions;
                case DecisionSubject.Haunted: return soldier.missions >= HauntedMissions && !soldier.hardened;
                case DecisionSubject.Jaffa: return isJaffa && soldier.missions > 0;
                case DecisionSubject.Volunteer: return !isJaffa && soldier.missions >= VolunteerMissions; // un Jaffa porte déjà un symbiote
                default: return false;
            }
        }

        private static SoldierRecord FindGreatest(List<SoldierRecord> soldiers, Func<SoldierRecord, int> getValue)
        {
            SoldierRecord best = soldiers[0];
            foreach (SoldierRecord soldier in soldiers)
            {
                best = getValue(soldier) > getValue(best) ? soldier : best; // à égalité, le plus ancien
            }
            return best;
        }

        /// <summary>Met le nom du soldat dans un texte. Sans lui (sauvegarde modifiée), le texte reste lisible.</summary>
        public static string Fill(string text, SoldierRecord soldier, ProgressionRules progression)
        {
            return string.IsNullOrEmpty(text) || !text.Contains(Placeholder) ? text
                : text.Replace(Placeholder, soldier != null ? CampaignProgression.FormatShortName(soldier, progression) : "Un de nos soldats");
        }

        // ------------------------------------------------------------------
        // Effets
        // ------------------------------------------------------------------

        /// <summary>Applique les effets sur le soldat de la décision et le repos de toute la base ; une ligne par changement.</summary>
        internal static void Apply(CampaignState state, SoldierRecord soldier, DecisionEffects effects, DecisionRules rules, Random random, List<string> lines)
        {
            FatigueRules fatigue = rules.Medical?.Fatigue;
            if (effects.restDays != 0 && fatigue != null && fatigue.IsEnabled)
            {
                state.soldiers.FindAll(record => record.IsAvailable).ForEach(record => ChangeRest(record, effects.restDays, fatigue));
                lines.Add(Capitalize(FormatRest(effects.restDays)) + " pour chaque soldat disponible");
            }
            if (soldier == null || !soldier.IsInService)
            {
                return;
            }
            string name = CampaignProgression.FormatShortName(soldier, rules.Progression);
            if (effects.soldierRestDays != 0 && fatigue != null && fatigue.IsEnabled)
            {
                ChangeRest(soldier, effects.soldierRestDays, fatigue);
                lines.Add($"{name} : {FormatRest(effects.soldierRestDays)}");
            }
            if (effects.soldierHost)
            {
                CampaignHosts.Join(soldier, random);
                lines.Add($"<color={CampaignHosts.HostColor}>{name} partage désormais son corps avec {soldier.symbiote}, de la Tok'ra</color>");
            }
            if (effects.soldierHardened && !soldier.hardened)
            {
                soldier.hardened = true;
                lines.Add($"<color=#8CFF8C>{name} : endurci, ne gardera plus de séquelle</color>");
            }
            if (effects.soldierExperience > 0 && rules.Progression != null)
            {
                lines.Add($"{name} : +{effects.soldierExperience} XP");
                if (CampaignProgression.GrantExperience(soldier, effects.soldierExperience, rules.Progression) > 0)
                {
                    lines.Add($"<color=#8CFF8C>Promotion : {CampaignProgression.FormatRankedName(soldier, rules.Progression)}</color>");
                    SoldierNicknames.GiveEarned(state, random);
                }
            }
            if (effects.soldierWounded)
            {
                CampaignMedical.ApplyWound(soldier, rules.WoundHealth, rules.Medical, CampaignMedical.GetHealingSpeed(state));
                lines.Add($"<color=#FF7F6E>{name} : blessure à soigner</color>");
            }
        }

        private static void ChangeRest(SoldierRecord soldier, int days, FatigueRules fatigue)
        {
            soldier.fatigueHours = Math.Clamp(soldier.fatigueHours + days * BaseConstruction.HoursPerDay, 0, Math.Max(soldier.fatigueHours, fatigue.MaxHours));
        }

        /// <summary>Ce que le joueur lit avant de choisir : « 12 jours de repos rattrapés pour Sgt Moreau ».</summary>
        internal static void AddParts(List<string> parts, DecisionEffects effects, string soldierName)
        {
            if (effects.restDays != 0)
            {
                parts.Add(FormatRest(effects.restDays) + " pour chaque soldat disponible");
            }
            var own = new List<string>();
            if (effects.soldierRestDays != 0)
            {
                own.Add(FormatRest(effects.soldierRestDays));
            }
            if (effects.soldierHost)
            {
                own.Add(CampaignHosts.FormatEffects());
            }
            if (effects.soldierHardened)
            {
                own.Add("endurci (plus jamais de séquelle)");
            }
            if (effects.soldierExperience > 0)
            {
                own.Add($"+{effects.soldierExperience} XP");
            }
            if (effects.soldierWounded)
            {
                own.Add("une blessure");
            }
            if (own.Count > 0)
            {
                parts.Add($"{soldierName} : {string.Join(" et ", own)}");
            }
        }

        private static string FormatRest(int days)
        {
            int count = Math.Abs(days);
            string plural = count > 1 ? "s" : string.Empty;
            return days < 0 ? $"{count} jour{plural} de repos rattrapé{plural}" : $"{count} jour{plural} de repos en plus à prendre";
        }

        private static string Capitalize(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
