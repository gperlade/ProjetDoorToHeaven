using System;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Déplacement d'un soldat : le fait glisser de case en case le long d'un chemin.
    /// Le soldat passe d'un centre de case au suivant en ligne droite ; comme le centre
    /// d'une rampe est à mi-hauteur, il monte et descend les rampes naturellement.
    /// Le déplacement peut être mis en pause à l'arrivée sur une case (tir de réaction),
    /// puis repris ou interrompu.
    /// Étape 40b : une porte fermée sur le passage s'ouvre quand le soldat s'y engage ; une échelle se monte
    /// (ou se descend) le long du mur, par deux points de passage qui ne sont pas des cases.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitMovement : MonoBehaviour
    {
        [Tooltip("Nombre de cases parcourues avec une action de déplacement.")]
        [SerializeField, Min(1)] private int movementRange = 7;
        [Tooltip("Vitesse de glissement, en mètres par seconde.")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 4f;
        [Tooltip("Vitesse sur une échelle, en mètres par seconde.")]
        [SerializeField, Min(0.1f)] private float climbSpeed = 2.5f;

        // Distance entre le mur et le soldat qui monte à l'échelle, en mètres.
        private const float LadderWallOffset = 0.35f;

        /// <summary>Un point du trajet : l'arrivée sur une case, ou un point de passage le long d'une échelle.</summary>
        private struct Waypoint
        {
            public Vector3 Position;
            /// <summary>Vrai pour l'arrivée sur une case (CellReached est prévenu) ; faux pour un point d'échelle.</summary>
            public bool IsCell;
            /// <summary>Premier point d'un pas : la porte entre From et Cell s'ouvre quand le soldat s'y engage.</summary>
            public bool StartsStep;
            public bool IsClimb;
            public GridPosition From;
            public GridPosition Cell;
        }

        private readonly List<Waypoint> waypoints = new List<Waypoint>();
        private int waypointIndex;
        private int startedStepIndex = -1;
        private GridPosition lastCell;

        /// <summary>Dernière case atteinte : pendant un déplacement, celle que le personnage vient de traverser.</summary>
        public GridPosition LastCell => lastCell;
        private Unit unit;

        /// <summary>Prévient qu'un déplacement commence.</summary>
        public event Action<UnitMovement> MovementStarted;

        /// <summary>Prévient que le soldat est arrivé à destination (ou que son déplacement a été interrompu).</summary>
        public event Action<UnitMovement> MovementFinished;

        /// <summary>
        /// Prévient que le soldat vient d'arriver sur une case de son chemin (destination comprise).
        /// Un abonné peut appeler Pause() à ce moment-là pour l'arrêter sur cette case.
        /// </summary>
        public event Action<UnitMovement, GridPosition> CellReached;

        /// <summary>Comme CellReached, pour tous les personnages à la fois (statistiques, étape 156).</summary>
        public static event Action<UnitMovement> AnyCellReached;

        public Unit Unit => unit;
        /// <summary>Cases parcourues avec une action : compétences de l'arbre comprises (étape 37), moins 2 s'il porte un blessé (étape 45).</summary>
        public int MovementRange => IsFixed ? 0 : Mathf.Max(1, movementRange + Skills.UnitPerks.Get(this, Skills.PerkType.Mobility)
            - (Unit != null && Unit.IsCarrying ? Unit.CarryMovementPenalty : 0)
            - UnitTrauma.GetMovePenalty(this) // étape 96
            + Combat.UnitSidearm.GetMovementModifier(this) // étape 132 : arme légère ou lourde
            + Maps.MissionConditionRules.GetMovementBonus(Maps.MissionConditions.Current)); // étape 93 : gravité, blizzard

        /// <summary>Fixé au sol (canon de défense, étape 94) : aucun déplacement.</summary>
        public bool IsFixed { get; set; }

        /// <summary>Cases par action de déplacement (type d'ennemi, étape 38 ; outils d'éditeur et tests).</summary>
        public void SetMovementRange(int cells)
        {
            movementRange = Mathf.Max(1, cells);
        }

        /// <summary>Multiplie la vitesse de glissement (déplacements ennemis hors de vue, étape 41). 1 : vitesse normale.</summary>
        public float SpeedFactor { get; set; } = 1f;

        /// <summary>Vrai du début à la fin du déplacement, pauses comprises.</summary>
        public bool IsMoving { get; private set; }

        /// <summary>Vrai si le déplacement est arrêté sur une case en attendant Resume() ou Interrupt().</summary>
        public bool IsPaused { get; private set; }

        /// <summary>Vrai pendant un déplacement en course (déplacement à 2 points d'action, Assaut éclair, alerte) : animation de course.</summary>
        public bool IsSprinting { get; private set; }

        private void Awake()
        {
            unit = GetComponent<Unit>();
        }

        /// <summary>
        /// Lance le déplacement le long d'un chemin (case de départ incluse en premier).
        /// La case d'arrivée est réservée tout de suite, la case de départ libérée.
        /// Retourne false si le déplacement est impossible (déjà en mouvement, chemin invalide, case prise).
        /// </summary>
        public bool StartMove(IReadOnlyList<GridPosition> path, bool sprint = false)
        {
            if (IsMoving || path == null || path.Count < 2 || unit.Grid == null || path[0] != unit.GridPosition)
            {
                return false;
            }

            TacticalGrid grid = unit.Grid;
            if (!unit.MoveOccupancyTo(path[path.Count - 1]))
            {
                return false;
            }

            waypoints.Clear();
            for (int i = 1; i < path.Count; i++)
            {
                AddStep(grid, path[i - 1], path[i]);
            }

            waypointIndex = 0;
            startedStepIndex = -1;
            lastCell = path[0];
            IsPaused = false;
            IsSprinting = sprint;
            IsMoving = true;
            MovementStarted?.Invoke(this);
            return true;
        }

        /// <summary>
        /// Points d'un pas de la case "from" à la case "to" : l'arrivée sur la case, précédée, pour une échelle,
        /// du pied (ou du haut) de l'échelle contre le mur, puis de l'autre bout.
        /// </summary>
        private void AddStep(TacticalGrid grid, GridPosition from, GridPosition to)
        {
            Vector3 start = grid.GridToWorld(from);
            Vector3 end = grid.GridToWorld(to);
            bool firstPoint = true;
            if (grid.AreLinked(from, to) && Mathf.Abs(end.y - start.y) > grid.MaxStepHeight)
            {
                // Le soldat monte collé au mur, du côté de la case du bas, puis passe sur la case du haut (ou l'inverse).
                Vector3 climbPoint = start;
                var flat = new Vector3(end.x - start.x, 0f, end.z - start.z);
                if (flat.sqrMagnitude > 0.01f)
                {
                    Vector3 lowSide = end.y > start.y ? -flat.normalized : flat.normalized;
                    climbPoint = (start + end) / 2f + lowSide * LadderWallOffset;
                }
                AddWaypoint(new Vector3(climbPoint.x, start.y, climbPoint.z), false, true, false, from, to);
                AddWaypoint(new Vector3(climbPoint.x, end.y, climbPoint.z), false, false, true, from, to);
                firstPoint = false;
            }
            AddWaypoint(end, true, firstPoint, false, from, to);
        }

        private void AddWaypoint(Vector3 position, bool isCell, bool startsStep, bool isClimb, GridPosition from, GridPosition cell)
        {
            waypoints.Add(new Waypoint
            {
                Position = position,
                IsCell = isCell,
                StartsStep = startsStep,
                IsClimb = isClimb,
                From = from,
                Cell = cell
            });
        }

        /// <summary>Arrête le soldat sur sa case actuelle (à appeler pendant CellReached).</summary>
        public void Pause()
        {
            if (IsMoving)
            {
                IsPaused = true;
            }
        }

        /// <summary>Reprend un déplacement mis en pause.</summary>
        public void Resume()
        {
            IsPaused = false;
        }

        /// <summary>
        /// Termine le déplacement tout de suite, là où se trouve le soldat (par exemple s'il est à terre ou assommé) :
        /// il occupe alors la dernière case atteinte, et non plus sa destination.
        /// MovementFinished est prévenu comme pour une arrivée normale.
        /// </summary>
        public void Interrupt()
        {
            if (!IsMoving)
            {
                return;
            }

            IsPaused = false;
            IsMoving = false;
            if (unit.IsPlacedOnGrid && unit.GridPosition != lastCell)
            {
                unit.MoveOccupancyTo(lastCell);
            }
            MovementFinished?.Invoke(this);
        }

        private void Update()
        {
            if (!IsMoving || IsPaused)
            {
                return;
            }

            // Durée à parcourir pendant cette image ; si on atteint une case, on continue vers la suivante.
            float remainingTime = Time.deltaTime;
            while (remainingTime > 0f && waypointIndex < waypoints.Count)
            {
                Waypoint waypoint = waypoints[waypointIndex];
                if (waypoint.StartsStep && startedStepIndex != waypointIndex)
                {
                    startedStepIndex = waypointIndex;
                    OpenDoorOnTheWay(waypoint.From, waypoint.Cell);
                }

                float speed = (waypoint.IsClimb ? climbSpeed : moveSpeed) * Mathf.Max(0.1f, SpeedFactor);
                float remainingDistance = speed * remainingTime;
                float distanceToTarget = Vector3.Distance(transform.position, waypoint.Position);

                if (distanceToTarget > remainingDistance)
                {
                    transform.position = Vector3.MoveTowards(transform.position, waypoint.Position, remainingDistance);
                    return;
                }

                transform.position = waypoint.Position;
                remainingTime -= distanceToTarget / speed;
                waypointIndex++;
                if (!waypoint.IsCell)
                {
                    continue; // point de passage d'une échelle : pas une case
                }

                lastCell = waypoint.Cell;
                AnyCellReached?.Invoke(this); // d'abord : un abonné de CellReached peut arrêter le soldat ici
                CellReached?.Invoke(this, waypoint.Cell);
                if (IsPaused || !IsMoving)
                {
                    return; // arrêté sur cette case : la suite attend Resume() (ou Interrupt() a tout terminé)
                }
            }

            if (waypointIndex >= waypoints.Count)
            {
                IsMoving = false;
                MovementFinished?.Invoke(this);
            }
        }

        /// <summary>Ouvre la porte fermée posée entre les deux cases, s'il y en a une (étape 40b).</summary>
        private void OpenDoorOnTheWay(GridPosition from, GridPosition to)
        {
            TacticalGrid grid = unit != null ? unit.Grid : null;
            if (grid != null && grid.TryGetClosedDoorBetween(from, to, out IGridDoor door))
            {
                door.Open();
            }
        }
    }
}
