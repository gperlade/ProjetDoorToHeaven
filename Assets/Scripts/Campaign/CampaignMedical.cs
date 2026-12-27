using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Réglages des soins (étape 33), créés par CampaignSettings.MedicalRules.</summary>
    public sealed class MedicalRules
    {
        /// <summary>Heures de soins par point de vie manquant, dans un lit d'infirmerie (validé : 2 jours).</summary>
        public int HoursPerMissingHealth { get; }
        /// <summary>Sans lit d'infirmerie, les soins sont ce nombre de fois plus lents (validé : 2).</summary>
        public int NoBedSlowdown { get; }
        /// <summary>Fiche d'une salle (lits de l'infirmerie) ; null : aucun lit.</summary>
        public Func<RoomType, RoomData> FindRoom { get; }
        /// <summary>Fatigue des missions (étape 86) ; null : personne ne se fatigue.</summary>
        public FatigueRules Fatigue { get; }
        /// <summary>Séquelles des missions (étape 96) ; null : personne n'en garde.</summary>
        public TraumaRules Trauma { get; }
        /// <summary>Spécialistes civils (étape 108 ; null : aucun effet).</summary>
        public StaffRules Staff { get; set; }
        /// <summary>Sarcophage goa'uld (étape 115 ; null : aucun dans cette partie).</summary>
        public SarcophagusRules Sarcophagus { get; set; }

        public MedicalRules(int hoursPerMissingHealth, int noBedSlowdown, Func<RoomType, RoomData> findRoom, FatigueRules fatigue = null,
            TraumaRules trauma = null)
        {
            Trauma = trauma;
            Fatigue = fatigue;
            HoursPerMissingHealth = Math.Max(1, hoursPerMissingHealth);
            NoBedSlowdown = Math.Max(1, noBedSlowdown);
            FindRoom = findRoom;
        }

        /// <summary>Valeurs validées, sans lit (anciens appels et tests).</summary>
        public static MedicalRules Default => new MedicalRules(48, 2, null);
    }

    /// <summary>
    /// Blessures et soins (étape 33, validé le 2026-12-23) : logique pure, testable.
    /// Un survivant revenu avec des points de vie en moins est blessé : 2 jours de soins par point manquant dans un lit
    /// d'infirmerie active (2 lits par infirmerie), 2 fois plus longtemps sans lit (blessés en trop, ou pas d'infirmerie active).
    /// Les lits vont aux blessés dans l'ordre de la liste des soldats. Un blessé ne peut pas partir en mission.
    /// Le reste des soins est compté en « points » : un blessé dans un lit en perd NoBedSlowdown par heure, les autres 1.
    /// </summary>
    public static class CampaignMedical
    {
        /// <summary>Liste réutilisée par GetBeds (appelé toutes les heures de jeu) pour éviter une allocation à chaque fois.</summary>
        private static readonly List<BaseRoomRecord> SharedDisabledBuffer = new List<BaseRoomRecord>();

        /// <summary>
        /// Blesse le soldat (sans effet s'il ne manque aucun point de vie). speedPercent : soins plus rapides grâce à la recherche
        /// (étape 46 : 50 donne des soins 1,5 fois plus courts), ou plus lents si le nombre est négatif (étape 67). Voir GetHealingSpeed.
        /// </summary>
        public static void ApplyWound(SoldierRecord soldier, int missingHealth, MedicalRules rules, int speedPercent = 0)
        {
            if (soldier == null || !soldier.IsAlive || missingHealth <= 0)
            {
                return;
            }
            rules ??= MedicalRules.Default;
            speedPercent += CampaignHosts.IsHost(soldier) ? CampaignHosts.HealingSpeed : 0; // étape 162
            soldier.status = SoldierStatus.Wounded;
            soldier.woundPoints += Math.Max(1, missingHealth * rules.HoursPerMissingHealth * rules.NoBedSlowdown * 100 / Math.Max(10, 100 + speedPercent));
        }

        /// <summary>Vitesse des soins en plus ou en moins, en % : recherche (étape 46), directive (étape 98) et opération ennemie en cours (étape 67).</summary>
        public static int GetHealingSpeed(CampaignState state)
        {
            int bonus = (state?.bonuses != null ? Math.Max(0, state.bonuses.healingSpeed) : 0) + CampaignDirectives.GetValue(state, DirectiveType.Healing);
            return (100 + bonus) * (100 - CampaignOperations.GetEffects(state).healingLoss) / 100 - 100;
        }

        /// <summary>Lits des infirmeries qui fonctionnent (une infirmerie désactivée faute d'énergie ne soigne plus).</summary>
        public static int GetBeds(CampaignState state, MedicalRules rules, List<BaseRoomRecord> disabledBuffer = null)
        {
            if (state?.facility?.rooms == null || rules?.FindRoom == null)
            {
                return 0;
            }
            disabledBuffer ??= SharedDisabledBuffer;
            BaseRules.GetDisabledRooms(state.facility.rooms, rules.FindRoom, disabledBuffer);
            return BaseRules.GetActiveCapacity(state.facility.rooms, RoomType.Infirmary, rules.FindRoom, disabledBuffer);
        }

        /// <summary>Vrai si ce blessé a un lit (les premiers blessés de la liste, autant que de lits).</summary>
        public static bool HasBed(CampaignState state, SoldierRecord soldier, int beds)
        {
            int index = 0;
            foreach (SoldierRecord other in state.soldiers)
            {
                if (other.status != SoldierStatus.Wounded)
                {
                    continue;
                }
                if (other == soldier)
                {
                    return index < beds;
                }
                index++;
            }
            return false;
        }

        /// <summary>Vitesse des soins au lit en plus, en % : moyenne des infirmeries actives (spécialiste, étape 108 ; caserne voisine, étape 141).</summary>
        public static int GetBedSpeed(CampaignState state, MedicalRules rules)
        {
            if (state?.facility?.rooms == null || rules?.FindRoom == null || rules.Staff == null)
            {
                return 0;
            }
            BaseRules.GetDisabledRooms(state.facility.rooms, rules.FindRoom, SharedDisabledBuffer);
            int rooms = BaseRules.CountActiveRooms(state.facility.rooms, RoomType.Infirmary, SharedDisabledBuffer);
            return rooms <= 0 ? 0 : CampaignStaff.GetExtraPercent(state, RoomType.Infirmary, rules.Staff, rules.FindRoom) / rooms;
        }

        /// <summary>Durée raccourcie par une vitesse en plus, en % (arrondie au-dessus).</summary>
        internal static int Shorten(int hours, int percent)
        {
            return (hours * 100 + 99 + percent) / (100 + percent);
        }

        /// <summary>Heures de soins restantes, au rythme actuel (dans un lit ou non ; bedSpeed : GetBedSpeed).</summary>
        public static int GetRemainingHours(SoldierRecord soldier, bool hasBed, MedicalRules rules, int bedSpeed = 0)
        {
            if (soldier == null || soldier.status != SoldierStatus.Wounded)
            {
                return 0;
            }
            int rate = hasBed ? (rules ?? MedicalRules.Default).NoBedSlowdown : 1;
            return Shorten((soldier.woundPoints + rate - 1) / rate, hasBed ? bedSpeed : 0);
        }

        /// <summary>Fait avancer les soins de ce nombre d'heures ; les soldats guéris sont ajoutés à healed (facultatif).</summary>
        public static void Progress(CampaignState state, int hours, MedicalRules rules, List<SoldierRecord> healed = null)
        {
            if (state?.soldiers == null || hours <= 0)
            {
                return;
            }
            rules ??= MedicalRules.Default;
            int beds = GetBeds(state, rules);
            int bedSpeed = GetBedSpeed(state, rules);
            int start = CampaignStaff.GetHour(state); // la date n'a pas encore avancé (CampaignRules.AdvanceHours)
            for (int hour = 0; hour < hours; hour++)
            {
                int bedRate = rules.NoBedSlowdown * (1 + CampaignStaff.GetExtraHours(start + hour + 1, 1, bedSpeed));
                int bedsLeft = beds;
                bool anyWounded = false;
                foreach (SoldierRecord soldier in state.soldiers)
                {
                    if (soldier.status != SoldierStatus.Wounded)
                    {
                        continue;
                    }
                    anyWounded = true;
                    int rate = bedsLeft > 0 ? bedRate : 1;
                    bedsLeft--;
                    soldier.woundPoints -= rate;
                    if (soldier.woundPoints <= 0)
                    {
                        soldier.woundPoints = 0;
                        soldier.awakening = false; // étape 91
                        CampaignTrauma.OnHealed(soldier); // étape 96
                        soldier.status = SoldierStatus.Active;
                        healed?.Add(soldier);
                    }
                }
                if (!anyWounded)
                {
                    return;
                }
            }
        }

        /// <summary>Durée en jours et heures : « 4 j 6 h », « 5 h ».</summary>
        public static string FormatDuration(int hours)
        {
            hours = Math.Max(0, hours);
            int days = hours / BaseConstruction.HoursPerDay;
            int rest = hours % BaseConstruction.HoursPerDay;
            if (days == 0)
            {
                return $"{rest} h";
            }
            return rest == 0 ? $"{days} j" : $"{days} j {rest} h";
        }

        /// <summary>« blessé — 4 j 6 h » ; « (sans lit : soins 2 fois plus lents) » si le blessé n'a pas de lit.</summary>
        public static string FormatWound(SoldierRecord soldier, bool hasBed, MedicalRules rules, int bedSpeed = 0)
        {
            rules ??= MedicalRules.Default;
            string text = $"{(soldier == null ? "blessé" : soldier.awakening ? "éveil du gène" : soldier.treating ? "soigne sa séquelle" : "blessé")} — {FormatDuration(GetRemainingHours(soldier, hasBed, rules, bedSpeed))}";
            return hasBed ? text : $"{text} (sans lit : soins {rules.NoBedSlowdown} fois plus lents)";
        }

        /// <summary>Une ligne de soins par blessé, dans l'ordre de la liste des soldats (vide s'il n'y en a pas).</summary>
        public static string FormatHealingLines(CampaignState state, MedicalRules rules)
        {
            if (state?.soldiers == null)
            {
                return string.Empty;
            }
            rules ??= MedicalRules.Default;
            int beds = GetBeds(state, rules);
            int bedSpeed = GetBedSpeed(state, rules);
            var builder = new System.Text.StringBuilder();
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (soldier.status != SoldierStatus.Wounded)
                {
                    continue;
                }
                builder.Append(builder.Length > 0 ? "\n" : string.Empty);
                builder.Append(FormatHealingLine(soldier, HasBed(state, soldier, beds), rules, bedSpeed));
            }
            return builder.ToString();
        }

        /// <summary>Ligne de la liste des chantiers : « Soins : Nom — 4 j 6 h » (« sans lit » si besoin).</summary>
        public static string FormatHealingLine(SoldierRecord soldier, bool hasBed, MedicalRules rules, int bedSpeed = 0)
        {
            string text = $"Soins : {soldier.name} — {FormatDuration(GetRemainingHours(soldier, hasBed, rules, bedSpeed))}";
            return hasBed ? text : $"{text} (sans lit)";
        }
    }
}
