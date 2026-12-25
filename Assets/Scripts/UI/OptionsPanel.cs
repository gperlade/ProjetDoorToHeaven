using System;
using System.Collections.Generic;
using System.Text;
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
    /// Les réglages viennent d'OptionCatalog, la liste des touches de ControlsCatalog, l'aide de TipCatalog.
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
        [Tooltip("Onglet COMMANDES : deux colonnes, chacune avec les textes puis les touches.")]
        [SerializeField] private GameObject controlsRoot;
        [SerializeField] private Text[] controlLabels = new Text[0];
        [SerializeField] private Text[] controlKeys = new Text[0];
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

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Onglet affiché (pour les tests).</summary>
        public OptionTab CurrentTab => currentTab;

        /// <summary>Lignes affichées (pour les tests).</summary>
        internal IReadOnlyList<OptionRow> Rows => rows;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GameObject root, Button[] tabs, RectTransform list, OptionRow template, GameObject controls, Text[] labels,
            Text[] keys, HelpPage help, Button reset, Button back)
        {
            helpPage = help;
            panel = root;
            tabButtons = tabs;
            rowList = list;
            rowTemplate = template;
            controlsRoot = controls;
            controlLabels = labels;
            controlKeys = keys;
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
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !UiEscape.ConsumedThisFrame)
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
            foreach (OptionRow row in rows)
            {
                row.gameObject.SetActive(row.Entry.Tab == tab);
            }
            if (controlsRoot != null)
            {
                controlsRoot.SetActive(tab == OptionTab.Controls);
            }
            helpPage?.gameObject.SetActive(tab == OptionTab.Help);
            if (tab == OptionTab.Controls)
            {
                RefreshControls();
            }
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

        private void ResetAll()
        {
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

        private void RefreshControls()
        {
            int columns = Mathf.Min(controlLabels.Length, controlKeys.Length);
            if (columns == 0)
            {
                return;
            }
            int perColumn = Mathf.CeilToInt(ControlsCatalog.Count / (float)columns);
            for (int column = 0; column < columns; column++)
            {
                var labels = new StringBuilder();
                var keys = new StringBuilder();
                for (int i = column * perColumn; i < Mathf.Min(ControlsCatalog.Count, (column + 1) * perColumn); i++)
                {
                    labels.AppendLine(ControlsCatalog.GetLabel(i));
                    keys.AppendLine(ControlsCatalog.GetKeys(i, InputSystem.actions));
                }
                controlLabels[column].text = labels.ToString();
                controlKeys[column].text = keys.ToString();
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
