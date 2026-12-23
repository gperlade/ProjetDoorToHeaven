using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Insigne de grade (étape 34), dessiné par le jeu sans image : de 1 à 4 chevrons pour les grades 2 à 5,
    /// une étoile pour le dernier grade (Capitaine, Prima) ; rien pour le premier grade.
    /// Argenté pour les soldats de la Terre, doré pour les Jaffa.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RankInsignia : MaskableGraphic
    {
        /// <summary>Grade le plus haut : l'étoile.</summary>
        public const int StarRank = 5;

        private static readonly Color EarthColor = new Color(0.86f, 0.89f, 0.93f, 1f);
        private static readonly Color JaffaColor = new Color(1f, 0.78f, 0.25f, 1f);

        [SerializeField, Range(0, StarRank)] private int rank;

        public int Rank => rank;

        /// <summary>Change le grade affiché (0 : insigne caché) et la couleur (argent ou or).</summary>
        public void SetRank(int newRank, bool jaffa)
        {
            rank = Mathf.Clamp(newRank, 0, StarRank);
            color = jaffa ? JaffaColor : EarthColor;
            enabled = rank > 0;
            SetVerticesDirty();
        }

        /// <summary>Nombre de chevrons d'un grade (0 pour le premier grade et pour l'étoile).</summary>
        public static int GetChevronCount(int rank)
        {
            return rank > 0 && rank < StarRank ? rank : 0;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rank <= 0)
            {
                return;
            }
            if (rank >= StarRank)
            {
                AddStar(vh, rect.center, Mathf.Min(rect.width, rect.height) * 0.48f);
                return;
            }

            int count = GetChevronCount(rank);
            float thickness = rect.height * 0.11f;
            float chevronHeight = rect.height * 0.26f;
            float spacing = rect.height * 0.2f;
            float totalHeight = chevronHeight + (count - 1) * spacing;
            float bottom = rect.center.y - totalHeight / 2f;
            for (int i = 0; i < count; i++)
            {
                float y = bottom + i * spacing;
                var left = new Vector2(rect.xMin + rect.width * 0.1f, y);
                var top = new Vector2(rect.center.x, y + chevronHeight);
                var right = new Vector2(rect.xMax - rect.width * 0.1f, y);
                AddSegment(vh, left, top, thickness);
                AddSegment(vh, top, right, thickness);
            }
        }

        /// <summary>Trait épais entre deux points (un quadrilatère).</summary>
        private void AddSegment(VertexHelper vh, Vector2 from, Vector2 to, float thickness)
        {
            Vector2 direction = (to - from).normalized;
            Vector2 normal = new Vector2(-direction.y, direction.x) * (thickness / 2f);
            // Prolongé d'une demi-épaisseur pour que les deux traits d'un chevron se rejoignent sans trou.
            Vector2 extension = direction * (thickness / 2f);
            int start = vh.currentVertCount;
            vh.AddVert(from - extension - normal, color, Vector2.zero);
            vh.AddVert(from - extension + normal, color, Vector2.zero);
            vh.AddVert(to + extension + normal, color, Vector2.zero);
            vh.AddVert(to + extension - normal, color, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        /// <summary>Étoile à 5 branches (éventail de triangles autour du centre).</summary>
        private void AddStar(VertexHelper vh, Vector2 center, float outerRadius)
        {
            float innerRadius = outerRadius * 0.45f;
            int start = vh.currentVertCount;
            vh.AddVert(center, color, Vector2.zero);
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI / 2f + i * Mathf.PI / 5f; // pointe vers le haut
                float radius = i % 2 == 0 ? outerRadius : innerRadius;
                vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
            }
            for (int i = 0; i < 10; i++)
            {
                vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 10);
            }
        }
    }
}
