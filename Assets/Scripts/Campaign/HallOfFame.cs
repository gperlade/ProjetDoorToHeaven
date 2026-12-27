using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>Une campagne terminée (étape 160). Les trois textes du bilan complet sont gardés tels quels : la sauvegarde peut être effacée.</summary>
    [Serializable]
    public sealed class HallEntry
    {
        /// <summary>Campagne concernée : une campagne finie une seconde fois, depuis une ancienne sauvegarde, remplace sa ligne.</summary>
        public string key = string.Empty;
        public bool won;
        public CampaignLossReason lossReason;
        public CampaignDifficulty difficulty;
        public bool ironman;
        public CampaignOption options;
        /// <summary>Durée en jours, et date du jeu à la fin (« 12 mars 2028 »).</summary>
        public int days;
        public string endDate = string.Empty;
        public int missions;
        public int missionsWon;
        public int kills;
        public int dead;
        /// <summary>Le soldat au plus grand nombre d'ennemis vaincus : « Cne Claire Moreau, 31 ennemis éliminés ».</summary>
        public string hero = string.Empty;
        public string campaignText = string.Empty;
        public string honoursText = string.Empty;
        public string memorialText = string.Empty;
    }

    /// <summary>
    /// Tableau d'honneur (étape 160) : les campagnes terminées, gagnées ou perdues, la plus récente d'abord. Rangé dans « hall_of_fame.json »,
    /// à côté du dossier des sauvegardes : effacer une partie ne l'efface pas d'ici.
    /// </summary>
    [Serializable]
    public sealed class HallOfFame
    {
        public const int MaxEntries = 50;
        private const string LogPrefix = "[HallOfFame] ";
        private const string FileName = "hall_of_fame.json";

        public List<HallEntry> entries = new List<HallEntry>();

        /// <summary>Fichier du joueur ; pendant les tests, dans le dossier de sauvegarde des tests.</summary>
        internal static string DefaultPath => Path.Combine(CampaignSaveSystem.DefaultFolderForTests ?? Application.persistentDataPath, FileName);

        // ------------------------------------------------------------------
        // Ajout
        // ------------------------------------------------------------------

        /// <summary>La campagne vient de se terminer. Sans effet pour une partie jamais enregistrée (essais dans l'éditeur, simulation).</summary>
        public static bool Record(CampaignState state, Func<string, string> getEnemyName, ProgressionRules progression)
        {
            if (state == null || !state.IsCampaignOver || state.campaignId <= 0 || state.simulation)
            {
                return false;
            }
            HallOfFame hall = Read(DefaultPath);
            return hall.Add(Create(state, getEnemyName, progression)) && Write(hall, DefaultPath);
        }

        internal static HallEntry Create(CampaignState state, Func<string, string> getEnemyName, ProgressionRules progression)
        {
            SoldierRecord hero = CampaignEpilogue.FindBestShooter(state);
            return new HallEntry
            {
                key = GetKey(state),
                won = state.campaignWon,
                lossReason = state.lossReason,
                difficulty = state.difficulty,
                ironman = state.ironman,
                options = state.options,
                days = state.day,
                endDate = CampaignHistory.FormatDay(state, state.day),
                missions = state.missionsWon + state.missionsLost,
                missionsWon = state.missionsWon,
                kills = CampaignEpilogue.CountKills(state),
                dead = state.soldiers.FindAll(soldier => !soldier.IsAlive).Count,
                hero = hero == null ? string.Empty
                    : $"{CampaignProgression.FormatRankedName(hero, progression)}, {MissionReportText.FormatKills(hero.kills)}{(hero.IsAlive ? string.Empty : " (au mémorial)")}",
                campaignText = CampaignEpilogue.FormatCampaign(state, getEnemyName),
                honoursText = CampaignEpilogue.FormatHonours(state, progression),
                memorialText = CampaignEpilogue.FormatMemorial(state, progression)
            };
        }

        /// <summary>Une campagne commencée avant l'étape 160 n'a pas de clé : son numéro et son plus ancien soldat la reconnaissent.</summary>
        internal static string GetKey(CampaignState state)
        {
            return !string.IsNullOrEmpty(state.campaignKey) ? state.campaignKey
                : $"{state.campaignId}/{(state.soldiers.Count > 0 ? state.soldiers[0].name : string.Empty)}";
        }

        /// <summary>Faux si rien ne change : la même fin, rouverte depuis une sauvegarde, garde sa place dans la liste.</summary>
        internal bool Add(HallEntry entry)
        {
            entries ??= new List<HallEntry>();
            HallEntry known = entries.Find(other => other.key == entry.key);
            if (known != null && known.won == entry.won && known.days == entry.days && known.missions == entry.missions)
            {
                return false;
            }
            entries.Remove(known);
            entries.Insert(0, entry);
            if (entries.Count > MaxEntries)
            {
                entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);
            }
            return true;
        }

        // ------------------------------------------------------------------
        // Fichier
        // ------------------------------------------------------------------

        public static HallOfFame Load() => Read(DefaultPath);

        /// <summary>Liste vide si le fichier est absent ou illisible.</summary>
        internal static HallOfFame Read(string path)
        {
            try
            {
                if (File.Exists(path) && JsonUtility.FromJson<HallOfFame>(File.ReadAllText(path)) is HallOfFame hall)
                {
                    hall.entries ??= new List<HallEntry>();
                    hall.entries.RemoveAll(entry => entry == null);
                    return hall;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning(LogPrefix + $"Tableau d'honneur illisible ({path}) : {exception.Message}");
                Preserve(path);
            }
            return new HallOfFame();
        }

        /// <summary>Un fichier abîmé est mis de côté, pas écrasé par la prochaine campagne terminée.</summary>
        private static void Preserve(string path)
        {
            try
            {
                if (!File.Exists(path + ".bak"))
                {
                    File.Copy(path, path + ".bak");
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning(LogPrefix + $"Copie impossible ({path}) : {exception.Message}");
            }
        }

        internal static bool Write(HallOfFame hall, string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporaryPath = path + ".tmp"; // une coupure en pleine écriture ne détruit pas l'ancien tableau
                File.WriteAllText(temporaryPath, JsonUtility.ToJson(hall, true));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(temporaryPath, path);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning(LogPrefix + $"Impossible d'écrire le tableau d'honneur ({path}) : {exception.Message}");
                return false;
            }
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>« 3 campagnes terminées, 1 gagnée. Victoire la plus rapide : 142 jours (Commandant). »</summary>
        public string FormatSummary()
        {
            if (entries.Count == 0)
            {
                return "Aucune campagne terminée pour l'instant. Chaque campagne, gagnée ou perdue, laissera ici son bilan complet.";
            }
            List<HallEntry> victories = entries.FindAll(entry => entry.won);
            string text = $"{Count(entries.Count, "campagne")} terminée{Plural(entries.Count)}, "
                + (victories.Count == 0 ? "aucune gagnée." : $"{victories.Count} gagnée{Plural(victories.Count)}.");
            HallEntry fastest = null;
            foreach (HallEntry entry in victories)
            {
                fastest = fastest == null || entry.days < fastest.days ? entry : fastest;
            }
            return fastest == null ? text : text + $" Victoire la plus rapide : {Count(fastest.days, "jour")} ({DifficultyRules.GetName(fastest.difficulty)}).";
        }

        /// <summary>Deux lignes : l'issue et les conditions, puis les chiffres et le meilleur soldat.</summary>
        public static string FormatEntry(HallEntry entry)
        {
            string mode = DifficultyRules.GetName(entry.difficulty) + (entry.ironman ? ", Ironman" : string.Empty);
            int options = CampaignOptionRules.Count(entry.options);
            if (options > 0)
            {
                mode += $", {Count(options, "option")}";
            }
            string first = $"<b><color={(entry.won ? "#FFD673>GAGNÉE" : "#F08A7A>PERDUE")}</color></b>  {entry.endDate}, après {Count(entry.days, "jour")} — {mode}"
                + (entry.won ? string.Empty : " — " + GetLossName(entry.lossReason));
            string second = $"{Count(entry.missions, "mission")}, dont {entry.missionsWon} réussie{Plural(entry.missionsWon)} — {Count(entry.dead, "mort")}"
                + (string.IsNullOrEmpty(entry.hero) ? string.Empty : " — " + entry.hero);
            return $"{first}\n<size=21><color=#B9C3CE>{second}</color></size>";
        }

        internal static string GetLossName(CampaignLossReason reason)
        {
            switch (reason)
            {
                case CampaignLossReason.Invasion: return "la Terre envahie";
                case CampaignLossReason.BaseLost: return "la base perdue";
                default: return "le programme fermé";
            }
        }

        private static string Plural(int count) => count > 1 ? "s" : string.Empty;

        private static string Count(int count, string word) => $"{count} {word}{Plural(count)}";
    }
}
