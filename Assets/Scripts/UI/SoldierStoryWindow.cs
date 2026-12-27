using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre PARCOURS (étape 166) : la biographie d'un soldat à gauche, les moments de sa carrière à droite, avec leur date.
    /// Ouverte depuis sa fiche, ou depuis le mémorial pour un soldat tombé. Créée au premier usage par PersonnelHud, qui gère aussi Échap.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SoldierStoryWindow : MonoBehaviour
    {
        private const float Margin = 40f;
        private const float BiographyWidth = 440f;
        private const float HeaderHeight = 120f;
        private static readonly Vector2 WindowSize = new Vector2(1240f, 820f);
        private static readonly Color VeilColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color BoxColor = new Color(0.06f, 0.08f, 0.11f, 1f);
        private static readonly Color SoftColor = new Color(0.82f, 0.85f, 0.89f);

        private Text title;
        private Text biography;
        private Text events;

        public bool IsOpen => gameObject.activeSelf;

        internal string EventsText => events.text;

        internal string BiographyText => biography.text;

        /// <summary>Fenêtre fermée, par-dessus parent. model : bouton dont elle copie l'aspect et la police.</summary>
        public static SoldierStoryWindow Create(Transform parent, Button model)
        {
            RectTransform veil = RuntimeUi.CreatePanel("SoldierStoryWindow", parent, Vector2.zero, Vector2.zero, Vector2.zero, VeilColor);
            RuntimeUi.Stretch(veil, Vector2.zero, Vector2.zero);
            var window = veil.gameObject.AddComponent<SoldierStoryWindow>();
            window.Build(model);
            veil.gameObject.SetActive(false);
            return window;
        }

        private void Build(Button model)
        {
            Font font = model.GetComponentInChildren<Text>(true).font;
            RectTransform box = RuntimeUi.CreatePanel("SoldierStoryBox", transform, new Vector2(0.5f, 0.5f), Vector2.zero, WindowSize, BoxColor);
            title = RuntimeUi.CreateText("StoryTitle", box, font, 32, FontStyle.Bold, TextAnchor.UpperLeft,
                new Vector2(Margin, WindowSize.y - HeaderHeight + 10f), new Vector2(-280f, -30f));
            biography = RuntimeUi.CreateText("StoryBiography", box, font, 23, FontStyle.Italic, TextAnchor.UpperLeft,
                new Vector2(Margin, Margin), new Vector2(Margin + BiographyWidth - WindowSize.x, -HeaderHeight));
            events = RuntimeUi.CreateText("StoryEvents", box, font, 21, FontStyle.Normal, TextAnchor.UpperLeft,
                new Vector2(2f * Margin + BiographyWidth, Margin), new Vector2(-Margin, -HeaderHeight));
            biography.color = SoftColor;
            events.lineSpacing = 1.15f;
            RuntimeUi.ShrinkToFit(title, 18);
            RuntimeUi.ShrinkToFit(biography, 15);
            RuntimeUi.ShrinkToFit(events, 13);

            Button close = RuntimeUi.CloneButton(model, box, "StoryWindowCloseButton", "FERMER");
            var rect = (RectTransform)close.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-24f, -24f);
            rect.sizeDelta = new Vector2(200f, 56f);
            close.interactable = true;
            close.onClick.AddListener(Close);
        }

        public void Open(CampaignState state, SoldierRecord soldier, ProgressionRules rules)
        {
            if (state == null || soldier == null)
            {
                return;
            }
            SoldierDiaries.Update(state); // une promotion ou une décoration d'aujourd'hui y est déjà
            title.text = "PARCOURS — " + CampaignProgression.FormatRankedName(soldier, rules).ToUpperInvariant();
            biography.text = SoldierBiography.Format(soldier);
            events.text = SoldierDiaries.Format(state, soldier, rules);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }
    }
}
