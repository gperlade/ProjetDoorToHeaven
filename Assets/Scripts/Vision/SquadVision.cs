using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Vision
{
    /// <summary>
    /// Brouillard de guerre (GameDesign, section « Brouillard de guerre »), placé sur "Squad" :
    /// un garde est montré si au moins un soldat le voit (vision partagée par l'escouade, 20 cases, ligne de vue).
    /// Pour tirer, le tireur doit toujours voir sa cible lui-même (TargetingController).
    /// Recalcul seulement quand la vue peut changer : un personnage atteint une case ou s'arrête, un personnage
    /// est éliminé, un rocher est détruit ; jamais à chaque image.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SquadVision : MonoBehaviour
    {
        private const string LogPrefix = "[SquadVision] ";

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Calques qui arrêtent la vue : sol (relief) et obstacles, comme pour le tir.")]
        [SerializeField] private LayerMask sightBlockingLayers;
        [Tooltip("Distance de vue des soldats, en cases.")]
        [SerializeField, Min(1f)] private float visionRangeInCells = VisionRules.DefaultVisionRangeInCells;
        [Tooltip("Gestionnaire des tours (pendant le déploiement, aucun garde n'est révélé). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private readonly List<Unit> soldiers = new List<Unit>();
        private readonly List<UnitVisibility> enemies = new List<UnitVisibility>();
        private readonly List<UnitMovement> movements = new List<UnitMovement>();
        private readonly List<Unit> allUnits = new List<Unit>();
        private readonly List<GridPosition> soldierCells = new List<GridPosition>();
        private FieldDevices devices;
        private bool initialized;
        private bool[] seenCells = new bool[0];
        private bool[] seenScratch = new bool[0];

        /// <summary>Prévient que la liste des gardes vus a changé.</summary>
        public event Action VisionChanged;

        /// <summary>Prévient que les cases vues par l'escouade ont changé (sol assombri, silhouettes).</summary>
        public event Action SeenCellsChanged;

        /// <summary>Tous les ennemis de la mission, vus ou non (UnitVisibility.IsVisible), et ceux des renforts.</summary>
        public IReadOnlyList<UnitVisibility> Enemies => enemies;

        /// <summary>Grille de la scène (null si absente).</summary>
        public TacticalGrid Grid => gridManager != null ? gridManager.Grid : null;

        /// <summary>Vrai si au moins un soldat voit cette case (un personnage qui s'y tiendrait serait montré).</summary>
        public bool IsCellSeen(GridPosition cell)
        {
            TacticalGrid grid = Grid;
            if (grid == null || !grid.IsInside(cell))
            {
                return false;
            }
            int index = VisionRules.GetCellIndex(grid, cell);
            return index < seenCells.Length && seenCells[index];
        }

        /// <summary>Étape 89 : vrai si un soldat est assez près de cette case pour deviner un personnage camouflé (UnitCloak.RevealRadius),
        /// ou si une balise de détection l'éclaire (étape 90).</summary>
        public bool IsCloakPierced(GridPosition cell)
        {
            TacticalGrid grid = Grid;
            return grid != null && (FieldDevices.IsScanned(cell) || VisionRules.IsCellSeenByAny(grid, soldierCells, cell, UnitCloak.RevealRadius, sightBlockingLayers));
        }

        /// <summary>Distance de vue de l'escouade, en cases (réduite la nuit, étape 40c).</summary>
        public float VisionRangeInCells => visionRangeInCells * visionFactor;

        /// <summary>Multiplicateur de la distance de vue : 1, ou 0,7 la nuit (étape 40c).</summary>
        public float VisionFactor => visionFactor;

        private float visionFactor = 1f;

        /// <summary>
        /// Multiplie la distance de vue réglée (étape 40c : 0,7 la nuit, 20 cases → 14). Réglé par la carte au lancement de la mission,
        /// avant le premier calcul de ce que voit l'escouade.
        /// </summary>
        public void SetVisionFactor(float factor)
        {
            visionFactor = Mathf.Clamp(factor, 0.1f, 1f);
            ShareSightRange();
            if (gridManager != null && gridManager.Grid != null && isActiveAndEnabled)
            {
                Refresh();
            }
        }

        /// <summary>Donne sa distance de vue à chaque soldat : la nuit, ses tirs ne vont pas plus loin que sa vue (étape 40c).</summary>
        private void ShareSightRange()
        {
            for (int i = 0; i < soldiers.Count; i++)
            {
                if (soldiers[i] != null && soldiers[i].TryGetComponent(out Combatant combatant))
                {
                    combatant.SetSightRange(VisionRangeInCells);
                }
            }
        }

        private bool IsDeploying => turnManager != null && turnManager.IsDeployment;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, LayerMask sightBlockers, float rangeInCells = VisionRules.DefaultVisionRangeInCells)
        {
            gridManager = grid;
            sightBlockingLayers = sightBlockers;
            visionRangeInCells = rangeInCells;
        }

        /// <summary>
        /// Montre un garde qui vient de se trahir (tir, grenade) même si aucun soldat ne le voit.
        /// Il redevient caché au prochain recalcul où personne ne le voit.
        /// </summary>
        public void Reveal(Unit enemy)
        {
            if (enemy != null && enemy.TryGetComponent(out UnitVisibility visibility) && !visibility.IsVisible)
            {
                visibility.SetVisible(true);
                Debug.Log(LogPrefix + $"{enemy.DisplayName} se trahit et apparaît.", enemy);
                VisionChanged?.Invoke();
            }
        }

        /// <summary>Recalcule tout de suite ce que voit l'escouade (cases vues et gardes montrés).</summary>
        public void Refresh()
        {
            Refresh(true);
        }

        /// <summary>
        /// recomputeCells : faux quand seul un garde a bougé (les cases vues ne dépendent que des soldats et du terrain) ;
        /// il suffit alors de relire la case de chaque garde.
        /// </summary>
        private void Refresh(bool recomputeCells)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null || (turnManager != null && turnManager.IsRestoring))
            {
                return; // étape 55 : pendant une reprise, la vue est calculée une seule fois, quand tout est en place
            }

            soldierCells.Clear();
            for (int i = 0; i < soldiers.Count; i++)
            {
                if (TargetFinder.IsInPlay(soldiers[i]))
                {
                    soldierCells.Add(VisionRules.GetVisionCell(grid, soldiers[i]));
                }
            }

            int cellCount = grid.CellIndexCount;
            if (seenCells.Length != cellCount)
            {
                seenCells = new bool[cellCount];
                seenScratch = new bool[cellCount];
                recomputeCells = true;
            }
            if (recomputeCells && VisionRules.ComputeSeenCells(grid, soldierCells, VisionRangeInCells, sightBlockingLayers, seenCells, seenScratch,
                devices != null ? devices.Devices : null))
            {
                SeenCellsChanged?.Invoke();
            }

            bool changed = false;
            for (int i = 0; i < enemies.Count; i++)
            {
                UnitVisibility visibility = enemies[i];
                if (visibility == null)
                {
                    continue;
                }
                Unit enemy = visibility.Unit;
                if (!TargetFinder.IsInPlay(enemy))
                {
                    continue; // éliminé : il garde son état (sa chute reste visible s'il était vu)
                }
                // Même règle que pour une case : ligne de vue, 20 cases. Pendant le déploiement, aucun garde n'est révélé.
                GridPosition enemyCell = VisionRules.GetVisionCell(grid, enemy);
                bool seen = !IsDeploying && IsCellSeen(enemyCell) && (!UnitCloak.IsCloaked(enemy) || IsCloakPierced(enemyCell));
                if (seen != visibility.IsVisible)
                {
                    visibility.SetVisible(seen);
                    changed = true;
                }
            }

            if (changed)
            {
                VisionChanged?.Invoke();
            }
        }

        private void Awake()
        {
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
        }

        private void Start()
        {
            allUnits.AddRange(FindObjectsByType<Unit>());
            for (int i = 0; i < allUnits.Count; i++)
            {
                Unit unit = allUnits[i];
                if (unit.Team == UnitTeam.Enemy)
                {
                    if (!unit.TryGetComponent(out UnitVisibility visibility))
                    {
                        visibility = unit.gameObject.AddComponent<UnitVisibility>(); // garde sans composant : ajouté ici
                    }
                    enemies.Add(visibility);
                    if (unit.TryGetComponent(out UnitCloak cloak))
                    {
                        cloak.Changed += OnCloakChanged; // étape 89
                    }
                }
                else
                {
                    soldiers.Add(unit);
                }

                unit.Eliminated += OnUnitEliminated;
                unit.Evacuated += OnUnitEliminated;
                unit.CaptivityChanged += OnUnitEliminated; // prisonnier libéré : il voit, lui aussi
                unit.DownedChanged += OnUnitEliminated;    // soldat à terre : il ne voit plus rien ; relevé, il voit à nouveau
                if (unit.TryGetComponent(out UnitMovement movement))
                {
                    movements.Add(movement);
                    movement.CellReached += OnCellReached;
                    movement.MovementFinished += OnMovementFinished;
                }
            }
            ShareSightRange();
            devices = FieldDevices.Active; // étape 90 : une balise qui s'allume ou s'éteint change la vue
            if (devices != null)
            {
                devices.Deployed += OnDeviceChanged;
                devices.Ended += OnDeviceChanged;
            }
        }

        private void OnEnable()
        {
            if (gridManager != null)
            {
                gridManager.CellChanged += OnGridCellChanged;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (gridManager != null)
            {
                gridManager.CellChanged -= OnGridCellChanged;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        private void OnDestroy()
        {
            if (devices != null)
            {
                devices.Deployed -= OnDeviceChanged;
                devices.Ended -= OnDeviceChanged;
            }
            for (int i = 0; i < allUnits.Count; i++)
            {
                if (allUnits[i] != null)
                {
                    allUnits[i].Eliminated -= OnUnitEliminated;
                    allUnits[i].Evacuated -= OnUnitEliminated;
                    allUnits[i].CaptivityChanged -= OnUnitEliminated;
                    allUnits[i].DownedChanged -= OnUnitEliminated;
                    if (allUnits[i].TryGetComponent(out UnitCloak cloak))
                    {
                        cloak.Changed -= OnCloakChanged;
                    }
                }
            }
            for (int i = 0; i < movements.Count; i++)
            {
                if (movements[i] != null)
                {
                    movements[i].CellReached -= OnCellReached;
                    movements[i].MovementFinished -= OnMovementFinished;
                }
            }
        }

        // Premier calcul après les Start : les personnages sont alors placés sur la grille (6a : gardes cachés au départ).
        private void LateUpdate()
        {
            if (!initialized)
            {
                initialized = true;
                Refresh();
                VisionChanged?.Invoke(); // toujours après le premier calcul : les gardes vus dès le départ sont connus
            }
        }

        private void OnCellReached(UnitMovement movement, GridPosition cell)
        {
            Refresh(IsSoldier(movement));
        }

        private void OnMovementFinished(UnitMovement movement)
        {
            Refresh(IsSoldier(movement));
        }

        private static bool IsSoldier(Component unitComponent)
        {
            return unitComponent != null && unitComponent.TryGetComponent(out Unit unit) && unit.Team != UnitTeam.Enemy;
        }

        private void OnUnitEliminated(Unit unit)
        {
            Refresh(unit != null && unit.Team != UnitTeam.Enemy);
        }

        private void OnDeviceChanged(FieldDevice device)
        {
            if (device.Kind == FieldDeviceKind.Scanner)
            {
                Refresh();
            }
        }

        private void OnCloakChanged(UnitCloak cloak)
        {
            Refresh(false);
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (initialized)
            {
                Refresh(false); // fin du déploiement : les gardes déjà en vue apparaissent
            }
        }

        private void OnGridCellChanged(GridPosition cell)
        {
            Refresh(); // rocher détruit : la vue a pu se dégager
        }
    }
}
