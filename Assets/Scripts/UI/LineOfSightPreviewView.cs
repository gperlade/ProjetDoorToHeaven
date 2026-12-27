using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Aperçu des lignes de vue (GameDesign, section « Prévisualisation des lignes de vue ») : pendant le survol
    /// d'une case de destination (tous les déplacements : normal, Assaut éclair, approche des Soins), un trait blanc
    /// relie cette case à chaque garde que le soldat pourrait viser depuis là (ligne de vue et portée de son arme).
    /// Les traits sont créés à la demande puis réutilisés ; le calcul n'est refait que si la case, le soldat ou le terrain change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LineOfSightPreviewView : MonoBehaviour
    {
        [Tooltip("Déplacements à suivre (aperçu du trajet). Si vide, celui de la scène est recherché.")]
        [SerializeField] private UnitMoveController moveController;
        [Tooltip("Sélection des soldats (arme du soldat sélectionné). Si vide, celle de la scène est recherchée.")]
        [SerializeField] private UnitSelectionController selection;
        [Tooltip("Modèle de trait (objet désactivé), copié pour chaque garde visible.")]
        [SerializeField] private LineRenderer lineTemplate;
        [Tooltip("Calques qui arrêtent la vue : sol (relief) et obstacles, comme pour le tir.")]
        [SerializeField] private LayerMask sightBlockingLayers;

        private readonly List<Unit> enemies = new List<Unit>();
        private readonly List<Unit> visibleEnemies = new List<Unit>();
        private readonly List<LineRenderer> lines = new List<LineRenderer>();
        private GridManager gridManager;
        private bool hasShownCell;
        private GridPosition shownCell;
        private Unit shownUnit;
        private bool dirty = true;

        /// <summary>Gardes reliés par un trait en ce moment (lecture seule).</summary>
        public IReadOnlyList<Unit> VisibleEnemies => visibleEnemies;

        /// <summary>Case d'où partent les traits, et soldat concerné (étape 133).</summary>
        public GridPosition ShownCell => shownCell;
        public Unit ShownUnit => shownUnit;
        /// <summary>Une case de destination est survolée.</summary>
        public bool HasShownCell => hasShownCell;
        /// <summary>Tous les ennemis de la mission, repérés ou non (étape 173) : à filtrer avant d'en montrer un.</summary>
        internal IReadOnlyList<Unit> Enemies => enemies;
        internal LayerMask SightBlockingLayers => sightBlockingLayers;

        /// <summary>Les traits viennent d'être recalculés.</summary>
        public event System.Action Changed;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitMoveController controller, UnitSelectionController unitSelection, LineRenderer template, LayerMask sightBlockers)
        {
            moveController = controller;
            selection = unitSelection;
            lineTemplate = template;
            sightBlockingLayers = sightBlockers;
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
            if (lineTemplate != null)
            {
                lineTemplate.gameObject.SetActive(false);
            }
            else
            {
                Debug.LogError("[LineOfSightPreviewView] Aucun modèle de trait : l'aperçu des lignes de vue est désactivé.", this);
                enabled = false;
            }
        }

        private void Start()
        {
            // Tous les personnages du camp ennemi présents dans la scène (les éliminés sont écartés au calcul).
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Enemy)
                {
                    enemies.Add(unit);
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
                gridManager.CellChanged += OnCellChanged; // rocher détruit : la vue a pu se dégager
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
            HideLines(0);
            visibleEnemies.Clear();
            hasShownCell = false; // plus rien n'est survolé : l'avertissement « à découvert » s'éteint aussi
            Changed?.Invoke();
        }

        private void MarkDirty()
        {
            dirty = true;
        }

        private void OnCellChanged(GridPosition cell)
        {
            dirty = true;
        }

        // Simple comparaison à chaque image : les rayons ne sont relancés que si la case ou le soldat change.
        private void LateUpdate()
        {
            Unit unit = selection != null ? selection.SelectedUnit : null;
            bool hasCell = TryGetDestination(out GridPosition cell);
            if (!dirty && hasCell == hasShownCell && unit == shownUnit && (!hasCell || cell == shownCell))
            {
                return;
            }

            dirty = false;
            hasShownCell = hasCell;
            shownCell = cell;
            shownUnit = unit;
            Refresh(unit, hasCell, cell);
            Changed?.Invoke();
        }

        /// <summary>Dernière case du trajet en aperçu (aucune si la souris n'est pas sur une case accessible).</summary>
        private bool TryGetDestination(out GridPosition cell)
        {
            cell = default;
            IReadOnlyList<GridPosition> path = moveController != null ? moveController.PreviewPath : null;
            if (path == null || path.Count == 0)
            {
                return false;
            }
            cell = path[path.Count - 1];
            return true;
        }

        private void Refresh(Unit unit, bool hasCell, GridPosition cell)
        {
            visibleEnemies.Clear();
            TacticalGrid grid = moveController != null ? moveController.Grid : null;
            if (!hasCell || grid == null || unit == null || !unit.TryGetComponent(out Combatant combatant) || combatant.Weapon == null)
            {
                HideLines(0);
                return;
            }

            TargetFinder.FindVisibleTargetsFrom(grid, cell, enemies, combatant.ShotRangeInCells, sightBlockingLayers, visibleEnemies);
            visibleEnemies.RemoveAll(IsHiddenFromPlayer); // brouillard de guerre : seulement les gardes déjà repérés

            // Des yeux du soldat (à la case d'arrivée) jusqu'au milieu du corps du garde, comme les rayons du tir.
            Vector3 eye = grid.GridToWorld(cell) + Vector3.up * LineOfSight.EyeHeight;
            for (int i = 0; i < visibleEnemies.Count; i++)
            {
                LineRenderer line = GetLine(i);
                line.SetPosition(0, eye);
                line.SetPosition(1, grid.GridToWorld(visibleEnemies[i].GridPosition) + Vector3.up * LineOfSight.TargetHeight);
                if (!line.gameObject.activeSelf)
                {
                    line.gameObject.SetActive(true);
                }
            }
            HideLines(visibleEnemies.Count);
        }

        private static bool IsHiddenFromPlayer(Unit unit)
        {
            return !UnitVisibility.IsVisibleToPlayer(unit);
        }

        private LineRenderer GetLine(int index)
        {
            while (lines.Count <= index)
            {
                LineRenderer copy = Instantiate(lineTemplate, transform);
                copy.name = "SightLine_" + (lines.Count + 1);
                copy.positionCount = 2;
                lines.Add(copy);
            }
            return lines[index];
        }

        /// <summary>Cache les traits à partir de firstHidden.</summary>
        private void HideLines(int firstHidden)
        {
            for (int i = firstHidden; i < lines.Count; i++)
            {
                if (lines[i].gameObject.activeSelf)
                {
                    lines[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
