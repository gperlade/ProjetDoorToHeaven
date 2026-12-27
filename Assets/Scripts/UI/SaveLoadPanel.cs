using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre des sauvegardes (étape 36, sur le modèle de XCOM 2), utilisée par le menu principal et le menu pause.
    /// CHARGER : toutes les sauvegardes, la plus récente en haut ; une ligne par sauvegarde (nom, type, campagne, lieu, date du jeu,
    /// budget, soldats, heure d'enregistrement) ; boutons CHARGER et SUPPRIMER.
    /// SAUVEGARDER : un nom (proposé d'après la date du jeu) et NOUVELLE SAUVEGARDE, ou ÉCRASER une sauvegarde manuelle
    /// de la campagne. Toute action qui fait perdre quelque chose demande une confirmation. Échap ferme la fenêtre.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SaveLoadPanel : MonoBehaviour
    {
        private const string LogPrefix = "[SaveLoadPanel] ";

        public enum PanelMode { Load, Save }

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [Tooltip("Contenu de la liste défilante : les lignes y sont ajoutées.")]
        [SerializeField] private RectTransform listParent;
        [Tooltip("Modèle de ligne (désactivé), copié pour chaque sauvegarde.")]
        [SerializeField] private Button rowTemplate;
        [SerializeField] private Text emptyLabel;
        [SerializeField] private Text detailsLabel;
        [Tooltip("Nom et NOUVELLE SAUVEGARDE : visibles seulement pour sauvegarder.")]
        [SerializeField] private GameObject saveGroup;
        [SerializeField] private InputField nameField;
        [SerializeField] private Button newSaveButton;
        [SerializeField] private Button primaryButton;
        [SerializeField] private Text primaryLabel;
        [SerializeField] private Button deleteButton;
        [SerializeField] private Button backButton;
        [SerializeField] private Text messageLabel;
        [SerializeField] private GameObject confirmPanel;
        [SerializeField] private Text confirmMessage;
        [SerializeField] private Button confirmYesButton;
        [SerializeField] private Button confirmNoButton;
        [SerializeField] private Color rowColor = new Color(0.16f, 0.18f, 0.21f, 0.95f);
        [SerializeField] private Color selectedRowColor = new Color(0.12f, 0.30f, 0.42f, 0.95f);
        [Tooltip("Haut des détails : sous le nom de la sauvegarde (SAUVEGARDER) ou tout en haut de la colonne (CHARGER).")]
        [SerializeField] private float detailsTopWithName = -250f;
        [SerializeField] private float detailsTopWithoutName = -24f;

        private readonly List<SaveHeader> saves = new List<SaveHeader>();
        private readonly List<Button> rows = new List<Button>();
        private CampaignSaveSystem saveSystem;
        private PanelMode mode;
        private int selectedIndex = -1;
        private Action pendingConfirmation;

        /// <summary>Vrai pendant une partie (menu pause) : charger prévient alors que les progrès non sauvegardés seront perdus.</summary>
        public bool InGame { get; set; }

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Prévient que la fenêtre s'est fermée (retour au menu qui l'a ouverte).</summary>
        public event Action Closed;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, GameObject root, Text title, RectTransform list, Button template, Text empty,
            Text details, GameObject saveControls, InputField name, Button newSave, Button primary, Text primaryText, Button delete,
            Button back, Text message, GameObject confirmRoot, Text confirmText, Button confirmYes, Button confirmNo)
        {
            settings = campaignSettings;
            panel = root;
            titleLabel = title;
            listParent = list;
            rowTemplate = template;
            emptyLabel = empty;
            detailsLabel = details;
            saveGroup = saveControls;
            nameField = name;
            newSaveButton = newSave;
            primaryButton = primary;
            primaryLabel = primaryText;
            deleteButton = delete;
            backButton = back;
            messageLabel = message;
            confirmPanel = confirmRoot;
            confirmMessage = confirmText;
            confirmYesButton = confirmYes;
            confirmNoButton = confirmNo;
        }

        private void Awake()
        {
            saveSystem = CampaignSaveSystem.CreateDefault();
            if (rowTemplate != null)
            {
                rowTemplate.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            newSaveButton?.onClick.AddListener(OnNewSave);
            primaryButton?.onClick.AddListener(OnPrimary);
            deleteButton?.onClick.AddListener(OnDelete);
            backButton?.onClick.AddListener(Close);
            confirmYesButton?.onClick.AddListener(OnConfirmYes);
            confirmNoButton?.onClick.AddListener(CloseConfirmation);
        }

        private void OnDisable()
        {
            newSaveButton?.onClick.RemoveListener(OnNewSave);
            primaryButton?.onClick.RemoveListener(OnPrimary);
            deleteButton?.onClick.RemoveListener(OnDelete);
            backButton?.onClick.RemoveListener(Close);
            confirmYesButton?.onClick.RemoveListener(OnConfirmYes);
            confirmNoButton?.onClick.RemoveListener(CloseConfirmation);
        }

        private void Update()
        {
            if (!IsOpen || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame || UiEscape.ConsumedThisFrame)
            {
                return;
            }
            UiEscape.Consume();
            if (confirmPanel != null && confirmPanel.activeSelf)
            {
                CloseConfirmation();
            }
            else
            {
                Close();
            }
        }

        /// <summary>Ouvre la liste de toutes les sauvegardes, pour en charger une.</summary>
        public void OpenLoad()
        {
            Open(PanelMode.Load);
        }

        /// <summary>Ouvre la sauvegarde manuelle (impossible en Ironman, en mission ou sans partie).</summary>
        public bool OpenSave()
        {
            if (!CampaignSession.CanSaveNow)
            {
                return false;
            }
            Open(PanelMode.Save);
            return true;
        }

        public void Close()
        {
            CloseConfirmation();
            if (panel != null)
            {
                panel.SetActive(false);
            }
            Closed?.Invoke();
        }

        private void Open(PanelMode panelMode)
        {
            mode = panelMode;
            selectedIndex = -1;
            SetText(titleLabel, mode == PanelMode.Save ? "SAUVEGARDER LA PARTIE" : "CHARGER UNE PARTIE");
            SetText(primaryLabel, mode == PanelMode.Save ? "ÉCRASER" : "CHARGER");
            SetText(messageLabel, string.Empty);
            if (saveGroup != null)
            {
                saveGroup.SetActive(mode == PanelMode.Save);
            }
            if (detailsLabel != null)
            {
                RectTransform details = detailsLabel.rectTransform;
                details.offsetMax = new Vector2(details.offsetMax.x, mode == PanelMode.Save ? detailsTopWithName : detailsTopWithoutName);
            }
            if (nameField != null && mode == PanelMode.Save)
            {
                nameField.characterLimit = SavePolicy.MaxNameLength;
                nameField.text = SavePolicy.DefaultManualName(CampaignSession.Current);
            }
            CloseConfirmation();
            if (panel != null)
            {
                if (panel.TryGetComponent(out Image background))
                {
                    Color color = background.color;
                    color.a = 1f; // étape 158 : les textes de la base se lisaient au travers
                    background.color = color;
                }
                panel.SetActive(true);
                panel.transform.SetAsLastSibling();
            }
            RefreshList();
        }

        // ------------------------------------------------------------------
        // Liste
        // ------------------------------------------------------------------

        private void RefreshList(string selectId = null)
        {
            saveSystem.ListSaves(saves);
            // Pour sauvegarder, seules les sauvegardes de la campagne en cours sont montrées.
            if (mode == PanelMode.Save)
            {
                int campaignId = CampaignSession.Current != null ? CampaignSession.Current.campaignId : -1;
                saves.RemoveAll(header => header.campaignId != campaignId);
            }

            for (int i = 0; i < saves.Count; i++)
            {
                if (i >= rows.Count)
                {
                    Button row = Instantiate(rowTemplate, listParent);
                    int index = i;
                    row.onClick.AddListener(() => Select(index));
                    rows.Add(row);
                }
                rows[i].gameObject.SetActive(true);
                Text label = rows[i].GetComponentInChildren<Text>(true);
                if (label != null)
                {
                    label.text = FormatRow(saves[i]);
                }
            }
            for (int i = saves.Count; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(false);
            }

            if (emptyLabel != null)
            {
                emptyLabel.gameObject.SetActive(saves.Count == 0);
                emptyLabel.text = mode == PanelMode.Save ? "Aucune sauvegarde pour cette campagne : donnez un nom puis NOUVELLE SAUVEGARDE."
                    : "Aucune sauvegarde.";
            }

            int found = selectId != null ? saves.FindIndex(header => header.id == selectId) : -1;
            Select(found >= 0 ? found : (mode == PanelMode.Load && saves.Count > 0 ? 0 : -1));
        }

        /// <summary>Texte d'une ligne : nom et type en gras, puis le résumé et l'heure d'enregistrement.</summary>
        public static string FormatRow(SaveHeader header)
        {
            return $"<b>{header.name}</b>   <color=#9FB3C8>[{SavePolicy.FormatKind(header.kind)}]</color>\n"
                + $"<size=19>{SavePolicy.FormatSummary(header)}\n<color=#9FB3C8>{SavePolicy.FormatSavedAt(header.savedAtUtcTicks)}</color></size>";
        }

        private void Select(int index)
        {
            selectedIndex = index >= 0 && index < saves.Count ? index : -1;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].targetGraphic != null)
                {
                    rows[i].targetGraphic.color = i == selectedIndex ? selectedRowColor : rowColor;
                }
            }

            SaveHeader selected = Selected;
            SetText(detailsLabel, selected == null
                ? (mode == PanelMode.Save ? "Choisissez une sauvegarde manuelle à écraser, ou créez-en une nouvelle." : "Choisissez une sauvegarde.")
                : FormatDetails(selected));
            if (primaryButton != null)
            {
                primaryButton.interactable = selected != null && (mode == PanelMode.Load || selected.kind == SaveKind.Manual);
            }
            if (deleteButton != null)
            {
                deleteButton.interactable = selected != null && !IsRunningIronmanSave(selected);
            }
        }

        private SaveHeader Selected => selectedIndex >= 0 && selectedIndex < saves.Count ? saves[selectedIndex] : null;

        /// <summary>Détails de la sauvegarde choisie (colonne de droite).</summary>
        public static string FormatDetails(SaveHeader header)
        {
            string details = $"<b>{header.name}</b>\n\nType : {SavePolicy.FormatKind(header.kind)}\nCampagne {header.campaignId}"
                + (header.ironman ? " (Ironman)" : string.Empty)
                + $"\nLieu : {header.location}\nDate : {header.gameDate}\nBudget : {CampaignRules.FormatBudget(header.budget)}"
                + $"\nSoldats en vie : {header.soldiers}\n\n{SavePolicy.FormatSavedAt(header.savedAtUtcTicks)}";
            if (header.campaignLost)
            {
                details += "\n<color=#FF7F6E>Campagne perdue.</color>";
            }
            if (header.campaignWon)
            {
                details += "\n<color=#7FE08A>Campagne gagnée.</color>";
            }
            return details;
        }

        /// <summary>On n'efface pas, pendant la partie, le fichier Ironman de cette même partie.</summary>
        private static bool IsRunningIronmanSave(SaveHeader header)
        {
            CampaignState current = CampaignSession.Current;
            return header.kind == SaveKind.Ironman && current != null && current.campaignId == header.campaignId;
        }

        // ------------------------------------------------------------------
        // Actions
        // ------------------------------------------------------------------

        private void OnNewSave()
        {
            SaveHeader header = CampaignSession.SaveManual(saveSystem, nameField != null ? nameField.text : null);
            if (header == null)
            {
                SetText(messageLabel, "Impossible de sauvegarder (voir la console).");
                return;
            }
            Debug.Log(LogPrefix + $"Partie sauvegardée : {header.name} ({header.id}).", this);
            RefreshList(header.id);
            SetText(messageLabel, $"Partie sauvegardée : « {header.name} ».");
        }

        private void OnPrimary()
        {
            SaveHeader selected = Selected;
            if (selected == null)
            {
                return;
            }
            if (mode == PanelMode.Save)
            {
                Ask($"Remplacer « {selected.name} » par la partie actuelle ?", () => Overwrite(selected));
                return;
            }
            if (InGame && CampaignSession.HasCampaign && (CampaignSession.HasUnsavedChanges || CampaignSession.IsMissionInProgress))
            {
                Ask($"Charger « {selected.name} » ?\nLes progrès non sauvegardés de la partie en cours seront perdus.", () => Load(selected));
                return;
            }
            Load(selected);
        }

        private void Overwrite(SaveHeader selected)
        {
            string name = nameField != null && !string.IsNullOrWhiteSpace(nameField.text) ? nameField.text : selected.name;
            SaveHeader header = CampaignSession.SaveManual(saveSystem, name, selected.id);
            if (header == null)
            {
                SetText(messageLabel, "Impossible d'écraser cette sauvegarde (voir la console).");
                return;
            }
            RefreshList(header.id);
            SetText(messageLabel, $"Sauvegarde remplacée : « {header.name} ».");
        }

        private void Load(SaveHeader selected)
        {
            if (settings == null || !CampaignSession.Load(saveSystem, selected.id))
            {
                SetText(messageLabel, "Sauvegarde illisible (voir la console).");
                RefreshList();
                return;
            }
            Debug.Log(LogPrefix + $"Chargement : {selected.name} ({selected.id}).", this);
            Time.timeScale = 1f; // chargé depuis le menu pause d'une mission
            SceneManager.LoadScene(CampaignSession.GetSceneToLoad(settings));
        }

        private void OnDelete()
        {
            SaveHeader selected = Selected;
            if (selected == null)
            {
                return;
            }
            string warning = selected.kind == SaveKind.Ironman ? "\nC'est l'unique sauvegarde de cette campagne Ironman : elle sera perdue." : string.Empty;
            Ask($"Supprimer définitivement « {selected.name} » ?{warning}", () =>
            {
                if (!saveSystem.Delete(selected.id))
                {
                    SetText(messageLabel, "Impossible de supprimer cette sauvegarde (voir la console).");
                }
                else
                {
                    SetText(messageLabel, $"Sauvegarde supprimée : « {selected.name} ».");
                }
                RefreshList();
            });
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
                OnConfirmYes(); // pas de fenêtre de confirmation : on fait l'action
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

        private static void SetText(Text label, string value)
        {
            if (label != null)
            {
                label.text = value;
            }
        }
    }
}
