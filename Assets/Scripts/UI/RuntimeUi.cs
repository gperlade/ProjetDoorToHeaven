using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Éléments d'interface créés pendant le jeu, sans reconstruire la scène : un bouton est la copie d'un bouton existant (même police,
    /// mêmes couleurs de survol), un texte prend la police d'un texte existant.
    /// </summary>
    public static class RuntimeUi
    {
        /// <summary>Copie d'un bouton, sans ses clics ni la touche écrite dessus. La copie est la dernière de parent.</summary>
        public static Button CloneButton(Button model, Transform parent, string name, string text)
        {
            Button copy = Object.Instantiate(model, parent);
            copy.name = name;
            copy.onClick = new Button.ButtonClickedEvent();
            foreach (KeyLabel key in copy.GetComponentsInChildren<KeyLabel>(true))
            {
                Object.DestroyImmediate(key); // sinon il remettrait le texte du bouton copié
            }
            if (copy.TryGetComponent(out HoverTip tip))
            {
                Object.DestroyImmediate(tip); // l'info-bulle parlait du bouton copié (étape 152)
            }
            Text label = copy.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.text = text;
            }
            return copy;
        }

        /// <summary>Bouton centré au bas de son parent, avec son action.</summary>
        public static void PlaceAtBottom(Button button, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction clicked)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            button.interactable = true;
            button.onClick.AddListener(clicked);
        }

        /// <summary>Rectangle de couleur, accroché au point anchor de son parent (0,5 et 0,5 : le milieu).</summary>
        public static RectTransform CreatePanel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.gameObject.AddComponent<Image>().color = color;
            return rect;
        }

        /// <summary>Texte étiré dans son parent, avec une marge en bas à gauche (min) et en haut à droite (max, négative).</summary>
        public static Text CreateText(string name, Transform parent, Font font, int size, FontStyle style, TextAnchor alignment, Vector2 min, Vector2 max)
        {
            RectTransform rect = CreateRect(name, parent);
            Stretch(rect, min, max);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = Color.white;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        /// <summary>
        /// Rend tout à fait opaque le fond des grandes fenêtres de la scène : à 97 %, les textes blancs de la base se lisaient encore derrière.
        /// Les petits panneaux et les voiles sombres (moins de 90 %) gardent leur transparence.
        /// </summary>
        public static void MakeWindowsOpaque()
        {
            foreach (Image image in Object.FindObjectsByType<Image>(FindObjectsInactive.Include))
            {
                Vector2 size = image.rectTransform.sizeDelta; // taille fixée par les outils : connue même si la fenêtre est fermée
                Color color = image.color;
                if (color.a >= 0.9f && color.a < 1f && size.x >= MinWindowSize.x && size.y >= MinWindowSize.y)
                {
                    color.a = 1f;
                    image.color = color;
                }
            }
        }

        /// <summary>
        /// Un texte trop long pour son cadre rapetisse, jusqu'à minSize, au lieu de passer sous un bouton ou de sortir de la fenêtre (étape 158).
        /// Les trois réglages vont ensemble : sans « Truncate », Unity laisse déborder et ne réduit rien.
        /// </summary>
        public static void ShrinkToFit(Text text, int minSize)
        {
            if (text == null)
            {
                return;
            }
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextMaxSize = text.fontSize;
            text.resizeTextMinSize = Mathf.Min(minSize, text.fontSize);
            text.resizeTextForBestFit = true;
        }

        private static readonly Vector2 MinWindowSize = new Vector2(700f, 400f);

        public static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = min;
            rect.offsetMax = max;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var target = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rect = (RectTransform)target.transform;
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
