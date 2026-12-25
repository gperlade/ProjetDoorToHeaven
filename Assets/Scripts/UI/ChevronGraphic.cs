using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Chevron de la porte (étape 53), dessiné par le code : une pointe tournée vers le bas du rectangle (le centre de la porte),
    /// avec un contour sombre et un cœur de la couleur du composant (gris éteint, orange verrouillé).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ChevronGraphic : MaskableGraphic
    {
        [SerializeField] private Color frameColor = new Color(0.10f, 0.11f, 0.13f, 1f);
        [Tooltip("Épaisseur du contour, en fraction de la largeur.")]
        [SerializeField, Range(0.02f, 0.3f)] private float frameWidth = 0.14f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            AddTrapezoid(vh, rect, 0.22f, frameColor);
            float border = rect.width * frameWidth;
            var core = new Rect(rect.x + border, rect.y + border, rect.width - 2f * border, rect.height - 2f * border);
            AddTrapezoid(vh, core, 0.16f, color);
        }

        /// <summary>Large en haut, étroit en bas (bottom : largeur du bas, en fraction de celle du haut).</summary>
        private static void AddTrapezoid(VertexHelper vh, Rect rect, float bottom, Color tint)
        {
            float inset = rect.width * (1f - bottom) * 0.5f;
            int start = vh.currentVertCount;
            UIVertex vertex = UIVertex.simpleVert;
            vertex.color = tint;
            vertex.position = new Vector2(rect.xMin, rect.yMax);
            vh.AddVert(vertex);
            vertex.position = new Vector2(rect.xMax, rect.yMax);
            vh.AddVert(vertex);
            vertex.position = new Vector2(rect.xMax - inset, rect.yMin);
            vh.AddVert(vertex);
            vertex.position = new Vector2(rect.xMin + inset, rect.yMin);
            vh.AddVert(vertex);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start + 2, start + 3, start);
        }
    }
}
