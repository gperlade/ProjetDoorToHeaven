using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Règles de la campagne, sans Unity (testées automatiquement) : nouvelle campagne, choix de l'équipe,
    /// bilan d'une mission, et textes affichés (date, budget).
    /// </summary>
    public static class CampaignRules
    {
        private static readonly string[] MonthNames =
        {
            "janvier", "février", "mars", "avril", "mai", "juin",
            "juillet", "août", "septembre", "octobre", "novembre", "décembre"
        };

        /// <summary>Nouvelle campagne : budget, date et soldats de départ des réglages.</summary>
        public static CampaignState CreateNew(long budget, int year, int month, int dayOfMonth, IReadOnlyList<(string name, string classId)> soldiers)
        {
            var state = new CampaignState
            {
                startYear = year,
                startMonth = month,
                startDay = dayOfMonth,
                budget = Math.Max(0, budget)
            };
            if (soldiers != null)
            {
                foreach ((string name, string classId) in soldiers)
                {
                    AddSoldier(state, name, classId);
                }
            }
            EnsureBaseLayout(state);
            return state;
        }

        /// <summary>Nouvelle campagne à partir du fichier de réglages.</summary>
        public static CampaignState CreateNew(CampaignSettings settings)
        {
            var soldiers = new List<(string, string)>();
            foreach (CampaignSettings.StartingSoldier soldier in settings.StartingSoldiers)
            {
                soldiers.Add((soldier.name, CampaignSettings.GetClassId(soldier.soldierClass)));
            }
            return CreateNew(settings.StartingBudget, settings.StartYear, settings.StartMonth, settings.StartDay, soldiers);
        }

        /// <summary>
        /// Base de départ (3 étages, 6 salles) pour une nouvelle partie, ou pour une sauvegarde plus ancienne que la vue de la base.
        /// Une base qui a déjà des salles n'est pas modifiée.
        /// </summary>
        public static void EnsureBaseLayout(CampaignState state)
        {
            if (state == null)
            {
                return;
            }
            state.rooms ??= new List<BaseRoomRecord>();
            if (state.floorCount < 1)
            {
                state.floorCount = BaseLayout.StartingFloorCount;
            }
            if (state.rooms.Count == 0)
            {
                state.rooms.AddRange(BaseLayout.CreateStartingRooms());
            }
        }

        public static SoldierRecord AddSoldier(CampaignState state, string name, string classId)
        {
            var soldier = new SoldierRecord
            {
                id = state.nextSoldierId++,
                name = name,
                classId = classId,
                status = SoldierStatus.Active
            };
            state.soldiers.Add(soldier);
            return soldier;
        }

        /// <summary>
        /// Équipe envoyée en mission : les premiers soldats vivants de la liste, au plus maxCount
        /// (le nombre de positions de départ de la carte). Le choix par le joueur viendra plus tard.
        /// </summary>
        public static List<int> ChooseMissionSquad(CampaignState state, int maxCount)
        {
            var squad = new List<int>();
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (squad.Count >= maxCount)
                {
                    break;
                }
                if (soldier.IsAlive)
                {
                    squad.Add(soldier.id);
                }
            }
            return squad;
        }

        /// <summary>
        /// Applique le bilan d'une mission : les morts le sont définitivement, les survivants gagnent une mission,
        /// les jours passent, le compteur de victoires ou de défaites avance.
        /// </summary>
        public static void ApplyMissionResult(CampaignState state, MissionReport report, int durationDays)
        {
            if (state == null || report == null)
            {
                return;
            }

            foreach (int id in report.sentSoldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier == null || !soldier.IsAlive)
                {
                    continue;
                }
                if (report.deadSoldierIds.Contains(id))
                {
                    soldier.status = SoldierStatus.Dead;
                }
                else
                {
                    soldier.missions++;
                }
            }

            state.day += Math.Max(0, durationDays);
            if (report.victory)
            {
                state.missionsWon++;
            }
            else
            {
                state.missionsLost++;
            }
            state.lastMission = report;
        }

        /// <summary>Date affichée : « 1 janvier 2027 ».</summary>
        public static string FormatDate(DateTime date)
        {
            return $"{date.Day} {MonthNames[date.Month - 1]} {date.Year}";
        }

        /// <summary>Budget affiché : « 1 200 000 $ » (espaces entre les milliers).</summary>
        public static string FormatBudget(long amount)
        {
            bool negative = amount < 0;
            string digits = Math.Abs(amount).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var builder = new StringBuilder(digits.Length + 6);
            if (negative)
            {
                builder.Append('-');
            }
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0)
                {
                    builder.Append(' ');
                }
                builder.Append(digits[i]);
            }
            return builder.Append(" $").ToString();
        }

        /// <summary>Bilan de la dernière mission, en une phrase (« VICTOIRE en 6 tours. Morts au combat : Alpha. »).</summary>
        public static string FormatMissionReport(CampaignState state, MissionReport report)
        {
            if (report == null || !report.IsValid)
            {
                return "Aucune mission effectuée.";
            }

            var builder = new StringBuilder();
            builder.Append(report.victory ? "VICTOIRE" : "DÉFAITE");
            if (report.turns > 0)
            {
                builder.Append($" en {report.turns} tour{(report.turns > 1 ? "s" : string.Empty)}");
            }
            builder.Append('.');

            if (report.deadSoldierIds.Count == 0)
            {
                builder.Append(" Aucune perte.");
                return builder.ToString();
            }

            builder.Append(report.deadSoldierIds.Count > 1 ? " Morts au combat : " : " Mort au combat : ");
            for (int i = 0; i < report.deadSoldierIds.Count; i++)
            {
                SoldierRecord soldier = state != null ? state.FindSoldier(report.deadSoldierIds[i]) : null;
                builder.Append(i > 0 ? ", " : string.Empty).Append(soldier != null ? soldier.name : "?");
            }
            return builder.Append('.').ToString();
        }
    }
}
