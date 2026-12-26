using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Échelle (étape 40b) : relie la case au pied de l'échelle à la case du haut (un toit, en général).
    /// Le scan de la grille lit les deux bouts et ajoute le passage à la grille ; un déplacement qui l'emprunte
    /// monte le long du mur (UnitMovement). On peut aussi cliquer sur l'échelle elle-même (étape 77, TryPick).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GridLadder : MonoBehaviour
    {
        /// <summary>Distance entre la souris et l'échelle, en mètres, en dessous de laquelle on la vise.</summary>
        private const float PickRadius = 0.35f;

        // L'échelle dépasse un peu du toit, et la souris peut toucher le mur juste derrière elle.
        private const float HeightAboveTop = 0.7f;
        private const float DepthTolerance = 0.6f;

        private static readonly List<GridLadder> activeLadders = new List<GridLadder>();

        [Tooltip("Point au pied de l'échelle, au centre de la case du bas (position locale).")]
        [SerializeField] private Vector3 bottomPoint;
        [Tooltip("Point en haut de l'échelle, au centre de la case du haut (position locale).")]
        [SerializeField] private Vector3 topPoint = new Vector3(0f, 3f, 1f);

        /// <summary>Échelles présentes dans la scène.</summary>
        public static IReadOnlyList<GridLadder> ActiveLadders => activeLadders;

        /// <summary>Pied de l'échelle dans la scène.</summary>
        public Vector3 BottomPoint => transform.TransformPoint(bottomPoint);

        /// <summary>Haut de l'échelle dans la scène.</summary>
        public Vector3 TopPoint => transform.TransformPoint(topPoint);

        /// <summary>Réglage appliqué par le constructeur de cartes (positions dans la scène).</summary>
        public void Configure(Vector3 bottomWorld, Vector3 topWorld)
        {
            bottomPoint = transform.InverseTransformPoint(bottomWorld);
            topPoint = transform.InverseTransformPoint(topWorld);
        }

        /// <summary>
        /// Échelle sous la souris, si rien ne la cache : surfaceDistance est la distance du premier objet touché par le rayon.
        /// Les échelles n'ont pas de collider (elles ne doivent ni bloquer une case ni arrêter la vue) : le calcul est fait ici.
        /// </summary>
        public static bool TryPick(Ray ray, float surfaceDistance, out GridLadder ladder)
        {
            ladder = null;
            float nearest = surfaceDistance + DepthTolerance;
            for (int i = 0; i < activeLadders.Count; i++)
            {
                GridLadder candidate = activeLadders[i];
                Vector3 foot = candidate.transform.position;
                float length = candidate.TopPoint.y - candidate.BottomPoint.y + HeightAboveTop;
                float gap = DistanceToSegment(ray, foot, foot + candidate.transform.up * length, out float along);
                if (gap <= PickRadius && along > 0f && along < nearest)
                {
                    nearest = along;
                    ladder = candidate;
                }
            }
            return ladder != null;
        }

        /// <summary>Plus courte distance entre un rayon et un segment ; along : distance parcourue sur le rayon jusqu'à cet endroit.</summary>
        internal static float DistanceToSegment(Ray ray, Vector3 from, Vector3 to, out float along)
        {
            Vector3 segment = to - from;
            Vector3 offset = from - ray.origin;
            float a = Vector3.Dot(segment, segment);
            float b = Vector3.Dot(segment, ray.direction);
            float c = Vector3.Dot(segment, offset);
            float d = Vector3.Dot(ray.direction, offset);
            float denominator = a - b * b; // la direction du rayon est de longueur 1
            float t = denominator > 0.0001f ? Mathf.Clamp01((b * d - c) / denominator) : 0f;
            along = Mathf.Max(0f, Vector3.Dot(ray.direction, from + segment * t - ray.origin));
            return Vector3.Distance(ray.origin + ray.direction * along, from + segment * t);
        }

        private void OnEnable()
        {
            activeLadders.Add(this);
        }

        private void OnDisable()
        {
            activeLadders.Remove(this);
        }
    }
}
