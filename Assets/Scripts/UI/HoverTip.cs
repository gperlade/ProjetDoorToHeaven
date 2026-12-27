using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Info-bulle d'un élément d'interface (étape 152) : la souris s'y arrête un instant, et un petit texte l'explique. Le texte est demandé au
    /// moment de l'afficher : il peut donc dire pourquoi un bouton est grisé. Un bouton grisé reçoit quand même le survol.
    /// L'élément doit être visé par la souris (raycastTarget) : c'est toujours le cas d'un bouton, Attach s'en charge pour un texte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HoverTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Func<string> getText;

        /// <summary>Bulle à droite de l'élément, et non au-dessus : une colonne reste lisible.</summary>
        internal bool IsBeside { get; private set; }

        /// <summary>Vrai tant que la souris est dessus, même avant que la bulle n'apparaisse.</summary>
        internal bool IsHovered { get; private set; }

        /// <summary>Texte à montrer maintenant (vide : pas d'info-bulle).</summary>
        internal string Text => getText != null ? getText() ?? string.Empty : string.Empty;

        public static HoverTip Attach(Component target, Func<string> text, bool beside = false)
        {
            if (target == null || text == null)
            {
                return null;
            }
            if (!target.TryGetComponent(out HoverTip tip))
            {
                tip = target.gameObject.AddComponent<HoverTip>();
            }
            tip.getText = text;
            tip.IsBeside = beside;
            if (target.TryGetComponent(out Graphic graphic))
            {
                graphic.raycastTarget = true;
            }
            return tip;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            IsHovered = true;
            HoverTipBubble.For(this)?.Follow(this);
        }

        public void OnPointerExit(PointerEventData eventData) => Leave();

        private void OnDisable() => Leave();

        private void Leave()
        {
            IsHovered = false;
            HoverTipBubble.Leave(this);
        }
    }

    /// <summary>La bulle elle-même : une seule par Canvas, au-dessus de tout le reste, et transparente aux clics.</summary>
    [DisallowMultipleComponent]
    internal sealed class HoverTipBubble : MonoBehaviour
    {
        /// <summary>Attente avant de l'afficher : passer sur un bouton pour cliquer ne doit pas la faire apparaître.</summary>
        internal const float Delay = 0.45f;
        /// <summary>D'un bouton à son voisin, la bulle suit sans attendre.</summary>
        private const float ChainDelay = 0.3f;
        private const float RefreshDelay = 0.25f;
        private const float MaxTextWidth = 430f;
        private const float Gap = 8f;
        private const int SortingOrder = 900;
        private static readonly Vector2 Padding = new Vector2(14f, 10f);
        private static readonly Color BackColor = new Color(0.03f, 0.05f, 0.08f, 0.97f);
        private static readonly Color BorderColor = new Color(0.35f, 0.62f, 0.8f, 0.9f);

        private static HoverTipBubble current;

        private RectTransform root;
        private RectTransform panel;
        private Text label;
        private HoverTip owner;
        private float showTime;
        private float nextRefresh;
        private float hiddenTime = float.NegativeInfinity;

        internal static HoverTipBubble Current => current;
        internal bool IsShown => panel != null && panel.gameObject.activeSelf;
        internal string Label => IsShown ? label.text : string.Empty;
        internal RectTransform Panel => panel;

        /// <summary>La bulle du Canvas de cet élément, créée la première fois.</summary>
        internal static HoverTipBubble For(HoverTip tip)
        {
            Canvas canvas = tip.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return null;
            }
            canvas = canvas.rootCanvas;
            if (current == null || current.root != canvas.transform)
            {
                current?.Hide();
                current = canvas.GetComponentInChildren<HoverTipBubble>(true);
            }
            if (current == null)
            {
                Text model = tip.GetComponentInChildren<Text>(true);
                model = model != null ? model : canvas.GetComponentInChildren<Text>(true);
                current = model != null ? Create((RectTransform)canvas.transform, model.font) : null;
            }
            return current;
        }

        internal static void Leave(HoverTip tip)
        {
            if (current != null && current.owner == tip)
            {
                current.Hide();
            }
        }

        internal void Follow(HoverTip tip)
        {
            owner = tip;
            showTime = Time.unscaledTime + (IsShown || Time.unscaledTime - hiddenTime < ChainDelay ? 0f : Delay);
        }

        private static HoverTipBubble Create(RectTransform canvas, Font font)
        {
            RectTransform back = RuntimeUi.CreatePanel("HoverTip", canvas, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, BackColor);
            back.GetComponent<Image>().raycastTarget = false;
            var sorting = back.gameObject.AddComponent<Canvas>();
            sorting.overrideSorting = true;
            sorting.sortingOrder = SortingOrder;
            var border = back.gameObject.AddComponent<Outline>();
            border.effectColor = BorderColor;
            border.effectDistance = new Vector2(1f, -1f);

            // Le script est sur un objet à part, toujours actif : la bulle, elle, s'éteint.
            var holder = new GameObject("HoverTipHolder", typeof(RectTransform)) { layer = canvas.gameObject.layer };
            holder.transform.SetParent(canvas, false);
            var bubble = holder.AddComponent<HoverTipBubble>();
            bubble.root = canvas;
            bubble.panel = back;
            bubble.label = RuntimeUi.CreateText("Text", back, font, 17, FontStyle.Normal, TextAnchor.UpperLeft, Padding, -Padding);
            bubble.label.lineSpacing = 1.05f;
            back.gameObject.SetActive(false);
            return bubble;
        }

        private void Update()
        {
            if (owner == null || !owner.isActiveAndEnabled)
            {
                if (IsShown)
                {
                    Hide();
                }
                return;
            }
            if (Time.unscaledTime < showTime || (IsShown && Time.unscaledTime < nextRefresh))
            {
                return;
            }
            Show();
        }

        /// <summary>Écrit le texte du moment, à la bonne taille, au-dessus de l'élément (ou dessous s'il n'y a pas la place).</summary>
        internal void Show()
        {
            nextRefresh = Time.unscaledTime + RefreshDelay;
            string text = owner.Text;
            if (text.Length == 0)
            {
                panel.gameObject.SetActive(false);
                return;
            }
            if (!IsShown || label.text != text)
            {
                panel.gameObject.SetActive(true);
                panel.SetAsLastSibling();
                label.text = text;
                float width = Mathf.Ceil(Mathf.Min(label.preferredWidth, MaxTextWidth));
                panel.sizeDelta = new Vector2(width, 0f) + Padding * 2f;
                panel.sizeDelta = new Vector2(width, Mathf.Ceil(label.preferredHeight)) + Padding * 2f;
            }
            panel.localPosition = Place(GetBounds((RectTransform)owner.transform), panel.sizeDelta, root.rect, owner.IsBeside);
        }

        private Rect GetBounds(RectTransform target)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector2 min = root.InverseTransformPoint(corners[0]), max = root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        }

        /// <summary>
        /// Milieu de la bulle : centrée au-dessus de l'élément (dessous si elle sortirait en haut), ou à sa droite. Toujours entière à l'écran.
        /// </summary>
        internal static Vector2 Place(Rect target, Vector2 size, Rect screen, bool beside = false)
        {
            Vector2 half = size * 0.5f, center = target.center;
            if (beside)
            {
                center.x = target.xMax + Gap + half.x;
            }
            else
            {
                float above = target.yMax + Gap + half.y;
                center.y = above + half.y <= screen.yMax - Gap ? above : target.yMin - Gap - half.y;
            }
            Vector2 margin = half + new Vector2(Gap, Gap);
            return Vector2.Max(screen.min + margin, Vector2.Min(screen.max - margin, center));
        }

        private void Hide()
        {
            if (IsShown)
            {
                hiddenTime = Time.unscaledTime;
                panel.gameObject.SetActive(false);
            }
            owner = null;
        }
    }
}
