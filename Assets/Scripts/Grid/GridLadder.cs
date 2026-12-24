using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Échelle (étape 40b) : relie la case au pied de l'échelle à la case du haut (un toit, en général).
    /// Le scan de la grille lit les deux bouts et ajoute le passage à la grille ; un déplacement qui l'emprunte
    /// monte le long du mur (UnitMovement).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GridLadder : MonoBehaviour
    {
        [Tooltip("Point au pied de l'échelle, au centre de la case du bas (position locale).")]
        [SerializeField] private Vector3 bottomPoint;
        [Tooltip("Point en haut de l'échelle, au centre de la case du haut (position locale).")]
        [SerializeField] private Vector3 topPoint = new Vector3(0f, 3f, 1f);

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
    }
}
