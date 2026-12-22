using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Boucliers sur les côtés protégés de la case survolée pendant l'aperçu d'un déplacement
    /// (GameDesign, section « Couverture avancée », Aperçu tactique) :
    /// demi-bouclier = couverture partielle, bouclier plein = couverture totale.
    /// Les 4 boucliers sont créés une fois, puis seulement déplacés quand la case survolée change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoverPreviewView : MonoBehaviour
    {
        [Tooltip("Déplacements à suivre (aperçu du trajet). Si vide, celui de la scène est recherché.")]
        [SerializeField] private UnitMoveController moveController;
        [Tooltip("Modèle de bouclier (objet désactivé), copié pour chacun des 4 côtés.")]
        [SerializeField] private GameObject shieldTemplate;
        [Tooltip("Maillage du bouclier plein (couverture totale).")]
        [SerializeField] private Mesh fullShieldMesh;
        [Tooltip("Maillage du demi-bouclier (couverture partielle).")]
        [SerializeField] private Mesh halfShieldMesh;
        [Tooltip("Hauteur du centre du bouclier au-dessus du sol de la case, en mètres.")]
        [SerializeField, Min(0f)] private float shieldHeight = 0.8f;

        private readonly List<MeshFilter> shields = new List<MeshFilter>();

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitMoveController controller, GameObject template, Mesh fullShield, Mesh halfShield)
        {
            moveController = controller;
            shieldTemplate = template;
            fullShieldMesh = fullShield;
            halfShieldMesh = halfShield;
        }

        private void Awake()
        {
            if (moveController == null)
            {
                moveController = FindAnyObjectByType<UnitMoveController>();
            }
            if (shieldTemplate != null)
            {
                shieldTemplate.SetActive(false);
                for (int i = 0; i < GridPosition.CardinalDirections.Count; i++)
                {
                    GameObject copy = Instantiate(shieldTemplate, transform);
                    copy.name = "CoverShield_" + (i + 1);
                    shields.Add(copy.GetComponent<MeshFilter>());
                }
            }
        }

        private void OnEnable()
        {
            if (moveController != null)
            {
                moveController.PreviewChanged += Refresh;
            }
            Refresh();
        }

        private void OnDisable()
        {
            if (moveController != null)
            {
                moveController.PreviewChanged -= Refresh;
            }
        }

        /// <summary>Place un bouclier sur chaque côté protégé de la case de destination ; cache les autres.</summary>
        private void Refresh()
        {
            IReadOnlyList<GridPosition> path = moveController != null ? moveController.PreviewPath : null;
            TacticalGrid grid = moveController != null ? moveController.Grid : null;
            GridCell cell = null;
            bool hasCell = path != null && path.Count > 0 && grid != null && grid.TryGetCell(path[path.Count - 1], out cell);

            IReadOnlyList<GridPosition> directions = GridPosition.CardinalDirections;
            for (int i = 0; i < shields.Count; i++)
            {
                MeshFilter shield = shields[i];
                CoverLevel cover = hasCell ? CoverEvaluator.GetSideCover(grid, cell, cell.Position + directions[i]) : CoverLevel.None;
                if (cover == CoverLevel.None)
                {
                    shield.gameObject.SetActive(false);
                    continue;
                }

                // Au milieu du bord de la case, tourné vers l'extérieur (face au côté protégé).
                var outward = new Vector3(directions[i].X, 0f, directions[i].Z);
                Vector3 position = grid.GridToWorld(cell.Position) + outward * (grid.CellSize * 0.45f) + Vector3.up * shieldHeight;
                shield.transform.SetPositionAndRotation(position, Quaternion.LookRotation(outward));
                shield.sharedMesh = cover == CoverLevel.Full ? fullShieldMesh : halfShieldMesh;
                shield.gameObject.SetActive(true);
            }
        }
    }
}
