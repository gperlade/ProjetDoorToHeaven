using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Boucliers sur les côtés protégés d'une case (GameDesign, section « Couverture avancée », Aperçu tactique) :
    /// demi-bouclier = couverture partielle, bouclier plein = couverture totale.
    /// Case montrée : la destination survolée pendant l'aperçu d'un déplacement ; sinon, la case du soldat
    /// sélectionné (le joueur vérifie qu'il est bien à couvert), sauf pendant qu'il se déplace.
    /// Les 4 boucliers sont créés une fois, puis seulement déplacés quand la case montrée change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoverPreviewView : MonoBehaviour
    {
        [Tooltip("Déplacements à suivre (aperçu du trajet). Si vide, celui de la scène est recherché.")]
        [SerializeField] private UnitMoveController moveController;
        [Tooltip("Sélection des soldats (case du soldat sélectionné). Si vide, celle de la scène est recherchée.")]
        [SerializeField] private UnitSelectionController selection;
        [Tooltip("Modèle de bouclier (objet désactivé), copié pour chacun des 4 côtés.")]
        [SerializeField] private GameObject shieldTemplate;
        [Tooltip("Maillage du bouclier plein (couverture totale).")]
        [SerializeField] private Mesh fullShieldMesh;
        [Tooltip("Maillage du demi-bouclier (couverture partielle).")]
        [SerializeField] private Mesh halfShieldMesh;
        [Tooltip("Hauteur du centre du bouclier au-dessus du sol de la case, en mètres.")]
        [SerializeField, Min(0f)] private float shieldHeight = 0.8f;

        [Tooltip("Couleur du bouclier quand la couverture peut exploser (étape 69).")]
        [SerializeField] private Color explosiveColor = new Color(2.6f, 0.42f, 0.05f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock explosiveProperties;
        private readonly List<MeshFilter> shields = new List<MeshFilter>();
        private GridManager gridManager;
        private bool hasShownCell;
        private GridPosition shownCell;
        private bool dirty = true;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitMoveController controller, GameObject template, Mesh fullShield, Mesh halfShield,
            UnitSelectionController unitSelection = null)
        {
            moveController = controller;
            selection = unitSelection;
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
            if (selection == null)
            {
                selection = FindAnyObjectByType<UnitSelectionController>();
            }
            gridManager = FindAnyObjectByType<GridManager>();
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
                moveController.PreviewChanged += MarkDirty;
            }
            if (gridManager != null)
            {
                gridManager.CellChanged += OnCellChanged; // rocher détruit : la couverture a pu changer
            }
            dirty = true;
        }

        private void OnDisable()
        {
            if (moveController != null)
            {
                moveController.PreviewChanged -= MarkDirty;
            }
            if (gridManager != null)
            {
                gridManager.CellChanged -= OnCellChanged;
            }
        }

        private void MarkDirty()
        {
            dirty = true;
        }

        private void OnCellChanged(GridPosition cell)
        {
            dirty = true;
        }

        // Simple comparaison de cases à chaque image : les boucliers ne sont replacés que si la case montrée change.
        private void LateUpdate()
        {
            bool hasCell = TryGetCellToShow(out GridPosition cell);
            if (!dirty && hasCell == hasShownCell && (!hasCell || cell == shownCell))
            {
                return;
            }

            dirty = false;
            hasShownCell = hasCell;
            shownCell = cell;
            Refresh(hasCell, cell);
        }

        /// <summary>Destination de l'aperçu de déplacement, sinon case du soldat sélectionné (s'il est en jeu et immobile).</summary>
        private bool TryGetCellToShow(out GridPosition cell)
        {
            cell = default;
            IReadOnlyList<GridPosition> path = moveController != null ? moveController.PreviewPath : null;
            if (path != null && path.Count > 0)
            {
                cell = path[path.Count - 1];
                return true;
            }

            Unit unit = selection != null ? selection.SelectedUnit : null;
            if (unit == null || !TargetFinder.IsInPlay(unit) || (unit.TryGetComponent(out UnitMovement movement) && movement.IsMoving))
            {
                return false;
            }
            cell = unit.GridPosition;
            return true;
        }

        /// <summary>Place un bouclier sur chaque côté protégé de la case ; cache les autres.</summary>
        private void Refresh(bool hasPosition, GridPosition cellPosition)
        {
            TacticalGrid grid = moveController != null ? moveController.Grid : null;
            GridCell cell = null;
            bool isVehicle = selection != null && selection.SelectedUnit != null && selection.SelectedUnit.IsVehicle; // étape 106 : rien ne le protège
            bool hasCell = hasPosition && !isVehicle && grid != null && grid.TryGetCell(cellPosition, out cell);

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
                if (shield.TryGetComponent(out Renderer shieldRenderer))
                {
                    if (explosiveProperties == null)
                    {
                        explosiveProperties = new MaterialPropertyBlock();
                        explosiveProperties.SetColor(BaseColorId, explosiveColor);
                    }
                    bool isExplosive = ExplosiveCover.FindAt(grid, cell.Position + directions[i]) != null;
                    shieldRenderer.SetPropertyBlock(isExplosive ? explosiveProperties : null);
                }
                shield.gameObject.SetActive(true);
            }
        }
    }
}
