using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Bilan de fin de campagne (étape 111), logique pure et testable : tout est relu dans la partie (historique des missions, dossiers
    /// des soldats, ennemis vaincus). Trois textes, un par colonne : la campagne, les distinctions, le mémorial.
    /// </summary>
    public static class CampaignEpilogue
    {
        /// <summary>Lignes montrées dans une liste ; la dernière dit combien il en manque.</summary>
        public const int MaxEnemyTypes = 6;
        public const int MaxFallen = 13;

        private static readonly MissionType[] Types =
        {
            MissionType.Elimination, MissionType.Recovery, MissionType.Rescue, MissionType.Sabotage, MissionType.Capture, MissionType.Study, MissionType.Escort,
            MissionType.Defense, MissionType.Evacuation, MissionType.BaseDefense, MissionType.Ambush, MissionType.Recapture
        };

        // ------------------------------------------------------------------
        // Première colonne : la campagne en chiffres
        // ------------------------------------------------------------------

        public static string FormatCampaign(CampaignState state, Func<string, string> getEnemyName)
        {
            var text = new StringBuilder();
            text.Append($"Difficulté : {DifficultyRules.GetName(state.difficulty)}{(state.ironman ? ", mode Ironman" : string.Empty)}\n");
            if (state.options != CampaignOption.None)
            {
                text.Append($"Options : {CampaignOptionRules.FormatList(state.options)}\n"); // étape 113
            }
            text.Append($"Durée : {Count(state.day, "jour")}, jusqu'au {CampaignHistory.FormatDay(state, state.day)}\n");
            AppendMissions(text, state);
            AppendLine(text, "Mondes visités", CountWorlds(state));
            AppendLine(text, "Projets de recherche menés à bien", CountResearch(state));
            AppendLine(text, "Villageois évacués", CountVillagers(state));
            AppendLine(text, "Mondes alliés par traité", CampaignTreaties.Count(state)); // étape 150
            if (state.goal != null && state.goal.givenCount > 0)
            {
                text.Append($"Objectifs du mois atteints : {state.goal.reachedCount} sur {state.goal.givenCount}\n"); // étape 157
            }
            AppendLine(text, "Ashraks vaincus", state.ashrak != null ? state.ashrak.beaten : 0);
            AppendLine(text, "Mondes repris aux Réplicateurs", state.replicators != null ? state.replicators.cleansed : 0);
            AppendLine(text, "Al'kesh abattus", state.airspace != null ? state.airspace.scoutsShotDown : 0);
            AppendLine(text, "Cellules du Trust détruites", state.trust != null ? state.trust.cellsDestroyed : 0);
            if (state.outpost != null && state.outpost.recovered)
            {
                text.Append(CampaignOutpost.HasChair(state) ? "\nE2PZ des Anciens : il alimente le fauteuil et ses drones\n" : "\nE2PZ des Anciens : il alimente la base\n"); // étape 147
            }
            string prometheus = CampaignPrometheus.FormatEpilogue(state); // étape 164
            if (prometheus.Length > 0)
            {
                text.Append('\n').Append(prometheus).Append('\n');
            }
            AppendEnemies(text, state, getEnemyName);
            return text.ToString().TrimEnd('\n');
        }

        private static void AppendMissions(StringBuilder text, CampaignState state)
        {
            int missions = state.missionsWon + state.missionsLost;
            text.Append(missions == 0 ? "\nAucune mission\n"
                : $"\n<b>Missions : {state.missionsWon} réussie{Plural(state.missionsWon)} sur {missions} ({state.missionsWon * 100 / missions} %)</b>\n");
            foreach (MissionType type in Types)
            {
                int played = 0;
                int won = 0;
                foreach (MissionLogEntry entry in Log(state))
                {
                    played += entry.type == type ? 1 : 0;
                    won += entry.type == type && entry.victory ? 1 : 0;
                }
                if (played > 0)
                {
                    text.Append($"  {MissionTypeRules.GetName(type)} : {won} sur {played}\n");
                }
            }
            text.Append('\n');
        }

        /// <summary>Ennemis vaincus, le type le plus fréquent d'abord. Seules les zones sécurisées sont comptées par type (étape 47).</summary>
        private static void AppendEnemies(StringBuilder text, CampaignState state, Func<string, string> getEnemyName)
        {
            text.Append($"\n<b>{MissionReportText.FormatKills(CountKills(state))}</b>\n");
            var defeated = new List<DefeatedEnemy>(state.defeatedEnemies ?? new List<DefeatedEnemy>());
            defeated.RemoveAll(enemy => enemy == null || enemy.count <= 0);
            defeated.Sort((a, b) => a.count != b.count ? b.count.CompareTo(a.count) : string.CompareOrdinal(a.typeKey, b.typeKey));
            for (int i = 0; i < defeated.Count && i < MaxEnemyTypes; i++)
            {
                string name = getEnemyName != null ? getEnemyName(defeated[i].typeKey) : defeated[i].typeKey;
                text.Append($"  {name} : {defeated[i].count}\n");
            }
        }

        // ------------------------------------------------------------------
        // Deuxième colonne : les distinctions
        // ------------------------------------------------------------------

        /// <summary>Tirs qu'il faut avoir faits dans la campagne pour être le plus précis (étape 156).</summary>
        private const int CareerShots = 15;

        public static string FormatHonours(CampaignState state, ProgressionRules progression)
        {
            var text = new StringBuilder();
            SoldierRecord shooter = FindBestShooter(state);
            AppendHonour(text, "Meilleur tireur", shooter, shooter != null ? MissionReportText.FormatKills(shooter.kills) : null, progression);
            SoldierRecord precise = FindBest(state, soldier => soldier.combat != null && soldier.combat.shots >= CareerShots ? soldier.combat.Accuracy : 0); // étape 156
            AppendHonour(text, "Le plus précis", precise, precise != null ? $"{precise.combat.Accuracy} % sur {precise.combat.shots} tirs" : null, progression);
            SoldierRecord veteran = FindBest(state, soldier => soldier.missions);
            AppendHonour(text, "Le plus aguerri", veteran, veteran != null ? CampaignRecruitment.FormatMissions(veteran.missions) : null, progression);
            SoldierRecord hardened = FindBest(state, soldier => soldier.hardened ? 1 + soldier.missions : 0);
            AppendHonour(text, "A surmonté ses blessures", hardened, hardened != null ? "séquelle vaincue" : null, progression);

            SoldierRecord decorated = FindBest(state, soldier => soldier.medals != null ? soldier.medals.Count : 0);
            AppendHonour(text, "Le plus décoré", decorated, decorated != null ? CampaignMedals.FormatNames(decorated) : null, progression); // étape 144

            SoldierRecord host = CampaignHosts.Find(state); // étape 162
            AppendHonour(text, "Hôte de la Tok'ra", host, host != null ? "avec " + host.symbiote : null, progression);

            SoldierBond bond = FindClosestPair(state);
            if (bond != null)
            {
                AppendTitle(text, "Inséparables");
                text.Append($"{CampaignProgression.FormatShortName(state.FindSoldier(bond.first), progression)} et "
                    + $"{CampaignProgression.FormatShortName(state.FindSoldier(bond.second), progression)}\n");
            }
            int streak = GetBestStreak(state);
            if (streak > 1)
            {
                AppendTitle(text, "Plus belle série");
                text.Append($"{streak} missions réussies d'affilée\n");
            }
            AppendMission(text, "Mission la plus longue", state, FindMission(state, entry => entry.turns), entry => Count(entry.turns, "tour"));
            AppendMission(text, "Le jour le plus sombre", state, FindMission(state, entry => entry.deadIds.Count + entry.capturedIds.Count), FormatLosses);
            return text.Length == 0 ? "Aucune mission : personne n'a eu le temps de se distinguer." : text.ToString().Trim('\n');
        }

        /// <summary>Le plus grand nombre d'ennemis vaincus ; null si personne n'en a.</summary>
        internal static SoldierRecord FindBestShooter(CampaignState state) => FindBest(state, soldier => soldier.kills);

        private static void AppendHonour(StringBuilder text, string title, SoldierRecord soldier, string detail, ProgressionRules progression)
        {
            if (soldier != null)
            {
                AppendTitle(text, title);
                text.Append($"{CampaignProgression.FormatRankedName(soldier, progression)}\n{detail}{(soldier.IsAlive ? string.Empty : ", au mémorial")}\n");
            }
        }

        private static void AppendMission(StringBuilder text, string title, CampaignState state, MissionLogEntry entry, Func<MissionLogEntry, string> detail)
        {
            if (entry != null)
            {
                AppendTitle(text, title);
                text.Append($"{MissionTypeRules.GetName(entry.type)}{(string.IsNullOrEmpty(entry.destination) ? string.Empty : ", " + entry.destination)}"
                    + $" ({detail(entry)})\n{CampaignHistory.FormatDay(state, entry.day)}\n");
            }
        }

        private static void AppendTitle(StringBuilder text, string title) => text.Append("\n<b>").Append(title).Append("</b>\n");

        private static string FormatLosses(MissionLogEntry entry)
        {
            string dead = entry.deadIds.Count > 0 ? Count(entry.deadIds.Count, "mort") : string.Empty;
            string captured = entry.capturedIds.Count > 0 ? Count(entry.capturedIds.Count, "prisonnier") : string.Empty;
            return dead.Length > 0 && captured.Length > 0 ? $"{dead}, {captured}" : dead + captured;
        }

        // ------------------------------------------------------------------
        // Troisième colonne : le mémorial
        // ------------------------------------------------------------------

        /// <summary>Les morts, le plus haut grade d'abord, puis ceux que l'ennemi détient encore.</summary>
        public static string FormatMemorial(CampaignState state, ProgressionRules progression)
        {
            var fallen = new List<SoldierRecord>();
            var captured = new List<SoldierRecord>();
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (!soldier.IsAlive)
                {
                    fallen.Add(soldier);
                }
                else if (soldier.status == SoldierStatus.Captured)
                {
                    captured.Add(soldier);
                }
            }
            fallen.Sort(CompareFallen);
            var text = new StringBuilder(fallen.Count == 0 ? "Aucun mort au combat.\n" : $"<b>{Count(fallen.Count, "mort")} au combat</b>\n");
            for (int i = 0; i < fallen.Count && i < MaxFallen; i++)
            {
                MissionLogEntry last = CampaignHistory.FindLastMission(state, fallen[i].id);
                text.Append($"\n{CampaignProgression.FormatRankedName(fallen[i], progression)}\n<size=17><color=#AEB9C4>");
                text.Append(CampaignRecruitment.FormatMissions(fallen[i].missions));
                if (last != null)
                {
                    text.Append($" — {CampaignHistory.FormatDay(state, last.day)}{(string.IsNullOrEmpty(last.destination) ? string.Empty : ", " + last.destination)}");
                }
                string medals = CampaignMedals.FormatNames(fallen[i]); // étape 144
                text.Append(medals.Length > 0 ? $"</color>\n<color={CampaignMedals.MedalColor}>{medals}</color></size>" : "</color></size>");
            }
            if (fallen.Count > MaxFallen)
            {
                text.Append($"\n\n… et {Count(fallen.Count - MaxFallen, "autre")}");
            }
            if (captured.Count > 0)
            {
                text.Append($"\n\n<b>Toujours aux mains de l'ennemi</b>\n{string.Join(", ", captured.ConvertAll(soldier => soldier.name))}");
            }
            return text.ToString().TrimEnd('\n');
        }

        private static int CompareFallen(SoldierRecord a, SoldierRecord b)
        {
            if (a.rank != b.rank)
            {
                return b.rank.CompareTo(a.rank);
            }
            return a.missions != b.missions ? b.missions.CompareTo(a.missions) : a.id.CompareTo(b.id);
        }

        // ------------------------------------------------------------------
        // Calculs
        // ------------------------------------------------------------------

        public static int CountKills(CampaignState state)
        {
            int kills = 0;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                kills += Math.Max(0, soldier.kills);
            }
            return kills;
        }

        /// <summary>Destinations différentes ; la base défendue n'est pas un monde visité.</summary>
        internal static int CountWorlds(CampaignState state)
        {
            var worlds = new HashSet<string>();
            foreach (MissionLogEntry entry in Log(state))
            {
                if (entry.type != MissionType.BaseDefense && entry.type != MissionType.Recapture && !string.IsNullOrEmpty(entry.destination))
                {
                    worlds.Add(entry.destination);
                }
            }
            return worlds.Count;
        }

        /// <summary>Plus longue suite de missions réussies.</summary>
        internal static int GetBestStreak(CampaignState state)
        {
            int best = 0;
            int current = 0;
            foreach (MissionLogEntry entry in Log(state))
            {
                current = entry.victory ? current + 1 : 0;
                best = Math.Max(best, current);
            }
            return best;
        }

        private static int CountResearch(CampaignState state)
        {
            int count = 0;
            foreach (ResearchProgress project in state.research ?? new List<ResearchProgress>())
            {
                count += project.completed ? 1 : 0;
            }
            return count;
        }

        private static int CountVillagers(CampaignState state)
        {
            int count = 0;
            foreach (MissionLogEntry entry in Log(state))
            {
                count += entry.villagersSaved;
            }
            return count;
        }

        /// <summary>Le soldat au plus grand score ; null si personne n'en a. À égalité, le plus ancien.</summary>
        private static SoldierRecord FindBest(CampaignState state, Func<SoldierRecord, int> getScore)
        {
            SoldierRecord best = null;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (getScore(soldier) > (best == null ? 0 : getScore(best)))
                {
                    best = soldier;
                }
            }
            return best;
        }

        private static MissionLogEntry FindMission(CampaignState state, Func<MissionLogEntry, int> getScore)
        {
            MissionLogEntry best = null;
            foreach (MissionLogEntry entry in Log(state))
            {
                if (getScore(entry) > (best == null ? 0 : getScore(best)))
                {
                    best = entry;
                }
            }
            return best;
        }

        /// <summary>Le binôme qui a le plus combattu ensemble, même si l'un des deux est mort.</summary>
        private static SoldierBond FindClosestPair(CampaignState state)
        {
            SoldierBond best = null;
            foreach (SoldierBond bond in state.bonds ?? new List<SoldierBond>())
            {
                if (bond.paired && (best == null || bond.points > best.points) && state.FindSoldier(bond.first) != null && state.FindSoldier(bond.second) != null)
                {
                    best = bond;
                }
            }
            return best;
        }

        private static List<MissionLogEntry> Log(CampaignState state) => state.missionLog ??= new List<MissionLogEntry>();

        private static void AppendLine(StringBuilder text, string label, int value)
        {
            if (value > 0)
            {
                text.Append($"{label} : {value}\n");
            }
        }

        private static string Plural(int count) => count > 1 ? "s" : string.Empty;

        private static string Count(int count, string word) => $"{count} {word}{Plural(count)}";
    }
}
