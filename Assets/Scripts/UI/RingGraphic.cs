using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Anneau ou disque dessiné par le code (étape 53), sans image : deux rayons en fraction du rectangle, une couleur au bord
    /// intérieur et une au bord extérieur (dégradé), et un bord extérieur irrégulier si on le demande (vortex).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RingGraphic : MaskableGraphic
    {
        [Tooltip("Rayon intérieur, en fraction du demi-côté du rectangle (0 : disque plein).")]
        [SerializeField, Range(0f, 1f)] private float innerRadius = 0.8f;
        [SerializeField, Range(0f, 1f)] private float outerRadius = 1f;
        [SerializeField] private Color innerColor = Color.white;
        [SerializeField] private Color outerColor = Color.white;
        [Tooltip("Irrégularité du bord extérieur, en fraction du rayon (0 : cercle parfait).")]
        [SerializeField, Range(0f, 0.5f)] private float roughness;
        [SerializeField, Range(12, 180)] private int segments = 96;

        public void Configure(float inner, float outer, Color inside, Color outside, float edgeRoughness = 0f)
        {
            innerRadius = Mathf.Clamp01(inner);
            outerRadius = Mathf.Clamp01(outer);
            innerColor = inside;
            outerColor = outside;
            roughness = Mathf.Clamp(edgeRoughness, 0f, 0.5f);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float half = Mathf.Min(rect.width, rect.height) * 0.5f;
            Vector2 center = rect.center;
            UIVertex vertex = UIVertex.simpleVert;
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                // Somme de deux ondes entières : le bord se referme sans cassure.
                float edge = 1f - roughness * (0.5f + 0.3f * Mathf.Sin(angle * 7f) + 0.2f * Mathf.Sin(angle * 17f + 1f));
                vertex.color = color * innerColor;
                vertex.position = center + direction * (half * innerRadius);
                vh.AddVert(vertex);
                vertex.color = color * outerColor;
                vertex.position = center + direction * (half * outerRadius * edge);
                vh.AddVert(vertex);
                if (i > 0)
                {
                    int start = (i - 1) * 2;
                    vh.AddTriangle(start, start + 1, start + 3);
                    vh.AddTriangle(start + 3, start + 2, start);
                }
            }
        }
    }
}
