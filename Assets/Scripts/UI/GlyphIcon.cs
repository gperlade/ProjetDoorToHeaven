using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Icône d'un symbole de la porte (étape 32), dessinée par le code : les traits puis les étoiles (petits losanges)
    /// de GateGlyphShapes, dans le rectangle de l'élément. Couleur : celle du composant (Graphic.color).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GlyphIcon : MaskableGraphic
    {
        [SerializeField, Range(0, 39)] private int glyph;
        [Tooltip("Épaisseur des traits, en fraction de la taille de l'icône.")]
        [SerializeField, Range(0.005f, 0.1f)] private float lineWidth = 0.025f;
        [Tooltip("Taille des étoiles, en fraction de la taille de l'icône.")]
        [SerializeField, Range(0.01f, 0.2f)] private float starSize = 0.07f;
        [Tooltip("Marge autour du dessin, en fraction de la taille de l'icône.")]
        [SerializeField, Range(0f, 0.3f)] private float padding = 0.1f;

        public int Glyph => glyph;

        public void SetGlyph(int value)
        {
            if (glyph == value)
            {
                return;
            }
            glyph = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            GateGlyphShapes.Shape shape = GateGlyphShapes.Get(glyph);
            if (shape.Stars == null || shape.Stars.Length == 0)
            {
                return;
            }

            // Carré centré dans le rectangle, avec une marge.
            Rect rect = GetPixelAdjustedRect();
            float size = Mathf.Min(rect.width, rect.height);
            float inner = size * (1f - 2f * padding);
            Vector2 origin = rect.center - new Vector2(inner, inner) * 0.5f;
            float width = Mathf.Max(1f, size * lineWidth);
            float star = Mathf.Max(2f, size * starSize);

            for (int i = 0; i + 1 < shape.Lines.Length; i += 2)
            {
                int a = shape.Lines[i];
                int b = shape.Lines[i + 1];
                if (a < 0 || b < 0 || a >= shape.Stars.Length || b >= shape.Stars.Length)
                {
                    continue;
                }
                AddLine(vh, origin + shape.Stars[a] * inner, origin + shape.Stars[b] * inner, width);
            }
            foreach (Vector2 point in shape.Stars)
            {
                AddDiamond(vh, origin + point * inner, star * 0.5f);
            }
        }

        private void AddLine(VertexHelper vh, Vector2 from, Vector2 to, float width)
        {
            Vector2 direction = to - from;
            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }
            Vector2 normal = new Vector2(-direction.y, direction.x).normalized * (width * 0.5f);
            AddQuad(vh, from - normal, from + normal, to + normal, to - normal);
        }

        private void AddDiamond(VertexHelper vh, Vector2 center, float radius)
        {
            AddQuad(vh, center + new Vector2(0f, radius), center + new Vector2(radius, 0f),
                center + new Vector2(0f, -radius), center + new Vector2(-radius, 0f));
        }

        private void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            int start = vh.currentVertCount;
            UIVertex vertex = UIVertex.simpleVert;
            vertex.color = color;
            vertex.position = a;
            vh.AddVert(vertex);
            vertex.position = b;
            vh.AddVert(vertex);
            vertex.position = c;
            vh.AddVert(vertex);
            vertex.position = d;
            vh.AddVert(vertex);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start + 2, start + 3, start);
        }
    }
}
