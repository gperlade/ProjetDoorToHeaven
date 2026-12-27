using System;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Menu pause (étape 36, sur le modèle de XCOM 2), à la base et en mission : Échap (quand aucune fenêtre ne l'utilise)
    /// ou le bouton MENU. REPRENDRE, SAUVEGARDER, CHARGER, RECOMMENCER LA MISSION (en mission), OPTIONS (étape 44),
    /// MENU PRINCIPAL et QUITTER LE JEU. En Ironman : ni sauvegarde ni chargement, « SAUVEGARDER ET QUITTER ».
    /// Pendant le menu, le jeu est arrêté : temps de la base en pause, ou temps du combat figé, et touches du jeu coupées.
    /// À la base, F5 fait une sauvegarde rapide et F9 la recharge (hors Ironman).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseMenuHud : MonoBehaviour
    {
        private const string LogPrefix = "[PauseMenuHud] ";
        private const float ToastDuration = 2.5f;
        private static readonly string[] LockedMaps = { "Tactical", "Camera" };

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text infoLabel;
        [Tooltip("Bouton MENU de l'écran (facultatif) : ouvre le menu pause.")]
        [SerializeField] private Button openButton;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button saveButton;
        [SerializeField] private Button loadButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button optionsButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private Text mainMenuLabel;
        [SerializeField] private Button quitButton;
        [SerializeField] private Text quitLabel;
        [SerializeField] private SaveLoadPanel saveLoad;
        [SerializeField] private OptionsPanel options;
        [SerializeField] private GameObject confirmPanel;
        [SerializeField] private Text confirmMessage;
        [SerializeField] private Button confirmYesButton;
        [SerializeField] private Button confirmNoButton;
        [Tooltip("Message bref en bas de l'écran (sauvegarde rapide).")]
        [SerializeField] private Text toastLabel;
        [Tooltip("Base : temps mis en pause pendant le menu.")]
        [SerializeField] private BaseClock clock;
        [Tooltip("En mission : temps du combat figé, RECOMMENCER LA MISSION, pas de sauvegarde manuelle.")]
        [SerializeField] private bool missionContext;
        [Tooltip("F5 : sauvegarde rapide, F9 : chargement rapide (base).")]
        [SerializeField] private bool quickSaveKeys;

        private readonly InputActionLock inputLock = new InputActionLock();
        private CampaignSaveSystem saveSystem;
        private Action pendingConfirmation;
        private int resumeSpeed = -1;
        private float previousTimeScale = 1f;
        private bool timeFrozen;
        private float toastHideTime;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, GameObject root, Text info, Button open, Button resume, Button save, Button load,
            Button restart, Button optionsMenu, Button mainMenu, Text mainMenuText, Button quit, Text quitText, SaveLoadPanel saveLoadPanel,
            OptionsPanel optionsPanel,
            GameObject confirmRoot, Text confirmText, Button confirmYes, Button confirmNo, Text toast, BaseClock baseClock, bool inMission,
            bool quickKeys)
        {
            settings = campaignSettings;
            panel = root;
            infoLabel = info;
            openButton = open;
            resumeButton = resume;
            saveButton = save;
            loadButton = load;
            restartButton = restart;
            optionsButton = optionsMenu;
            options = optionsPanel;
            mainMenuButton = mainMenu;
            mainMenuLabel = mainMenuText;
            quitButton = quit;
            quitLabel = quitText;
            saveLoad = saveLoadPanel;
            confirmPanel = confirmRoot;
            confirmMessage = confirmText;
            confirmYesButton = confirmYes;
            confirmNoButton = confirmNo;
            toastLabel = toast;
            clock = baseClock;
            missionContext = inMission;
            quickSaveKeys = quickKeys;
        }

        private void Awake()
        {
            saveSystem = CampaignSaveSystem.CreateDefault();
            if (panel != null)
            {
                panel.SetActive(false);
            }
            if (confirmPanel != null)
            {
                confirmPanel.SetActive(false);
            }
            SetText(toastLabel, string.Empty);
        }

        private void Start()
        {
            if (missionContext)
            {
                Testing.MissionTestHud.Create(panel, resumeButton, Close); // OUTIL DE TEST (étape 117)
                CombatLogHud.Create(this, FindAnyObjectByType<TurnManager>(), openButton); // étape 128
            }
        }

        private void OnEnable()
        {
            openButton?.onClick.AddListener(Open);
            resumeButton?.onClick.AddListener(Close);
            saveButton?.onClick.AddListener(OnSave);
            loadButton?.onClick.AddListener(OnLoad);
            restartButton?.onClick.AddListener(OnRestart);
            optionsButton?.onClick.AddListener(OnOptions);
            mainMenuButton?.onClick.AddListener(OnMainMenu);
            quitButton?.onClick.AddListener(OnQuit);
            confirmYesButton?.onClick.AddListener(OnConfirmYes);
            confirmNoButton?.onClick.AddListener(CloseConfirmation);
            if (saveLoad != null)
            {
                saveLoad.InGame = true;
                saveLoad.Closed += Refresh;
            }
        }

        private void OnDisable()
        {
            openButton?.onClick.RemoveListener(Open);
            resumeButton?.onClick.RemoveListener(Close);
            saveButton?.onClick.RemoveListener(OnSave);
            loadButton?.onClick.RemoveListener(OnLoad);
            restartButton?.onClick.RemoveListener(OnRestart);
            optionsButton?.onClick.RemoveListener(OnOptions);
            mainMenuButton?.onClick.RemoveListener(OnMainMenu);
            quitButton?.onClick.RemoveListener(OnQuit);
            confirmYesButton?.onClick.RemoveListener(OnConfirmYes);
            confirmNoButton?.onClick.RemoveListener(CloseConfirmation);
            if (saveLoad != null)
            {
                saveLoad.Closed -= Refresh;
            }
            RestoreGame(); // ne jamais laisser le jeu figé ou les touches coupées
        }

        private void Update()
        {
            if (toastLabel != null && toastLabel.text.Length > 0 && Time.unscaledTime >= toastHideTime)
            {
                toastLabel.text = string.Empty;
            }
            if (!quickSaveKeys || IsOpen || Keyboard.current == null || IsTyping())
            {
                return;
            }
            if (Keyboard.current.f5Key.wasPressedThisFrame)
            {
                QuickSave();
            }
            else if (Keyboard.current.f9Key.wasPressedThisFrame)
            {
                QuickLoad();
            }
        }

        /// <summary>Échap est lu après tous les autres scripts : si une fenêtre l'a déjà utilisé, le menu ne bouge pas.</summary>
        private void LateUpdate()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame || UiEscape.ConsumedThisFrame || IsTyping())
            {
                return;
            }
            UiEscape.Consume();
            if (confirmPanel != null && confirmPanel.activeSelf)
            {
                CloseConfirmation();
            }
            else if (saveLoad != null && saveLoad.IsOpen)
            {
                saveLoad.Close();
            }
            else if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            if (IsOpen || panel == null)
            {
                return;
            }
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            FreezeGame();
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            CloseConfirmation();
            if (saveLoad != null && saveLoad.IsOpen)
            {
                saveLoad.Close();
            }
            if (options != null)
            {
                options.Close();
            }
            panel.SetActive(false);
            RestoreGame();
        }

        /// <summary>Boutons et texte selon la partie : Ironman, mission, partie d'essai, progrès non sauvegardés.</summary>
        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            bool ironman = state != null && state.ironman;

            SetActive(saveButton, !ironman && !CampaignSession.IsSimulation);
            SetActive(loadButton, !ironman);
            SetActive(restartButton, missionContext);
            SetInteractable(saveButton, CampaignSession.CanSaveNow);
            SetInteractable(loadButton, saveLoad != null && SavePolicy.CanLoadInGame(state));
            SetInteractable(restartButton, CampaignSession.CanRestartMission || (state == null && missionContext));
            SetInteractable(optionsButton, options != null);
            SetInteractable(mainMenuButton, settings != null);
            SetText(mainMenuLabel, ironman ? "SAUVEGARDER ET QUITTER" : "MENU PRINCIPAL");
            SetText(quitLabel, ironman ? "SAUVEGARDER ET QUITTER LE JEU" : "QUITTER LE JEU");
            SetText(infoLabel, FormatInfo(state, missionContext, CampaignSession.HasUnsavedChanges, CampaignSession.CanSaveNow));
        }

        /// <summary>Texte d'information sous le titre du menu pause.</summary>
        public static string FormatInfo(CampaignState state, bool inMission, bool unsavedChanges, bool canSaveCombat = false)
        {
            if (state == null)
            {
                return inMission ? "Mission d'essai, hors campagne : rien n'est sauvegardé." : "Aucune partie en cours.";
            }
            if (state.simulation)
            {
                return "Simulation d'entraînement : rien n'est sauvegardé."; // étape 155
            }
            string campaign = state.campaignId > 0 ? $"Campagne {state.campaignId}" : "Partie d'essai";
            if (state.options != CampaignOption.None)
            {
                campaign += " (" + CampaignOptionRules.FormatCount(state.options) + ")"; // étape 113
            }
            if (state.ironman)
            {
                return campaign + " — Ironman\nLa partie est sauvegardée automatiquement après chaque action."
                    + (inMission ? "\nEn quittant pendant une mission, le combat reprendra où il en est." : string.Empty);
            }
            if (inMission)
            {
                return campaign + (canSaveCombat
                    ? " — en mission\nLe combat peut être sauvegardé ; il l'est aussi au début de chaque tour."
                    : " — en mission\nPour sauvegarder, attendre son tour et la fin de l'action en cours.");
            }
            if (state.campaignId <= 0)
            {
                return campaign + " (scène lancée directement)\nSAUVEGARDER en fait une campagne.";
            }
            return campaign + (unsavedChanges ? "\nDes progrès ne sont pas sauvegardés." : "\nToute la partie est sauvegardée.");
        }

        // ------------------------------------------------------------------
        // Boutons
        // ------------------------------------------------------------------

        private void OnSave()
        {
            if (saveLoad != null && !saveLoad.OpenSave())
            {
                Refresh();
            }
        }

        private void OnLoad()
        {
            saveLoad?.OpenLoad();
        }

        private void OnOptions()
        {
            options?.Open();
        }

        private void OnRestart()
        {
            Ask("Recommencer la mission depuis son départ ?\nTout ce qui s'est passé depuis le départ sera perdu.", () =>
            {
                string scene;
                if (!CampaignSession.HasCampaign)
                {
                    scene = SceneManager.GetActiveScene().name; // mission d'essai : la scène est rechargée
                }
                else if (!CampaignSession.TryRestartMission(out scene))
                {
                    return;
                }
                if (string.IsNullOrEmpty(scene) && settings != null)
                {
                    scene = settings.MissionScene;
                }
                Debug.Log(LogPrefix + "Mission recommencée.", this);
                LoadScene(scene);
            });
        }

        private void OnMainMenu()
        {
            if (settings == null)
            {
                return;
            }
            LeaveGame("Revenir au menu principal ?", () =>
            {
                CampaignSession.End();
                LoadScene(settings.MainMenuScene);
            });
        }

        private void OnQuit()
        {
            LeaveGame("Quitter le jeu ?", () =>
            {
                Debug.Log(LogPrefix + "Quitter (sans effet dans l'éditeur Unity).", this);
                Application.Quit();
            });
        }

        /// <summary>
        /// Quitter la partie : en Ironman, la partie est d'abord écrite ; en partie normale, une confirmation prévient
        /// si des progrès ne sont pas sauvegardés (ou si une mission est en cours).
        /// </summary>
        private void LeaveGame(string question, Action leave)
        {
            CampaignState state = CampaignSession.Current;
            if (state != null && state.ironman)
            {
                if (!CampaignSession.Checkpoint(SaveTrigger.Exit, settings))
                {
                    Ask("La sauvegarde a échoué (voir la console).\nQuitter quand même ?", leave);
                    return;
                }
                leave();
                return;
            }
            if (state != null && state.simulation)
            {
                Ask(question + "\nLa simulation sera abandonnée.", leave); // étape 155
                return;
            }
            if (state != null && (CampaignSession.HasUnsavedChanges || state.missionInProgress))
            {
                Ask(question + (state.missionInProgress
                    ? "\nLe combat reprendra au début de ce tour : les actions jouées depuis seront perdues."
                    : "\nLes progrès non sauvegardés seront perdus."), leave);
                return;
            }
            leave();
        }

        // ------------------------------------------------------------------
        // Sauvegarde rapide (F5 / F9)
        // ------------------------------------------------------------------

        private void QuickSave()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            if (!CampaignSession.CanSaveNow)
            {
                ShowToast(state.simulation ? "Simulation : rien n'est sauvegardé." : state.ironman ? "Ironman : la partie se sauvegarde toute seule."
                    : state.missionInProgress ? "Sauvegarde rapide : attendre son tour et la fin de l'action en cours." : "Sauvegarde rapide impossible maintenant.");
                return;
            }
            SaveHeader header = CampaignSession.QuickSave(saveSystem);
            ShowToast(header != null ? "Sauvegarde rapide effectuée (F9 pour la recharger)." : "La sauvegarde rapide a échoué (voir la console).");
        }

        private void QuickLoad()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null)
            {
                return;
            }
            if (state.simulation)
            {
                ShowToast("Simulation : rien n'est sauvegardé.");
                return;
            }
            if (!SavePolicy.CanLoadInGame(state))
            {
                ShowToast("Ironman : pas de chargement en cours de partie.");
                return;
            }
            SaveHeader quick = state.campaignId > 0 ? saveSystem.GetMostRecent(state.campaignId, SaveKind.Quick) : null;
            if (quick == null)
            {
                ShowToast("Aucune sauvegarde rapide pour cette campagne (F5 pour en faire une).");
                return;
            }
            if (!CampaignSession.Load(saveSystem, quick.id))
            {
                ShowToast("Sauvegarde rapide illisible (voir la console).");
                return;
            }
            Debug.Log(LogPrefix + "Chargement rapide.", this);
            LoadScene(CampaignSession.GetSceneToLoad(settings));
        }

        private void ShowToast(string message)
        {
            SetText(toastLabel, message);
            toastHideTime = Time.unscaledTime + ToastDuration;
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        private void FreezeGame()
        {
            if (clock != null && resumeSpeed < 0)
            {
                resumeSpeed = clock.SpeedIndex;
                clock.Pause();
            }
            if (missionContext && !timeFrozen)
            {
                previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
                timeFrozen = true;
            }
            inputLock.Lock(InputSystem.actions, LockedMaps, null);
        }

        private void RestoreGame()
        {
            inputLock.Unlock();
            if (timeFrozen)
            {
                Time.timeScale = previousTimeScale;
                timeFrozen = false;
            }
            if (clock != null && resumeSpeed >= 0)
            {
                if (resumeSpeed > 0 && !BaseClock.IsBlocked(CampaignSession.Current))
                {
                    clock.SetSpeed(resumeSpeed);
                }
                resumeSpeed = -1;
            }
        }

        private void LoadScene(string scene)
        {
            RestoreGame();
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene);
        }

        private void Ask(string question, Action onYes)
        {
            pendingConfirmation = onYes;
            SetText(confirmMessage, question);
            if (confirmPanel != null)
            {
                confirmPanel.SetActive(true);
                confirmPanel.transform.SetAsLastSibling();
            }
            else
            {
                OnConfirmYes();
            }
        }

        private void OnConfirmYes()
        {
            Action action = pendingConfirmation;
            CloseConfirmation();
            action?.Invoke();
        }

        private void CloseConfirmation()
        {
            pendingConfirmation = null;
            if (confirmPanel != null)
            {
                confirmPanel.SetActive(false);
            }
        }

        /// <summary>Vrai si le joueur écrit dans un champ de texte (F5, F9 et Échap lui appartiennent alors).</summary>
        private static bool IsTyping()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && selected.TryGetComponent(out InputField field) && field.isFocused;
        }

        private static void SetActive(Component component, bool active)
        {
            if (component != null)
            {
                component.gameObject.SetActive(active);
            }
        }

        private static void SetInteractable(Selectable selectable, bool interactable)
        {
            if (selectable != null)
            {
                selectable.interactable = interactable;
            }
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
