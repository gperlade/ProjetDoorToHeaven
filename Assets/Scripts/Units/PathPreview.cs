using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Aperçu du trajet au survol d'une case accessible : une ligne du soldat jusqu'à la case,
    /// et un repère sur la case visée. Rien n'est affiché si la case n'est pas accessible.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PathPreview : MonoBehaviour
    {
        [Tooltip("Contrôleur de déplacement à écouter. Si vide, celui de la scène est recherché.")]
        [SerializeField] private UnitMoveController moveController;
        [Tooltip("Ligne du trajet.")]
        [SerializeField] private LineRenderer line;
        [Tooltip("Repère posé sur la case visée.")]
        [SerializeField] private Transform destinationMarker;
        [Tooltip("Hauteur de la ligne au-dessus des cases.")]
        [SerializeField, Min(0f)] private float lineHeight = 0.12f;
        [Tooltip("Hauteur du repère au-dessus de la case visée.")]
        [SerializeField, Min(0f)] private float markerHeight = 0.06f;

        private Vector3[] points = new Vector3[16];

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitMoveController controller, LineRenderer pathLine, Transform marker)
        {
            moveController = controller;
            line = pathLine;
            destinationMarker = marker;
        }

        private void Awake()
        {
            if (moveController == null)
            {
                moveController = FindAnyObjectByType<UnitMoveController>();
            }
            Hide();
        }

        private void OnEnable()
        {
            if (moveController != null)
            {
                moveController.PreviewChanged += Refresh;
            }
        }

        private void OnDisable()
        {
            if (moveController != null)
            {
                moveController.PreviewChanged -= Refresh;
            }
        }

        private void Refresh()
        {
            IReadOnlyList<GridPosition> path = moveController.PreviewPath;
            TacticalGrid grid = moveController.Grid;
            if (path.Count < 2 || grid == null)
            {
                Hide();
                return;
            }

            // Le tableau ne grandit que si un trajet plus long que les précédents apparaît.
            if (points.Length < path.Count)
            {
                points = new Vector3[Mathf.NextPowerOfTwo(path.Count)];
            }

            for (int i = 0; i < path.Count; i++)
            {
                points[i] = grid.GridToWorld(path[i]) + Vector3.up * lineHeight;
            }

            if (line != null)
            {
                line.positionCount = path.Count;
                line.SetPositions(points);
                line.enabled = true;
            }

            if (destinationMarker != null)
            {
                destinationMarker.position = grid.GridToWorld(path[path.Count - 1]) + Vector3.up * markerHeight;
                destinationMarker.gameObject.SetActive(true);
            }
        }

        private void Hide()
        {
            if (line != null)
            {
                line.enabled = false;
            }
            if (destinationMarker != null)
            {
                destinationMarker.gameObject.SetActive(false);
            }
        }
    }
}
