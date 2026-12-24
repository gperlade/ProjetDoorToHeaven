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
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitMovement : MonoBehaviour
    {
        [Tooltip("Nombre de cases parcourues avec une action de déplacement.")]
        [SerializeField, Min(1)] private int movementRange = 7;
        [Tooltip("Vitesse de glissement, en mètres par seconde.")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 4f;

        private readonly List<Vector3> waypoints = new List<Vector3>();
        private readonly List<GridPosition> waypointCells = new List<GridPosition>();
        private int waypointIndex;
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

        public Unit Unit => unit;
        /// <summary>Cases parcourues avec une action, compétences de l'arbre comprises (étape 37).</summary>
        public int MovementRange => Mathf.Max(1, movementRange + Skills.UnitPerks.Get(this, Skills.PerkType.Mobility));

        /// <summary>Cases par action de déplacement (type d'ennemi, étape 38 ; outils d'éditeur et tests).</summary>
        public void SetMovementRange(int cells)
        {
            movementRange = Mathf.Max(1, cells);
        }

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
            waypointCells.Clear();
            for (int i = 1; i < path.Count; i++)
            {
                waypoints.Add(grid.GridToWorld(path[i]));
                waypointCells.Add(path[i]);
            }

            waypointIndex = 0;
            IsPaused = false;
            IsSprinting = sprint;
            IsMoving = true;
            MovementStarted?.Invoke(this);
            return true;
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
        /// Termine le déplacement tout de suite, là où se trouve le soldat (par exemple s'il a été éliminé).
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
            MovementFinished?.Invoke(this);
        }

        private void Update()
        {
            if (!IsMoving || IsPaused)
            {
                return;
            }

            // Distance à parcourir pendant cette image ; si on atteint une case, on continue vers la suivante.
            float remainingDistance = moveSpeed * Time.deltaTime;
            while (remainingDistance > 0f && waypointIndex < waypoints.Count)
            {
                Vector3 target = waypoints[waypointIndex];
                float distanceToTarget = Vector3.Distance(transform.position, target);

                if (distanceToTarget > remainingDistance)
                {
                    transform.position = Vector3.MoveTowards(transform.position, target, remainingDistance);
                    return;
                }

                transform.position = target;
                remainingDistance -= distanceToTarget;
                GridPosition reachedCell = waypointCells[waypointIndex];
                waypointIndex++;

                CellReached?.Invoke(this, reachedCell);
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
    }
}
