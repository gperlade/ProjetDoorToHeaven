using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Fichiers de sauvegarde (étape 36, sur le modèle de XCOM 2) : autant de sauvegardes que voulu, chacune dans son fichier JSON,
    /// dans le dossier de données du joueur (Windows : %USERPROFILE%\AppData\LocalLow\&lt;société&gt;\&lt;jeu&gt;\Saves).
    /// Le dossier peut être changé (tests).
    /// Noms des fichiers : save_c2_&lt;heure&gt; (manuelle), auto_c2_&lt;heure&gt; (automatique), quick_c2 (rapide), ironman_c2 (Ironman), turn_c2 (tour de combat),
    /// où 2 est le numéro de la campagne. Les anciens emplacements (campaign_slot1.json…) sont convertis une fois,
    /// puis renommés en .bak (jamais effacés).
    /// </summary>
    public sealed class CampaignSaveSystem
    {
        private const string LogPrefix = "[CampaignSaveSystem] ";
        private const string Extension = ".json";
        private const int LegacySlotCount = 9;

        /// <summary>Dernière heure utilisée : deux sauvegardes de suite ont toujours des heures différentes (tri sûr).</summary>
        private static long lastTicks;

        public CampaignSaveSystem(string folder)
        {
            Folder = folder;
        }

        /// <summary>Tests automatiques : dossier utilisé à la place de celui du joueur, pour ne jamais toucher à ses parties.</summary>
        internal static string DefaultFolderForTests;

        /// <summary>Sauvegardes dans le dossier habituel du joueur.</summary>
        public static CampaignSaveSystem CreateDefault()
        {
            return new CampaignSaveSystem(DefaultFolderForTests ?? Path.Combine(Application.persistentDataPath, "Saves"));
        }

        public string Folder { get; }

        public string GetPath(string id)
        {
            return Path.Combine(Folder, id + Extension);
        }

        /// <summary>Un identifiant ne contient que des lettres, des chiffres et « _ » (jamais de chemin).</summary>
        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 80)
            {
                return false;
            }
            foreach (char c in id)
            {
                if (!(c == '_' || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')))
                {
                    return false;
                }
            }
            return true;
        }

        public bool Exists(string id)
        {
            return IsValidId(id) && File.Exists(GetPath(id));
        }

        /// <summary>
        /// Écrit une sauvegarde de la partie. Manuelle : nouveau fichier, ou remplacement de overwriteId (même campagne, manuelle
        /// ou rapide). Rapide et Ironman : le fichier unique de la campagne. Retourne l'en-tête écrit, ou null en cas d'erreur
        /// (la campagne doit avoir un numéro).
        /// </summary>
        public SaveHeader Save(CampaignState state, SaveKind kind, string name, string overwriteId = null)
        {
            if (state == null || state.campaignId <= 0)
            {
                return null;
            }

            string id = ChooseId(state.campaignId, kind, overwriteId);
            if (id == null)
            {
                return null;
            }
            var header = new SaveHeader
            {
                id = id,
                name = string.IsNullOrWhiteSpace(name) ? SavePolicy.FormatAutosaveName(SaveTrigger.Change, null) : name.Trim(),
                kind = kind,
                savedAtUtcTicks = NextTicks()
            };
            SavePolicy.FillHeader(header, state);
            return Write(header, state) ? header : null;
        }

        /// <summary>Lit une sauvegarde. Retourne false si elle n'existe pas ou est illisible.</summary>
        public bool TryLoad(string id, out CampaignState state, out SaveHeader header)
        {
            state = null;
            header = null;
            if (!Exists(id))
            {
                return false;
            }

            string path = GetPath(id);
            try
            {
                SaveFile file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
                if (file == null || file.state == null || file.header == null)
                {
                    return false;
                }
                state = file.state;
                header = file.header;
                header.id = id;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError(LogPrefix + $"Sauvegarde illisible ({path}) : {exception.Message}");
                state = null;
                header = null;
                return false;
            }
        }

        /// <summary>Efface une sauvegarde (demandé par le joueur, ou rotation des sauvegardes automatiques).</summary>
        public bool Delete(string id)
        {
            if (!Exists(id))
            {
                return false;
            }
            try
            {
                File.Delete(GetPath(id));
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError(LogPrefix + $"Impossible d'effacer la sauvegarde {id} : {exception.Message}");
                return false;
            }
        }

        /// <summary>Toutes les sauvegardes, la plus récente en premier (les anciens emplacements sont d'abord convertis).</summary>
        public List<SaveHeader> ListSaves()
        {
            var results = new List<SaveHeader>();
            ListSaves(results);
            return results;
        }

        /// <summary>Remplit la liste avec toutes les sauvegardes, la plus récente en premier.</summary>
        public void ListSaves(List<SaveHeader> results)
        {
            results.Clear();
            MigrateLegacySlots();
            ReadHeaders(results);
        }

        /// <summary>Sauvegarde la plus récente (pour « Continuer »), ou null s'il n'y en a aucune.</summary>
        public SaveHeader GetMostRecent()
        {
            List<SaveHeader> saves = ListSaves();
            return saves.Count > 0 ? saves[0] : null;
        }

        /// <summary>Sauvegarde la plus récente d'une campagne, d'un type donné (null : tous les types).</summary>
        public SaveHeader GetMostRecent(int campaignId, SaveKind? kind = null)
        {
            foreach (SaveHeader header in ListSaves())
            {
                if (header.campaignId == campaignId && (kind == null || header.kind == kind.Value))
                {
                    return header;
                }
            }
            return null;
        }

        /// <summary>Numéro de la prochaine campagne : un de plus que le plus grand numéro déjà sauvegardé.</summary>
        public int GetNextCampaignId()
        {
            var headers = new List<SaveHeader>();
            ReadHeaders(headers);
            int highest = 0;
            foreach (SaveHeader header in headers)
            {
                highest = Mathf.Max(highest, header.campaignId);
            }
            return highest + 1;
        }

        /// <summary>Garde les « keep » sauvegardes automatiques les plus récentes de la campagne et efface les autres. Retourne le nombre effacé.</summary>
        public int TrimAutosaves(int campaignId, int keep)
        {
            var headers = new List<SaveHeader>();
            ReadHeaders(headers);
            int kept = 0;
            int removed = 0;
            foreach (SaveHeader header in headers)
            {
                if (header.campaignId != campaignId || header.kind != SaveKind.Auto)
                {
                    continue;
                }
                if (kept < Mathf.Max(1, keep))
                {
                    kept++;
                }
                else if (Delete(header.id))
                {
                    removed++;
                }
            }
            return removed;
        }

        /// <summary>
        /// Convertit les sauvegardes d'avant l'étape 36 (campaign_slot1.json… : une partie seule) en sauvegardes manuelles,
        /// chacune dans sa propre campagne. L'ancien fichier est renommé en .bak. Retourne le nombre converti.
        /// </summary>
        public int MigrateLegacySlots()
        {
            if (!Directory.Exists(Folder))
            {
                return 0;
            }

            int migrated = 0;
            for (int slot = 1; slot <= LegacySlotCount; slot++)
            {
                string legacyPath = Path.Combine(Folder, $"campaign_slot{slot}.json");
                if (!File.Exists(legacyPath))
                {
                    continue;
                }
                try
                {
                    CampaignState state = JsonUtility.FromJson<CampaignState>(File.ReadAllText(legacyPath));
                    if (state == null)
                    {
                        continue;
                    }
                    if (state.campaignId <= 0)
                    {
                        state.campaignId = GetNextCampaignId();
                    }
                    var header = new SaveHeader
                    {
                        id = $"legacy_slot{slot}",
                        name = $"Ancienne sauvegarde (emplacement {slot})",
                        kind = SaveKind.Manual,
                        savedAtUtcTicks = state.savedAtUtcTicks > 0 ? state.savedAtUtcTicks : File.GetLastWriteTimeUtc(legacyPath).Ticks
                    };
                    SavePolicy.FillHeader(header, state);
                    if (!Exists(header.id) && !Write(header, state))
                    {
                        continue;
                    }
                    string backupPath = legacyPath + ".bak";
                    if (File.Exists(backupPath))
                    {
                        backupPath = legacyPath + "." + DateTime.UtcNow.Ticks + ".bak";
                    }
                    File.Move(legacyPath, backupPath);
                    migrated++;
                }
                catch (Exception exception)
                {
                    Debug.LogError(LogPrefix + $"Conversion impossible de {legacyPath} : {exception.Message}");
                }
            }
            return migrated;
        }

        // ------------------------------------------------------------------

        private string ChooseId(int campaignId, SaveKind kind, string overwriteId)
        {
            switch (kind)
            {
                case SaveKind.Quick:
                    return $"quick_c{campaignId}";
                case SaveKind.Ironman:
                    return $"ironman_c{campaignId}";
                case SaveKind.Turn:
                    return $"turn_c{campaignId}";
                case SaveKind.Manual when !string.IsNullOrEmpty(overwriteId):
                    return Exists(overwriteId) ? overwriteId : null;
            }

            string prefix = kind == SaveKind.Auto ? "auto" : "save";
            string id = $"{prefix}_c{campaignId}_{DateTime.UtcNow.Ticks}";
            for (int suffix = 2; Exists(id); suffix++)
            {
                id = $"{prefix}_c{campaignId}_{DateTime.UtcNow.Ticks}_{suffix}";
            }
            return id;
        }

        private static long NextTicks()
        {
            long now = DateTime.UtcNow.Ticks;
            lastTicks = now > lastTicks ? now : lastTicks + 1;
            return lastTicks;
        }

        private bool Write(SaveHeader header, CampaignState state)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                state.savedAtUtcTicks = header.savedAtUtcTicks;
                var file = new SaveFile { header = header, state = state };
                // Écriture dans un fichier temporaire, puis remplacement : une coupure en pleine écriture
                // ne détruit pas l'ancienne sauvegarde.
                string path = GetPath(header.id);
                string temporaryPath = path + ".tmp";
                File.WriteAllText(temporaryPath, JsonUtility.ToJson(file, true));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(temporaryPath, path);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError(LogPrefix + $"Impossible d'écrire la sauvegarde {header.id} : {exception.Message}");
                return false;
            }
        }

        /// <summary>En-têtes de tous les fichiers .json du dossier, du plus récent au plus ancien.</summary>
        private void ReadHeaders(List<SaveHeader> results)
        {
            if (!Directory.Exists(Folder))
            {
                return;
            }
            foreach (string path in Directory.GetFiles(Folder, "*" + Extension))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (!IsValidId(id) || id.StartsWith("campaign_slot", StringComparison.Ordinal))
                {
                    continue;
                }
                try
                {
                    SaveHeaderEnvelope envelope = JsonUtility.FromJson<SaveHeaderEnvelope>(File.ReadAllText(path));
                    if (envelope?.header == null || envelope.header.campaignId <= 0)
                    {
                        continue;
                    }
                    envelope.header.id = id;
                    results.Add(envelope.header);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning(LogPrefix + $"Fichier ignoré ({path}) : {exception.Message}");
                }
            }
            results.Sort((a, b) => b.savedAtUtcTicks.CompareTo(a.savedAtUtcTicks));
        }
    }
}
