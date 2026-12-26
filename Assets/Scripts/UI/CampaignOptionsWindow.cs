using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre OPTIONS AVANCÉES d'une nouvelle campagne (étape 113) : un bouton OUI / NON par option, avec son explication.
    /// Créée par le menu principal, à partir de ses boutons. Elle ne fait que choisir : la campagne reçoit les options au départ.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampaignOptionsWindow : MonoBehaviour
    {
        private const float RowHeight = 92f;
        private const float FirstRow = 250f;
        private static readonly Color BackColor = new Color(0.06f, 0.08f, 0.11f, 1f);
        private static readonly Color OffColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        private static readonly Color OnColor = new Color(0.62f, 0.44f, 0.10f, 0.95f);

        private readonly List<Button> buttons = new List<Button>();

        /// <summary>Options cochées.</summary>
        public CampaignOption Chosen { get; private set; }

        public bool IsOpen => gameObject.activeSelf;

        /// <summary>Prévient que le choix a changé.</summary>
        public event Action Changed;

        /// <summary>Fenêtre fermée, par-dessus parent. model : bouton dont elle copie l'aspect.</summary>
        public static CampaignOptionsWindow Create(Transform parent, Button model)
        {
            RectTransform root = RuntimeUi.CreatePanel("CampaignOptionsWindow", parent, Vector2.zero, Vector2.zero, Vector2.zero, BackColor);
            RuntimeUi.Stretch(root, Vector2.zero, Vector2.zero);
            var window = root.gameObject.AddComponent<CampaignOptionsWindow>();
            window.Build(model);
            root.gameObject.SetActive(false);
            return window;
        }

        private void Build(Button model)
        {
            Font font = model.GetComponentInChildren<Text>(true).font;
            Text title = RuntimeUi.CreateText("Title", transform, font, 46, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            Place(title.rectTransform, new Vector2(0f, 420f), new Vector2(1400f, 60f));
            title.text = "OPTIONS AVANCÉES";
            Text help = RuntimeUi.CreateText("Help", transform, font, 24, FontStyle.Normal, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            Place(help.rectTransform, new Vector2(0f, 350f), new Vector2(1500f, 40f));
            help.color = new Color(0.72f, 0.75f, 0.80f);
            help.text = "Facultatives, elles se cumulent. Elles ne pourront plus changer une fois la campagne commencée.";
            for (int i = 0; i < CampaignOptionRules.All.Length; i++)
            {
                CampaignOption option = CampaignOptionRules.All[i];
                float y = FirstRow - i * RowHeight;
                Button button = RuntimeUi.CloneButton(model, transform, "Option_" + option, string.Empty);
                Place((RectTransform)button.transform, new Vector2(-560f, y), new Vector2(480f, 74f));
                button.interactable = true;
                button.onClick.AddListener(() => Toggle(option));
                buttons.Add(button);
                Text description = RuntimeUi.CreateText("Description_" + option, transform, font, 24, FontStyle.Normal, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);
                Place(description.rectTransform, new Vector2(255f, y), new Vector2(1080f, 74f));
                description.text = CampaignOptionRules.GetDescription(option);
            }
            Button back = RuntimeUi.CloneButton(model, transform, "Back", "RETOUR");
            Place((RectTransform)back.transform, new Vector2(0f, -400f), new Vector2(360f, 76f));
            back.targetGraphic.color = OffColor;
            back.interactable = true;
            back.onClick.AddListener(Close);
            Refresh();
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Close() => gameObject.SetActive(false);

        /// <summary>Nouvelle campagne : tout est décoché.</summary>
        public void Clear()
        {
            Chosen = CampaignOption.None;
            Refresh();
        }

        internal void Toggle(CampaignOption option)
        {
            Chosen ^= option;
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                CampaignOption option = CampaignOptionRules.All[i];
                bool on = CampaignOptionRules.Has(Chosen, option);
                buttons[i].GetComponentInChildren<Text>(true).text = $"{CampaignOptionRules.GetName(option).ToUpperInvariant()} : {(on ? "OUI" : "NON")}";
                buttons[i].targetGraphic.color = on ? OnColor : OffColor;
            }
            Changed?.Invoke();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !UiEscape.ConsumedThisFrame)
            {
                UiEscape.Consume(); // la fenêtre de nouvelle campagne, dessous, reste ouverte
                Close();
            }
        }
    }
}
