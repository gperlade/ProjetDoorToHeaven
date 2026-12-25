using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Menu principal (scène MainMenu, étape 36, sur le modèle de XCOM 2) :
    /// CONTINUER (la sauvegarde la plus récente, résumée sous le bouton), NOUVELLE CAMPAGNE (avec le choix du mode Ironman),
    /// CHARGER (fenêtre des sauvegardes, SaveLoadPanel), OPTIONS (étape 44) et QUITTER.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuView : MonoBehaviour
    {
        private const string LogPrefix = "[MainMenuView] ";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private Button continueButton;
        [Tooltip("Résumé de la sauvegarde reprise par CONTINUER.")]
        [SerializeField] private Text continueDetails;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button loadButton;
        [SerializeField] private Button optionsButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private SaveLoadPanel saveLoad;
        [SerializeField] private OptionsPanel options;
        [Header("Nouvelle campagne")]
        [SerializeField] private GameObject newCampaignPanel;
        [Tooltip("Un bouton par difficulté, dans l'ordre de CampaignSettings (étape 52).")]
        [SerializeField] private Button[] difficultyButtons = System.Array.Empty<Button>();
        [SerializeField] private Text difficultyDescription;
        [SerializeField] private Color difficultyOnColor = new Color(0.62f, 0.44f, 0.10f, 0.95f);
        [SerializeField] private Button ironmanButton;
        [SerializeField] private Text ironmanLabel;
        [SerializeField] private Text ironmanDescription;
        [SerializeField] private Button startButton;
        [SerializeField] private Button newCampaignBackButton;
        [SerializeField] private Text messageLabel;
        [SerializeField] private Color ironmanOffColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        [SerializeField] private Color ironmanOnColor = new Color(0.55f, 0.16f, 0.12f, 0.95f);

        private CampaignSaveSystem saves;
        private SaveHeader mostRecent;
        private bool ironman;
        private CampaignDifficulty difficulty;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, Button continueGame, Text continueText, Button newGame, Button load,
            Button optionsMenu, Button quit, SaveLoadPanel saveLoadPanel, OptionsPanel optionsPanel, GameObject newCampaignRoot, Button ironmanToggle, Text ironmanText,
            Text ironmanHelp, Button start, Button newCampaignBack, Text message)
        {
            settings = campaignSettings;
            continueButton = continueGame;
            continueDetails = continueText;
            newGameButton = newGame;
            loadButton = load;
            optionsButton = optionsMenu;
            options = optionsPanel;
            quitButton = quit;
            saveLoad = saveLoadPanel;
            newCampaignPanel = newCampaignRoot;
            ironmanButton = ironmanToggle;
            ironmanLabel = ironmanText;
            ironmanDescription = ironmanHelp;
            startButton = start;
            newCampaignBackButton = newCampaignBack;
            messageLabel = message;
        }

        /// <summary>Choix de la difficulté (outils d'éditeur, étape 52).</summary>
        public void ConfigureDifficulty(Button[] buttons, Text description)
        {
            difficultyButtons = buttons ?? System.Array.Empty<Button>();
            difficultyDescription = description;
        }

        private void Awake()
        {
            if (settings == null)
            {
                Debug.LogError(LogPrefix + "Réglages de campagne manquants.", this);
                enabled = false;
                return;
            }
            saves = CampaignSaveSystem.CreateDefault();
            CampaignSession.End(); // revenir au menu quitte la partie en cours
            Time.timeScale = 1f;
        }

        private void OnEnable()
        {
            continueButton?.onClick.AddListener(ContinueGame);
            newGameButton?.onClick.AddListener(OpenNewCampaign);
            loadButton?.onClick.AddListener(OpenLoad);
            optionsButton?.onClick.AddListener(OpenOptions);
            quitButton?.onClick.AddListener(Quit);
            ironmanButton?.onClick.AddListener(ToggleIronman);
            startButton?.onClick.AddListener(StartCampaign);
            newCampaignBackButton?.onClick.AddListener(CloseNewCampaign);
            if (saveLoad != null)
            {
                saveLoad.InGame = false;
                saveLoad.Closed += RefreshContinue;
            }
        }

        private void OnDisable()
        {
            continueButton?.onClick.RemoveListener(ContinueGame);
            newGameButton?.onClick.RemoveListener(OpenNewCampaign);
            loadButton?.onClick.RemoveListener(OpenLoad);
            optionsButton?.onClick.RemoveListener(OpenOptions);
            quitButton?.onClick.RemoveListener(Quit);
            ironmanButton?.onClick.RemoveListener(ToggleIronman);
            startButton?.onClick.RemoveListener(StartCampaign);
            newCampaignBackButton?.onClick.RemoveListener(CloseNewCampaign);
            if (saveLoad != null)
            {
                saveLoad.Closed -= RefreshContinue;
            }
        }

        private void Start()
        {
            if (optionsButton != null)
            {
                optionsButton.interactable = options != null;
            }
            newCampaignPanel?.SetActive(false);
            for (int i = 0; i < difficultyButtons.Length && i < settings.DifficultyLevels.Length; i++)
            {
                CampaignDifficulty choice = settings.DifficultyLevels[i].id;
                difficultyButtons[i]?.onClick.AddListener(() => ChooseDifficulty(choice)); // le bouton disparaît avec la scène
            }
            SetText(messageLabel, string.Empty);
            RefreshContinue();
        }

        private void Update()
        {
            // Échap ferme la fenêtre de nouvelle campagne (la fenêtre des sauvegardes gère la sienne).
            if (newCampaignPanel != null && newCampaignPanel.activeSelf && Keyboard.current != null
                && Keyboard.current.escapeKey.wasPressedThisFrame && !UiEscape.ConsumedThisFrame)
            {
                UiEscape.Consume();
                CloseNewCampaign();
            }
        }

        /// <summary>CONTINUER : actif s'il existe une sauvegarde ; son résumé est affiché sous le bouton.</summary>
        private void RefreshContinue()
        {
            mostRecent = saves != null ? saves.GetMostRecent() : null;
            if (continueButton != null)
            {
                continueButton.interactable = mostRecent != null;
            }
            SetText(continueDetails, mostRecent == null ? "Aucune sauvegarde"
                : mostRecent.name + " — " + SavePolicy.FormatSummary(mostRecent));
        }

        private void ContinueGame()
        {
            mostRecent = saves.GetMostRecent();
            if (mostRecent == null)
            {
                RefreshContinue();
                return;
            }
            if (!CampaignSession.Load(saves, mostRecent.id))
            {
                SetText(messageLabel, "La dernière sauvegarde est illisible (voir la console).");
                return;
            }
            Debug.Log(LogPrefix + $"Continuer : {mostRecent.name} ({mostRecent.id}).", this);
            SceneManager.LoadScene(CampaignSession.GetSceneToLoad(settings));
        }

        private void OpenLoad()
        {
            SetText(messageLabel, string.Empty);
            saveLoad?.OpenLoad();
        }

        private void OpenOptions()
        {
            SetText(messageLabel, string.Empty);
            options?.Open();
        }

        private void OpenNewCampaign()
        {
            ironman = false;
            RefreshIronman();
            ChooseDifficulty(CampaignDifficulty.Veteran);
            SetText(messageLabel, string.Empty);
            newCampaignPanel?.SetActive(true);
            newCampaignPanel?.transform.SetAsLastSibling();
        }

        private void CloseNewCampaign()
        {
            newCampaignPanel?.SetActive(false);
        }

        private void ChooseDifficulty(CampaignDifficulty choice)
        {
            difficulty = choice;
            for (int i = 0; i < difficultyButtons.Length && i < settings.DifficultyLevels.Length; i++)
            {
                if (difficultyButtons[i] != null && difficultyButtons[i].targetGraphic != null)
                {
                    difficultyButtons[i].targetGraphic.color = settings.DifficultyLevels[i].id == choice ? difficultyOnColor : ironmanOffColor;
                }
            }
            DifficultyLevel level = settings.GetDifficulty(choice);
            SetText(difficultyDescription, level.description + "\n<color=#8A8A8A>" + DifficultyRules.FormatEffects(level, settings.StartingBudget) + "</color>");
        }

        private void ToggleIronman()
        {
            ironman = !ironman;
            RefreshIronman();
        }

        private void RefreshIronman()
        {
            SetText(ironmanLabel, ironman ? "MODE IRONMAN : OUI" : "MODE IRONMAN : NON");
            if (ironmanButton != null && ironmanButton.targetGraphic != null)
            {
                ironmanButton.targetGraphic.color = ironman ? ironmanOnColor : ironmanOffColor;
            }
            SetText(ironmanDescription, ironman
                ? "Une seule sauvegarde, écrite automatiquement après chaque action.\nImpossible de recharger une partie : chaque décision est définitive."
                : "Sauvegardes libres depuis le menu pause (Échap), sauvegarde rapide F5 / F9,\net sauvegardes automatiques au départ et au retour de mission.");
        }

        private void StartCampaign()
        {
            CampaignState state = CampaignRules.CreateNew(settings, null, difficulty);
            if (!CampaignSession.StartNewCampaign(state, ironman, saves, settings.MaxAutosaves))
            {
                CampaignSession.End();
                SetText(messageLabel, "Impossible de créer la sauvegarde (voir la console).");
                return;
            }
            Debug.Log(LogPrefix + $"Nouvelle campagne {state.campaignId}{(ironman ? " (Ironman)" : string.Empty)}, difficulté {DifficultyRules.GetName(difficulty)}.", this);
            SceneManager.LoadScene(settings.BaseScene);
        }

        private void Quit()
        {
            Debug.Log(LogPrefix + "Quitter (sans effet dans l'éditeur Unity).", this);
            Application.Quit();
        }

        private static void SetText(Text label, string value)
        {
            if (label != null)
            {
                label.text = value;
            }
        }
    }
}
