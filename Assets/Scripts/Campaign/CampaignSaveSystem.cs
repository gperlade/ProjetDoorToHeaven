using System;
using System.IO;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>Résumé d'un emplacement de sauvegarde, pour le menu principal.</summary>
    public readonly struct SaveSlotSummary
    {
        public SaveSlotSummary(int slot, CampaignState state)
        {
            Slot = slot;
            State = state;
        }

        /// <summary>Numéro de l'emplacement, à partir de 1.</summary>
        public int Slot { get; }

        /// <summary>Partie sauvegardée, ou null si l'emplacement est vide.</summary>
        public CampaignState State { get; }

        public bool IsEmpty => State == null;

        /// <summary>« Emplacement 1 : vide » ou « Emplacement 1 : 4 janvier 2027 · 1 000 000 $ · 6 soldats ».</summary>
        public string Format()
        {
            if (IsEmpty)
            {
                return $"Emplacement {Slot} : vide";
            }
            int soldiers = State.LivingSoldierCount;
            return $"Emplacement {Slot} : {CampaignRules.FormatDate(State.CurrentDate)} · {CampaignRules.FormatBudget(State.budget)} · "
                + $"{soldiers} soldat{(soldiers > 1 ? "s" : string.Empty)}";
        }
    }

    /// <summary>
    /// Sauvegarde des campagnes : un fichier texte (JSON) par emplacement, dans le dossier de données du joueur
    /// (Windows : %USERPROFILE%\AppData\LocalLow\&lt;société&gt;\&lt;jeu&gt;\Saves). Le dossier peut être changé (tests).
    /// </summary>
    public sealed class CampaignSaveSystem
    {
        private const string LogPrefix = "[CampaignSaveSystem] ";

        public CampaignSaveSystem(string folder, int slotCount)
        {
            Folder = folder;
            SlotCount = Mathf.Max(1, slotCount);
        }

        /// <summary>Sauvegarde dans le dossier habituel du joueur.</summary>
        public static CampaignSaveSystem CreateDefault(int slotCount)
        {
            return new CampaignSaveSystem(Path.Combine(Application.persistentDataPath, "Saves"), slotCount);
        }

        public string Folder { get; }
        public int SlotCount { get; }

        public string GetSlotPath(int slot)
        {
            return Path.Combine(Folder, $"campaign_slot{slot}.json");
        }

        public bool IsValidSlot(int slot)
        {
            return slot >= 1 && slot <= SlotCount;
        }

        /// <summary>Écrit la partie dans l'emplacement (le fichier précédent est remplacé). Retourne false en cas d'erreur.</summary>
        public bool Save(int slot, CampaignState state)
        {
            if (!IsValidSlot(slot) || state == null)
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(Folder);
                state.savedAtUtcTicks = DateTime.UtcNow.Ticks;
                // Écriture dans un fichier temporaire, puis remplacement : une coupure en pleine écriture
                // ne détruit pas l'ancienne sauvegarde.
                string path = GetSlotPath(slot);
                string temporaryPath = path + ".tmp";
                File.WriteAllText(temporaryPath, JsonUtility.ToJson(state, true));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(temporaryPath, path);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError(LogPrefix + $"Impossible de sauvegarder l'emplacement {slot} : {exception.Message}");
                return false;
            }
        }

        /// <summary>Lit la partie d'un emplacement. Retourne false si l'emplacement est vide ou illisible.</summary>
        public bool TryLoad(int slot, out CampaignState state)
        {
            state = null;
            string path = GetSlotPath(slot);
            if (!IsValidSlot(slot) || !File.Exists(path))
            {
                return false;
            }

            try
            {
                state = JsonUtility.FromJson<CampaignState>(File.ReadAllText(path));
                return state != null;
            }
            catch (Exception exception)
            {
                Debug.LogError(LogPrefix + $"Sauvegarde illisible ({path}) : {exception.Message}");
                state = null;
                return false;
            }
        }

        public SaveSlotSummary GetSummary(int slot)
        {
            TryLoad(slot, out CampaignState state);
            return new SaveSlotSummary(slot, state);
        }

        /// <summary>Emplacement sauvegardé le plus récemment (pour « Continuer »), ou 0 si tous sont vides.</summary>
        public int GetMostRecentSlot()
        {
            int best = 0;
            long bestTicks = long.MinValue;
            for (int slot = 1; slot <= SlotCount; slot++)
            {
                if (TryLoad(slot, out CampaignState state) && state.savedAtUtcTicks > bestTicks)
                {
                    best = slot;
                    bestTicks = state.savedAtUtcTicks;
                }
            }
            return best;
        }
    }
}
