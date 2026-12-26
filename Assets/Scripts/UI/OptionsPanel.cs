using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Menu des options (étape 44), ouvert depuis le menu principal et le menu pause : onglets JEU, CAMÉRA, AFFICHAGE, SON, COMMANDES et AIDE.
    /// Chaque changement s'applique tout de suite ; le fichier des préférences est écrit à la fermeture (RETOUR ou Échap).
    /// Les réglages viennent d'OptionCatalog ; les touches sont dans ControlsPage, l'aide dans HelpPage.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OptionsPanel : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [Tooltip("Boutons des onglets, dans l'ordre d'OptionTab.")]
        [SerializeField] private Button[] tabButtons = new Button[0];
        [SerializeField] private RectTransform rowList;
        [Tooltip("Modèle d'une ligne (désactivé), copié pour chaque réglage.")]
        [SerializeField] private OptionRow rowTemplate;
        [Tooltip("Onglet COMMANDES (étape 62).")]
        [SerializeField] private ControlsPage controlsPage;
        [Tooltip("Onglet AIDE (étape 60).")]
        [SerializeField] private HelpPage helpPage;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button backButton;
        [SerializeField] private Color tabColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        [SerializeField] private Color activeTabColor = new Color(0.12f, 0.30f, 0.42f, 0.95f);

        private readonly List<OptionRow> rows = new List<OptionRow>();
        private OptionTab currentTab;

        /// <summary>Prévient que la fenêtre vient d'être fermée.</summary>
        public event Action Closed;

        /// <summary>Au-delà, la liste réduit la hauteur des lignes pour tout montrer.</summary>
        private const int MaxTallRows = 6;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Onglet affiché (pour les tests).</summary>
        public OptionTab CurrentTab => currentTab;

        /// <summary>Lignes affichées (pour les tests).</summary>
        internal IReadOnlyList<OptionRow> Rows => rows;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GameObject root, Button[] tabs, RectTransform list, OptionRow template, ControlsPage controls,
            HelpPage help, Button reset, Button back)
        {
            helpPage = help;
            panel = root;
            tabButtons = tabs;
            rowList = list;
            rowTemplate = template;
            controlsPage = controls;
            resetButton = reset;
            backButton = back;
        }

        private void Awake()
        {
            if (panel != null)
            {
                panel.SetActive(false);
            }
            for (int i = 0; i < tabButtons.Length; i++)
            {
                var tab = (OptionTab)i;
                tabButtons[i].onClick.AddListener(() => ShowTab(tab));
            }
            resetButton?.onClick.AddListener(ResetAll);
            backButton?.onClick.AddListener(Close);
        }

        private void Update()
        {
            bool choosingKey = controlsPage != null && controlsPage.IsListening; // Échap renonce d'abord au changement de touche
            if (IsOpen && !choosingKey && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !UiEscape.ConsumedThisFrame)
            {
                UiEscape.Consume();
                Close();
            }
        }

        public void Open()
        {
            if (IsOpen || panel == null)
            {
                return;
            }
            CreateRows();
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            ShowTab(currentTab);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            GameOptionsStore.Save();
            panel.SetActive(false);
            Closed?.Invoke();
        }

        public void ShowTab(OptionTab tab)
        {
            currentTab = tab;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i].targetGraphic != null)
                {
                    tabButtons[i].targetGraphic.color = i == (int)tab ? activeTabColor : tabColor;
                }
            }
            int shown = 0;
            foreach (OptionRow row in rows)
            {
                bool visible = row.Entry.Tab == tab;
                row.gameObject.SetActive(visible);
                shown += visible ? 1 : 0;
            }
            foreach (OptionRow row in rows)
            {
                row.SetCompact(shown > MaxTallRows);
            }
            controlsPage?.gameObject.SetActive(tab == OptionTab.Controls);
            helpPage?.gameObject.SetActive(tab == OptionTab.Help);
            RefreshRows();
            ClearSelection();
        }

        private void CreateRows()
        {
            if (rows.Count > 0 || rowTemplate == null)
            {
                return;
            }
            foreach (OptionEntry entry in OptionCatalog.Create(OptionCatalog.GetScreenResolutions(Screen.resolutions)))
            {
                OptionRow row = Instantiate(rowTemplate, rowList);
                row.name = "Option_" + entry.Label;
                row.Bind(entry, OnStep);
                rows.Add(row);
            }
        }

        private void OnStep(OptionRow row, int direction)
        {
            row.Entry.Step(GameOptionsStore.Current, direction);
            GameOptionsStore.Apply(GameOptionsStore.Current);
            if (row.Entry.ChangesWindow)
            {
                GameOptionsStore.ApplyWindow(GameOptionsStore.Current);
            }
            RefreshRows();
            ClearSelection();
        }

        /// <summary>Onglet COMMANDES : remet seulement les touches. Autres onglets : tout sauf les touches.</summary>
        private void ResetAll()
        {
            if (currentTab == OptionTab.Controls && controlsPage != null)
            {
                controlsPage.ResetKeys();
                ClearSelection();
                return;
            }
            GameOptions before = GameOptionsStore.Current;
            GameOptionsStore.ResetToDefaults();
            GameOptions after = GameOptionsStore.Current;
            GameOptionsStore.Apply(after);
            if (before.fullscreen != after.fullscreen || before.resolutionWidth != after.resolutionWidth || before.resolutionHeight != after.resolutionHeight)
            {
                GameOptionsStore.ApplyWindow(after);
            }
            RefreshRows();
            ClearSelection();
        }

        private void RefreshRows()
        {
            foreach (OptionRow row in rows)
            {
                row.Refresh(GameOptionsStore.Current);
            }
        }

        /// <summary>Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le dernier bouton.</summary>
        private static void ClearSelection()
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
