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
        private int waypointIndex;
        private Unit unit;

        /// <summary>Prévient qu'un déplacement commence.</summary>
        public event Action<UnitMovement> MovementStarted;

        /// <summary>Prévient que le soldat est arrivé à destination.</summary>
        public event Action<UnitMovement> MovementFinished;

        public Unit Unit => unit;
        public int MovementRange => movementRange;
        public bool IsMoving { get; private set; }

        private void Awake()
        {
            unit = GetComponent<Unit>();
        }

        /// <summary>
        /// Lance le déplacement le long d'un chemin (case de départ incluse en premier).
        /// La case d'arrivée est réservée tout de suite, la case de départ libérée.
        /// Retourne false si le déplacement est impossible (déjà en mouvement, chemin invalide, case prise).
        /// </summary>
        public bool StartMove(IReadOnlyList<GridPosition> path)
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
                waypoints.Add(grid.GridToWorld(path[i]));
            }

            waypointIndex = 0;
            IsMoving = true;
            MovementStarted?.Invoke(this);
            return true;
        }

        private void Update()
        {
            if (!IsMoving)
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
                waypointIndex++;
            }

            if (waypointIndex >= waypoints.Count)
            {
                IsMoving = false;
                MovementFinished?.Invoke(this);
            }
        }
    }
}
