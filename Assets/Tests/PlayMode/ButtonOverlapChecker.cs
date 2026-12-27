using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Cherche les boutons affichés l'un sur l'autre (étape 174) : celui du dessous ne peut plus être cliqué, comme ÉVEILLER sous RÉENTRAÎNER.
    /// Un bouton caché par une fenêtre ouverte par-dessus, ou par son voile sombre, n'est pas un défaut : les clics vont à la fenêtre de devant.
    /// </summary>
    internal static class ButtonOverlapChecker
    {
        /// <summary>Recouvrement toléré, en unités de l'interface : deux boutons voisins peuvent se toucher.</summary>
        private const float Tolerance = 6f;
        /// <summary>Opacité à partir de laquelle un fond qui arrête les clics est une fenêtre (voile du menu pause : 0,7).</summary>
        private const float WindowAlpha = 0.5f;

        /// <summary>Un défaut par ligne, ajouté à result.</summary>
        public static void Collect(string where, Button[] buttons, List<string> result)
        {
            var shown = new List<Button>();
            var rects = new List<Rect>();
            foreach (Button button in buttons)
            {
                Canvas canvas = button.isActiveAndEnabled ? button.GetComponentInParent<Canvas>() : null;
                if (canvas != null && button.targetGraphic != null && button.targetGraphic.isActiveAndEnabled)
                {
                    shown.Add(button);
                    rects.Add(TextFitChecker.GetVisibleRect(canvas.rootCanvas.transform, (RectTransform)button.transform));
                }
            }
            for (int i = 0; i < shown.Count; i++)
            {
                for (int j = i + 1; j < shown.Count; j++)
                {
                    float width = Mathf.Min(rects[i].xMax, rects[j].xMax) - Mathf.Max(rects[i].xMin, rects[j].xMin);
                    float height = Mathf.Min(rects[i].yMax, rects[j].yMax) - Mathf.Max(rects[i].yMin, rects[j].yMin);
                    if (width > Tolerance && height > Tolerance && IsHiding(shown[i].transform, shown[j].transform))
                    {
                        result.Add($"{where} : les boutons {shown[i].name} et {shown[j].name} se recouvrent ({width:0} × {height:0})");
                    }
                }
            }
        }

        /// <summary>Vrai si l'un est dessiné directement sur l'autre, sans fenêtre entre les deux.</summary>
        private static bool IsHiding(Transform first, Transform second)
        {
            if (first.IsChildOf(second) || second.IsChildOf(first))
            {
                return false; // un petit bouton posé exprès sur sa ligne
            }
            Transform common = first.parent;
            while (common != null && !second.IsChildOf(common))
            {
                common = common.parent;
            }
            if (common == null)
            {
                return false; // deux écrans séparés
            }
            // Le dernier enfant est dessiné par-dessus les autres.
            Transform front = GetBranch(first, common).GetSiblingIndex() > GetBranch(second, common).GetSiblingIndex() ? first : second;
            for (Transform parent = front.parent; parent != common; parent = parent.parent)
            {
                var image = parent.GetComponent<Image>();
                if (image != null && image.enabled && image.raycastTarget && image.color.a > WindowAlpha)
                {
                    return false;
                }
            }
            return true;
        }

        private static Transform GetBranch(Transform child, Transform ancestor)
        {
            while (child.parent != ancestor)
            {
                child = child.parent;
            }
            return child;
        }
    }
}
