using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Menu principal (scène MainMenu) : Continuer, Nouvelle partie, Charger, Quitter.
    /// « Nouvelle partie » et « Charger » ouvrent la liste des emplacements de sauvegarde.
    /// Écraser une partie existante demande un second clic sur le même emplacement.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuView : MonoBehaviour
    {
        private const string LogPrefix = "[MainMenuView] ";

        private enum SlotMode { None, NewGame, Load }

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button loadButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private GameObject slotPanel;
        [SerializeField] private Text slotTitle;
        [SerializeField] private Button[] slotButtons;
        [SerializeField] private Text[] slotLabels;
        [SerializeField] private Button slotBackButton;
        [SerializeField] private Text messageLabel;

        private CampaignSaveSystem saves;
        private SlotMode mode;
        private int overwriteSlot;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, Button continueGame, Button newGame, Button load, Button quit,
            GameObject slotsRoot, Text slotsTitle, Button[] slots, Text[] slotTexts, Button slotsBack, Text message)
        {
            settings = campaignSettings;
            continueButton = continueGame;
            newGameButton = newGame;
            loadButton = load;
            quitButton = quit;
            slotPanel = slotsRoot;
            slotTitle = slotsTitle;
            slotButtons = slots;
            slotLabels = slotTexts;
            slotBackButton = slotsBack;
            messageLabel = message;
        }

        private void Awake()
        {
            if (settings == null)
            {
                Debug.LogError(LogPrefix + "Réglages de campagne manquants.", this);
                enabled = false;
                return;
            }
            saves = CampaignSaveSystem.CreateDefault(settings.SaveSlotCount);
            CampaignSession.End(); // revenir au menu quitte la partie en cours
        }

        private void OnEnable()
        {
            continueButton?.onClick.AddListener(ContinueGame);
            newGameButton?.onClick.AddListener(OpenNewGame);
            loadButton?.onClick.AddListener(OpenLoad);
            quitButton?.onClick.AddListener(Quit);
            slotBackButton?.onClick.AddListener(CloseSlots);
            for (int i = 0; slotButtons != null && i < slotButtons.Length; i++)
            {
                int slot = i + 1;
                slotButtons[i].onClick.AddListener(() => OnSlotClicked(slot));
            }
        }

        private void OnDisable()
        {
            continueButton?.onClick.RemoveListener(ContinueGame);
            newGameButton?.onClick.RemoveListener(OpenNewGame);
            loadButton?.onClick.RemoveListener(OpenLoad);
            quitButton?.onClick.RemoveListener(Quit);
            slotBackButton?.onClick.RemoveListener(CloseSlots);
            for (int i = 0; slotButtons != null && i < slotButtons.Length; i++)
            {
                slotButtons[i].onClick.RemoveAllListeners();
            }
        }

        private void Start()
        {
            CloseSlots();
        }

        private void ContinueGame()
        {
            int slot = saves.GetMostRecentSlot();
            if (slot > 0)
            {
                LoadSlot(slot);
            }
        }

        private void OpenNewGame()
        {
            OpenSlots(SlotMode.NewGame, "NOUVELLE PARTIE : choisissez un emplacement");
        }

        private void OpenLoad()
        {
            OpenSlots(SlotMode.Load, "CHARGER UNE PARTIE");
        }

        private void OpenSlots(SlotMode slotMode, string title)
        {
            mode = slotMode;
            overwriteSlot = 0;
            if (slotTitle != null)
            {
                slotTitle.text = title;
            }
            SetMessage(string.Empty);
            RefreshSlots();
            slotPanel?.SetActive(true);
        }

        private void CloseSlots()
        {
            mode = SlotMode.None;
            overwriteSlot = 0;
            slotPanel?.SetActive(false);
            SetMessage(string.Empty);
            if (continueButton != null)
            {
                continueButton.interactable = saves != null && saves.GetMostRecentSlot() > 0;
            }
        }

        private void RefreshSlots()
        {
            for (int i = 0; slotButtons != null && i < slotButtons.Length; i++)
            {
                int slot = i + 1;
                bool exists = slot <= saves.SlotCount;
                slotButtons[i].gameObject.SetActive(exists);
                if (!exists)
                {
                    continue;
                }

                SaveSlotSummary summary = saves.GetSummary(slot);
                slotButtons[i].interactable = mode == SlotMode.NewGame || !summary.IsEmpty;
                if (slotLabels != null && i < slotLabels.Length && slotLabels[i] != null)
                {
                    slotLabels[i].text = summary.Format();
                }
            }
        }

        private void OnSlotClicked(int slot)
        {
            if (mode == SlotMode.Load)
            {
                LoadSlot(slot);
                return;
            }
            if (mode != SlotMode.NewGame)
            {
                return;
            }

            // Une partie existe déjà : il faut cliquer une seconde fois pour l'écraser.
            if (!saves.GetSummary(slot).IsEmpty && overwriteSlot != slot)
            {
                overwriteSlot = slot;
                SetMessage($"L'emplacement {slot} contient une partie : cliquez à nouveau dessus pour l'écraser.");
                return;
            }

            CampaignState state = CampaignRules.CreateNew(settings);
            if (!saves.Save(slot, state))
            {
                SetMessage("Impossible de créer la sauvegarde (voir la console).");
                return;
            }
            Debug.Log(LogPrefix + $"Nouvelle partie dans l'emplacement {slot}.", this);
            CampaignSession.Begin(state, slot);
            SceneManager.LoadScene(settings.BaseScene);
        }

        private void LoadSlot(int slot)
        {
            if (!saves.TryLoad(slot, out CampaignState state))
            {
                SetMessage($"L'emplacement {slot} est vide ou illisible.");
                return;
            }
            Debug.Log(LogPrefix + $"Partie de l'emplacement {slot} chargée.", this);
            CampaignSession.Begin(state, slot);
            SceneManager.LoadScene(settings.BaseScene);
        }

        private void Quit()
        {
            Debug.Log(LogPrefix + "Quitter (sans effet dans l'éditeur Unity).", this);
            Application.Quit();
        }

        private void SetMessage(string message)
        {
            if (messageLabel != null)
            {
                messageLabel.text = message;
            }
        }
    }
}
