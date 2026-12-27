using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Une mission terminée, gardée dans l'historique de la campagne (étape 61).</summary>
    [Serializable]
    public sealed class MissionLogEntry
    {
        /// <summary>Jour de campagne de la mission.</summary>
        public int day;
        public string destination = string.Empty;
        public MissionType type;
        public bool victory;
        public MissionEndReason endReason;
        public int turns;
        public int kills;
        public List<int> soldierIds = new List<int>();
        public List<int> deadIds = new List<int>();
        /// <summary>Soldats emmenés par l'ennemi (étape 63).</summary>
        public List<int> capturedIds = new List<int>();
        /// <summary>Villageois sauvés (évacuation, étape 105), pour le bilan de fin de campagne.</summary>
        public int villagersSaved;
        /// <summary>Équipe SG qui l'a faite (étape 126 ; 0 : une équipe de circonstance).</summary>
        public int teamNumber;
    }

    /// <summary>
    /// Historique de la campagne (étape 61) : chaque mission est notée, puis relue dans l'onglet HISTORIQUE de la fenêtre PERSONNEL,
    /// avec les chiffres de la campagne et le mémorial.
    /// </summary>
    public static class CampaignHistory
    {
        /// <summary>Note une mission. day : jour du combat, avant que le temps du retour passe.</summary>
        public static void Record(CampaignState state, MissionReport report, int day)
        {
            if (state == null || report == null)
            {
                return;
            }
            var entry = new MissionLogEntry
            {
                day = day,
                destination = report.destination ?? string.Empty,
                type = report.missionType,
                victory = report.victory,
                endReason = report.endReason,
                turns = report.turns,
                villagersSaved = report.villagersSaved,
                teamNumber = report.teamNumber,
                soldierIds = new List<int>(report.sentSoldierIds),
                deadIds = new List<int>(report.deadSoldierIds),
                capturedIds = new List<int>(report.capturedSoldierIds)
            };
            foreach (SoldierMissionResult result in report.soldierResults)
            {
                entry.kills += Math.Max(0, result.kills);
            }
            state.missionLog ??= new List<MissionLogEntry>();
            state.missionLog.Add(entry);
        }

        /// <summary>Mission où ce soldat est mort (null : inconnue, par exemple avant l'étape 61).</summary>
        public static MissionLogEntry FindLastMission(CampaignState state, int soldierId)
        {
            return state?.missionLog?.FindLast(entry => entry.deadIds.Contains(soldierId));
        }

        public static string FormatDay(CampaignState state, int day)
        {
            return CampaignRules.FormatDate(new DateTime(state.startYear, state.startMonth, state.startDay).AddDays(day));
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>Chiffres de la campagne : durée, missions, ennemis éliminés, pertes, meilleur soldat.</summary>
        public static string FormatSummary(CampaignState state, ProgressionRules progression)
        {
            int kills = 0;
            int dead = 0;
            int captured = 0;
            SoldierRecord best = null;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                kills += Math.Max(0, soldier.kills);
                dead += soldier.IsAlive ? 0 : 1;
                captured += soldier.status == SoldierStatus.Captured ? 1 : 0;
                if (soldier.kills > 0 && (best == null || soldier.kills > best.kills))
                {
                    best = soldier;
                }
            }
            int missions = state.missionsWon + state.missionsLost;
            var text = new StringBuilder();
            text.Append($"Jour {state.day + 1} — ");
            text.Append(missions == 0 ? "aucune mission"
                : $"{CampaignRecruitment.FormatMissions(missions)}, dont {state.missionsWon} réussie{(state.missionsWon > 1 ? "s" : string.Empty)} ({state.missionsWon * 100 / missions} %)");
            text.Append(" — ").Append(MissionReportText.FormatKills(kills));
            text.Append(" — ").Append(dead == 0 ? "aucun mort" : dead == 1 ? "1 mort" : $"{dead} morts");
            text.Append(captured == 0 ? string.Empty : captured == 1 ? " — 1 prisonnier" : $" — {captured} prisonniers");
            text.Append("\nMeilleur tireur : ").Append(best == null ? "—"
                : $"{CampaignProgression.FormatRankedName(best, progression)} ({MissionReportText.FormatKills(best.kills)}{(best.IsAlive ? string.Empty : ", au mémorial")})");
            return text.ToString();
        }

        /// <summary>
        /// Deux lignes : « 12 janvier 2027 — G3X-219 — Sauvetage : victoire en 8 tours — 5 ennemis éliminés », puis l'équipe.
        /// </summary>
        public static string FormatMission(CampaignState state, MissionLogEntry entry, ProgressionRules progression)
        {
            var text = new StringBuilder();
            text.Append("<b>").Append(FormatDay(state, entry.day)).Append("</b>");
            if (!string.IsNullOrEmpty(entry.destination))
            {
                text.Append(" — ").Append(entry.destination);
            }
            text.Append(" — ").Append(MissionTypeRules.GetName(entry.type)).Append(" : ")
                .Append(entry.victory ? "<color=#8CFF8C>" : "<color=#FF7F6E>")
                .Append(MissionEndText.GetTitle(entry.victory, entry.endReason).ToLowerInvariant()).Append("</color>");
            if (entry.turns > 0)
            {
                text.Append($" en {entry.turns} tour{(entry.turns > 1 ? "s" : string.Empty)}");
            }
            text.Append(" — ").Append(MissionReportText.FormatKills(entry.kills)).Append(entry.teamNumber > 0 ? $"\n<size=18>{CampaignTeams.GetName(entry.teamNumber)} : " : "\n<size=18>Équipe : ");
            for (int i = 0; i < entry.soldierIds.Count; i++)
            {
                SoldierRecord soldier = state.FindSoldier(entry.soldierIds[i]);
                text.Append(i > 0 ? ", " : string.Empty)
                    .Append(soldier != null ? CampaignProgression.FormatShortName(soldier, progression) : "un ancien membre de l'équipe");
                if (entry.deadIds.Contains(entry.soldierIds[i]))
                {
                    text.Append(" (mort)");
                }
                else if (entry.capturedIds.Contains(entry.soldierIds[i]))
                {
                    text.Append(" (capturé)");
                }
            }
            return text.Append("</size>").ToString();
        }
    }
}
