using System;
using System.Collections.Generic;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Une équipe SG (étape 126) : ses membres et ce qu'ils ont fait sous ce nom.</summary>
    [Serializable]
    public sealed class SquadTeam
    {
        public List<int> soldierIds = new List<int>();
        public int missions;
        public int victories;
    }

    /// <summary>
    /// Équipes SG (étape 126), logique pure testée : SG-1 à SG-4, des équipes toutes prêtes à rappeler avant un départ. La fatigue (étape 86) oblige
    /// à faire tourner les soldats : deux équipes qui se relaient évitent de tout recomposer. Un soldat n'appartient qu'à une équipe.
    /// </summary>
    public static class CampaignTeams
    {
        public const int Count = 4;

        /// <summary>Soldats à partir desquels une équipe porte son nom en mission.</summary>
        public const int MinTogether = 2;

        /// <summary>« SG-1 » pour le numéro 1.</summary>
        public static string GetName(int number) => "SG-" + number;

        /// <summary>Équipe n° number (1 à 4) ; créée vide si besoin (sauvegardes d'avant l'étape 126).</summary>
        public static SquadTeam Get(CampaignState state, int number)
        {
            state.teams ??= new List<SquadTeam>();
            while (state.teams.Count < Count)
            {
                state.teams.Add(new SquadTeam());
            }
            SquadTeam team = state.teams[Math.Clamp(number, 1, Count) - 1];
            // Un mort ou un soldat renvoyé quitte son équipe ; un prisonnier garde sa place.
            team.soldierIds.RemoveAll(id => state.FindSoldier(id) is not SoldierRecord soldier || !soldier.IsAlive);
            return team;
        }

        /// <summary>Numéro de l'équipe de ce soldat (0 : aucune).</summary>
        public static int Find(CampaignState state, int soldierId)
        {
            for (int number = 1; state?.teams != null && number <= state.teams.Count; number++)
            {
                if (state.teams[number - 1].soldierIds.Contains(soldierId))
                {
                    return number;
                }
            }
            return 0;
        }

        public static bool HasAny(CampaignState state)
        {
            for (int number = 1; number <= Count; number++)
            {
                if (Get(state, number).soldierIds.Count > 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Les soldats choisis pour la mission deviennent cette équipe. Ils quittent leur ancienne équipe. Faux si personne n'est choisi.</summary>
        public static bool Save(CampaignState state, int number)
        {
            var chosen = new List<int>();
            CampaignArmory.GetSquad(state, chosen);
            if (chosen.Count == 0)
            {
                return false;
            }
            for (int other = 1; other <= Count; other++)
            {
                Get(state, other).soldierIds.RemoveAll(chosen.Contains);
            }
            SquadTeam team = Get(state, number);
            team.soldierIds.Clear();
            team.soldierIds.AddRange(chosen);
            return true;
        }

        /// <summary>
        /// Cette équipe part : ses membres disponibles prennent les emplacements, dans l'ordre. Les places des absents restent libres.
        /// absent : membres qui ne peuvent pas partir. Faux si personne n'est disponible (l'équipe choisie ne change pas).
        /// </summary>
        public static bool Call(CampaignState state, int number, List<SoldierRecord> absent = null)
        {
            var ready = new List<int>();
            foreach (int id in Get(state, number).soldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier.IsAvailable)
                {
                    ready.Add(id);
                }
                else
                {
                    absent?.Add(soldier);
                }
            }
            if (ready.Count == 0 || state.squadSlots == null)
            {
                return false;
            }
            for (int slot = 0; slot < state.squadSlots.Count; slot++)
            {
                state.squadSlots[slot] = slot < ready.Count ? ready[slot] : 0;
            }
            return true;
        }

        /// <summary>Premier départ de la campagne : l'équipe choisie devient SG-1. Ensuite, c'est au joueur de décider.</summary>
        public static void NameFirstTeam(CampaignState state, IReadOnlyList<int> squad)
        {
            if (state != null && squad != null && squad.Count >= MinTogether && !HasAny(state))
            {
                Save(state, 1);
            }
        }

        /// <summary>Équipe dont ces soldats portent le nom : plus de la moitié d'entre eux en font partie (0 : une équipe de circonstance).</summary>
        public static int FindTogether(CampaignState state, IReadOnlyList<int> soldierIds)
        {
            for (int number = 1; state?.teams != null && soldierIds != null && number <= state.teams.Count; number++)
            {
                int members = 0;
                foreach (int id in soldierIds)
                {
                    members += state.teams[number - 1].soldierIds.Contains(id) ? 1 : 0;
                }
                if (members >= MinTogether && members * 2 > soldierIds.Count)
                {
                    return number;
                }
            }
            return 0;
        }

        /// <summary>Retour de mission : le nom de l'équipe va dans le rapport, la mission dans son palmarès. Avant de retirer les morts.</summary>
        public static void ApplyMission(CampaignState state, MissionReport report)
        {
            if (state == null || report == null)
            {
                return;
            }
            report.teamNumber = FindTogether(state, report.sentSoldierIds);
            if (report.teamNumber > 0)
            {
                SquadTeam team = state.teams[report.teamNumber - 1];
                team.missions++;
                team.victories += report.victory ? 1 : 0;
            }
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>« SG-2 » à côté du nom d'un soldat ; vide s'il n'est dans aucune équipe.</summary>
        public static string FormatMark(CampaignState state, int soldierId)
        {
            int number = Find(state, soldierId);
            return number > 0 ? GetName(number) : string.Empty;
        }

        /// <summary>« 5 missions, 4 victoires » ; vide avant la première.</summary>
        public static string FormatRecord(SquadTeam team)
        {
            return team == null || team.missions <= 0 ? string.Empty
                : $"{team.missions} mission{(team.missions > 1 ? "s" : string.Empty)}, {team.victories} victoire{(team.victories > 1 ? "s" : string.Empty)}";
        }

        /// <summary>« Partent : Moreau, Diaz. Absents : Novak (blessé) », pour la liste des équipes. Vide sans membre.</summary>
        public static string FormatMembers(CampaignState state, int number, FatigueRules fatigue)
        {
            var ready = new List<string>();
            var absent = new List<string>();
            foreach (int id in Get(state, number).soldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier.IsAvailable)
                {
                    FatigueLevel level = CampaignFatigue.GetLevel(soldier, fatigue);
                    ready.Add(soldier.ShortName + (level == FatigueLevel.Exhausted ? " (épuisé)" : level == FatigueLevel.Tired ? " (fatigué)" : string.Empty));
                }
                else
                {
                    absent.Add($"{soldier.ShortName} ({FormatAbsence(soldier)})");
                }
            }
            string text = ready.Count > 0 ? string.Join(", ", ready) : string.Empty;
            return absent.Count == 0 ? text : (text.Length > 0 ? text + " — " : string.Empty) + "absents : " + string.Join(", ", absent);
        }

        /// <summary>« blessé », « en expédition », « aux mains de l'ennemi ».</summary>
        public static string FormatAbsence(SoldierRecord soldier)
        {
            return soldier.status == SoldierStatus.Away ? "en expédition" : soldier.status == SoldierStatus.Captured ? "aux mains de l'ennemi" : "blessé";
        }
    }
}
