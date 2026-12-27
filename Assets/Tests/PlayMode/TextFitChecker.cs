using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Cherche les textes affichés qui sortent de leur fenêtre, passent sous un bouton ou sont coupés (étape 158).
    /// Les mesures sont en unités de l'interface (1920 × 1080).
    /// </summary>
    internal static class TextFitChecker
    {
        /// <summary>Débordement toléré : les lettres dépassent toujours un peu, et sur un petit écran la mesure est à un pixel près.</summary>
        private const float Tolerance = 3f;
        private const float PixelTolerance = 1.8f;
        private const float OverlapTolerance = 6f;
        private static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>Un défaut par ligne, ajouté à result.</summary>
        public static void Collect(string where, List<string> result)
        {
            Button[] buttons = Object.FindObjectsByType<Button>();
            ButtonOverlapChecker.Collect(where, buttons, result); // étape 174
            foreach (Text text in Object.FindObjectsByType<Text>())
            {
                // Six caractères visibles au moins : un symbole seul (croix, flèche) remplit volontiers son bouton.
                if (!text.isActiveAndEnabled || text.canvas == null || string.IsNullOrWhiteSpace(text.text) || text.color.a < 0.05f
                    || text.cachedTextGenerator.vertexCount < 24)
                {
                    continue;
                }
                string defect = FindDefect(text, buttons);
                if (defect != null)
                {
                    string sample = text.text.Replace("\n", " / ");
                    result.Add($"{where} : {text.name} {defect} : « {(sample.Length > 160 ? sample.Substring(0, 160) + "…" : sample)} »");
                }
            }
        }

        private static string FindDefect(Text text, Button[] buttons)
        {
            Transform root = text.canvas.rootCanvas.transform;
            Rect drawn = GetDrawnRect(text, root);
            RectTransform frame = FindFrame(text, out bool isMasked);
            if (frame != null)
            {
                Rect box = GetRect(root, frame);
                float over = Mathf.Max(box.xMin - drawn.xMin, drawn.xMax - box.xMax, box.yMin - drawn.yMin, drawn.yMax - box.yMax);
                if (over > Mathf.Max(Tolerance, PixelTolerance / Mathf.Max(0.01f, root.lossyScale.x)))
                {
                    return $"sort de {frame.name} de {over:0}";
                }
            }
            if (frame != null && !isMasked)
            {
                foreach (Button button in buttons)
                {
                    if (!button.isActiveAndEnabled || text.transform.IsChildOf(button.transform) || button.transform.IsChildOf(text.transform)
                        || !button.transform.IsChildOf(frame) || button.transform == frame)
                    {
                        continue;
                    }
                    Rect box = GetVisibleRect(root, (RectTransform)button.transform);
                    float width = Mathf.Min(box.xMax, drawn.xMax) - Mathf.Max(box.xMin, drawn.xMin);
                    float height = Mathf.Min(box.yMax, drawn.yMax) - Mathf.Max(box.yMin, drawn.yMin);
                    if (width > OverlapTolerance && height > OverlapTolerance && !IsInFrontWindow(button.transform, text.transform))
                    {
                        return $"passe sous le bouton {button.name} ({width:0} × {height:0})";
                    }
                }
            }
            if (text.verticalOverflow == VerticalWrapMode.Truncate && !text.resizeTextForBestFit && text.preferredHeight > text.rectTransform.rect.height + 2f)
            {
                return $"est coupé : {text.preferredHeight:0} pour {text.rectTransform.rect.height:0}";
            }
            return null;
        }

        /// <summary>Le fond visible le plus proche ; une liste déroulante coupe elle-même ce qui dépasse.</summary>
        private static RectTransform FindFrame(Text text, out bool isMasked)
        {
            isMasked = false;
            for (Transform parent = text.transform.parent; parent != null; parent = parent.parent)
            {
                if (parent.GetComponent<RectMask2D>() != null || parent.GetComponent<Mask>() != null)
                {
                    isMasked = true;
                    return null;
                }
                var image = parent.GetComponent<Image>();
                if (image != null && image.enabled && image.color.a > 0.05f)
                {
                    return (RectTransform)parent;
                }
            }
            return null;
        }

        /// <summary>Place vraiment occupée par les lettres.</summary>
        private static Rect GetDrawnRect(Text text, Transform root)
        {
            float scale = text.pixelsPerUnit <= 0f ? 1f : 1f / text.pixelsPerUnit;
            var min = new Vector3(float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue);
            IList<UIVertex> vertices = text.cachedTextGenerator.verts;
            for (int i = 0; i < vertices.Count - 4; i++) // les quatre derniers points sont un caractère vide
            {
                Vector3 point = vertices[i].position * scale;
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            min.z = max.z = 0f;
            Vector3 low = root.InverseTransformPoint(text.transform.TransformPoint(min));
            Vector3 high = root.InverseTransformPoint(text.transform.TransformPoint(max));
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        private static Rect GetRect(Transform root, RectTransform rect)
        {
            rect.GetWorldCorners(Corners);
            Vector3 low = root.InverseTransformPoint(Corners[0]);
            Vector3 high = root.InverseTransformPoint(Corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        /// <summary>Vrai si le bouton est dans une fenêtre opaque ouverte par-dessus le texte : le texte est alors caché, pas gêné.</summary>
        private static bool IsInFrontWindow(Transform button, Transform text)
        {
            for (Transform parent = button.parent; parent != null && !text.IsChildOf(parent); parent = parent.parent)
            {
                var image = parent.GetComponent<Image>();
                if (image != null && image.enabled && image.color.a > 0.9f)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Partie d'un bouton qui n'est pas cachée par sa liste déroulante.</summary>
        internal static Rect GetVisibleRect(Transform root, RectTransform rect)
        {
            Rect visible = GetRect(root, rect);
            for (Transform parent = rect.parent; parent != null; parent = parent.parent)
            {
                if (parent.GetComponent<RectMask2D>() != null || parent.GetComponent<Mask>() != null)
                {
                    Rect mask = GetRect(root, (RectTransform)parent);
                    visible = Rect.MinMaxRect(Mathf.Max(visible.xMin, mask.xMin), Mathf.Max(visible.yMin, mask.yMin),
                        Mathf.Min(visible.xMax, mask.xMax), Mathf.Min(visible.yMax, mask.yMax));
                }
            }
            return visible;
        }
    }
}
