using System.Collections.Generic;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>Onglet AIDE des options (étape 60) : tous les conseils du jeu, à relire à tout moment.</summary>
    [DisallowMultipleComponent]
    public sealed class HelpPage : MonoBehaviour
    {
        private const string HighlightColor = "#E0B45A";
        private const string PlaceColor = "#8FA3AD";

        [SerializeField] private RectTransform listContent;
        [SerializeField] private PersonnelRow rowTemplate;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text bodyLabel;
        [SerializeField] private Text seenLabel;
        [Tooltip("Les conseils déjà lus s'afficheront de nouveau en jeu.")]
        [SerializeField] private Button resetButton;

        private readonly List<GameObject> lines = new List<GameObject>();
        private int selected;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(RectTransform content, PersonnelRow row, Text title, Text body, Text seen, Button reset)
        {
            listContent = content;
            rowTemplate = row;
            titleLabel = title;
            bodyLabel = body;
            seenLabel = seen;
            resetButton = reset;
        }

        private void Awake()
        {
            rowTemplate?.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            resetButton?.onClick.AddListener(ShowAgain);
            Refresh();
        }

        private void OnDisable()
        {
            resetButton?.onClick.RemoveListener(ShowAgain);
        }

        internal void Select(int index)
        {
            selected = index;
            Refresh();
        }

        private void ShowAgain()
        {
            GameOptionsStore.Current.seenTips.Clear();
            GameOptionsStore.Current.showTips = true;
            Refresh();
        }

        private void Refresh()
        {
            UiList.Clear(lines);
            IReadOnlyList<TipData> tips = TipCatalog.All;
            for (int i = 0; i < tips.Count; i++)
            {
                int index = i;
                string text = $"<color={PlaceColor}>{(tips[i].Place == TipPlace.Mission ? "Mission" : "Base")}</color>   {tips[i].Title}";
                PersonnelRow row = UiList.AddRow(lines, rowTemplate, listContent,
                    i == selected ? $"<color={HighlightColor}><b>{text}</b></color>" : text, i == selected ? null : () => Select(index), null);
                row?.SetButtonTexts("LIRE", null);
            }
            TipData tip = tips[Mathf.Clamp(selected, 0, tips.Count - 1)];
            SetText(titleLabel, tip.Title);
            SetText(bodyLabel, TipCatalog.FormatBody(tip, InputSystem.actions));
            SetText(seenLabel, FormatSeen(GameOptionsStore.Current));
        }

        /// <summary>« Conseils déjà lus en jeu : 4 sur 29 », avec une mention s'ils sont coupés.</summary>
        internal static string FormatSeen(GameOptions options)
        {
            return $"Conseils déjà lus en jeu : {TipCatalog.CountSeen(options)} sur {TipCatalog.All.Count}"
                + (options.showTips ? string.Empty : "\nConseils coupés (onglet JEU).");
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
