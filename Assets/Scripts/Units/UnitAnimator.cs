using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>Posture de déplacement jouée par l'Animator (paramètre entier "MoveState").</summary>
    public enum UnitMoveState
    {
        Idle = 0,
        CoverIdle = 1,
        Walk = 2,
        Run = 3
    }

    /// <summary>
    /// Présentation : anime le modèle 3D d'un personnage (soldat ou garde) d'après ce qui se passe en jeu.
    /// Ne change aucune règle : il écoute le déplacement (marche ou course), les tirs, les blessures et la mort,
    /// et oriente le modèle (sens de la marche, cible visée, couverture).
    /// Sans Animator dans les enfants (capsule provisoire), il ne fait rien.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitAnimator : MonoBehaviour
    {
        public const string MoveStateParameter = "MoveState";
        public const string ShootTrigger = "Shoot";
        public const string HitTrigger = "Hit";
        public const string DieTrigger = "Die";
        public const string DeathClipName = "Death";

        private static readonly int MoveStateId = Animator.StringToHash(MoveStateParameter);
        private static readonly int ShootId = Animator.StringToHash(ShootTrigger);
        private static readonly int HitId = Animator.StringToHash(HitTrigger);
        private static readonly int DieId = Animator.StringToHash(DieTrigger);

        [Tooltip("Vitesse de rotation du modèle, en degrés par seconde.")]
        [SerializeField, Min(1f)] private float turnSpeed = 720f;
        [Tooltip("Durée utilisée pour l'animation de mort si le clip \"Death\" est introuvable, en secondes.")]
        [SerializeField, Min(0f)] private float fallbackDeathDuration = 2f;

        private Unit unit;
        private UnitMovement movement;
        private Health health;
        private ShotController shots;
        private Animator animator;
        private Transform model;
        private Vector3 lastPosition;
        private Quaternion targetRotation;
        private bool inCover;
        private bool isDead;
        private UnitMoveState currentState = (UnitMoveState)(-1);

        /// <summary>Vrai si le personnage a un modèle animé (sinon : capsule provisoire).</summary>
        public bool HasAnimatedModel => animator != null && animator.runtimeAnimatorController != null;

        /// <summary>Durée de l'animation de mort (le corps disparaît ensuite).</summary>
        public float DeathDuration { get; private set; }

        /// <summary>
        /// Posture à jouer : course ou marche pendant un déplacement, accroupi derrière une couverture à l'arrêt, debout sinon.
        /// </summary>
        public static UnitMoveState GetMoveState(bool isMoving, bool isSprinting, bool hasCover)
        {
            if (isMoving)
            {
                return isSprinting ? UnitMoveState.Run : UnitMoveState.Walk;
            }
            return hasCover ? UnitMoveState.CoverIdle : UnitMoveState.Idle;
        }

        /// <summary>
        /// Direction (sur la grille) de la meilleure couverture voisine : le personnage s'y adosse en lui faisant face.
        /// Retourne false si la case n'a aucune couverture.
        /// </summary>
        public static bool TryGetCoverDirection(TacticalGrid grid, GridPosition position, out GridPosition direction)
        {
            direction = default;
            if (grid == null || !grid.TryGetCell(position, out GridCell cell))
            {
                return false;
            }

            CoverLevel best = CoverLevel.None;
            IReadOnlyList<GridPosition> directions = GridPosition.CardinalDirections;
            for (int i = 0; i < directions.Count; i++)
            {
                CoverLevel side = CoverEvaluator.GetSideCover(grid, cell, position + directions[i]);
                if (side > best)
                {
                    best = side;
                    direction = directions[i];
                }
            }
            return best != CoverLevel.None;
        }

        private void Awake()
        {
            unit = GetComponent<Unit>();
            movement = GetComponent<UnitMovement>();
            health = GetComponent<Health>();
            animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false; // la position est pilotée par UnitMovement, pas par l'animation
                model = animator.transform;
                targetRotation = model.rotation;
            }
            DeathDuration = FindClipLength(DeathClipName, fallbackDeathDuration);
            shots = FindAnyObjectByType<ShotController>();
        }

        private void OnEnable()
        {
            if (movement != null)
            {
                movement.MovementStarted += OnMovementChanged;
                movement.MovementFinished += OnMovementChanged;
            }
            if (health != null)
            {
                health.Damaged += OnDamaged;
                health.Died += OnDied;
            }
            if (shots != null)
            {
                shots.ShotResolved += OnShotResolved;
            }
        }

        private void OnDisable()
        {
            if (movement != null)
            {
                movement.MovementStarted -= OnMovementChanged;
                movement.MovementFinished -= OnMovementChanged;
            }
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
            if (shots != null)
            {
                shots.ShotResolved -= OnShotResolved;
            }
        }

        private void Start()
        {
            // Start : le personnage est posé sur sa case (Unit.Start est passé ou passera avant la première image).
            lastPosition = transform.position;
            RefreshCover(true);
        }

        private void Update()
        {
            if (!HasAnimatedModel || isDead)
            {
                return;
            }

            Vector3 position = transform.position;
            if (movement != null && movement.IsMoving)
            {
                // Le modèle regarde dans le sens de la marche.
                Vector3 delta = position - lastPosition;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.000001f)
                {
                    targetRotation = Quaternion.LookRotation(delta);
                }
            }
            lastPosition = position;

            model.rotation = Quaternion.RotateTowards(model.rotation, targetRotation, turnSpeed * Time.deltaTime);
            ApplyMoveState();
        }

        private void OnMovementChanged(UnitMovement moved)
        {
            if (!moved.IsMoving)
            {
                RefreshCover(true);
            }
            ApplyMoveState();
        }

        private void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            if (shooter != unit || !HasAnimatedModel || isDead || target == null)
            {
                return;
            }

            Vector3 toTarget = target.transform.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.0001f)
            {
                targetRotation = Quaternion.LookRotation(toTarget);
                model.rotation = targetRotation; // le tir part tout de suite : le tireur fait face sans attendre
            }
            animator.SetTrigger(ShootId);
        }

        private void OnDamaged(Health damaged, int amount)
        {
            if (HasAnimatedModel && !damaged.IsDead && amount > 0)
            {
                animator.SetTrigger(HitId);
            }
        }

        private void OnDied(Health deadHealth)
        {
            isDead = true;
            if (HasAnimatedModel)
            {
                animator.ResetTrigger(HitId);
                animator.ResetTrigger(ShootId);
                animator.SetTrigger(DieId);
            }
        }

        /// <summary>Recalcule la couverture de la case : posture accroupie et orientation vers l'abri.</summary>
        private void RefreshCover(bool faceCover)
        {
            TacticalGrid grid = unit.Grid;
            inCover = false;
            if (grid == null || !TryGetCoverDirection(grid, unit.GridPosition, out GridPosition direction))
            {
                return;
            }

            inCover = true;
            if (faceCover && model != null)
            {
                Vector3 facing = grid.GridToWorld(unit.GridPosition + direction) - grid.GridToWorld(unit.GridPosition);
                facing.y = 0f;
                if (facing.sqrMagnitude > 0.0001f)
                {
                    targetRotation = Quaternion.LookRotation(facing);
                }
            }
        }

        private void ApplyMoveState()
        {
            if (!HasAnimatedModel || isDead)
            {
                return;
            }

            bool moving = movement != null && movement.IsMoving;
            UnitMoveState state = GetMoveState(moving, moving && movement.IsSprinting, inCover);
            if (state != currentState)
            {
                currentState = state;
                animator.SetInteger(MoveStateId, (int)state);
            }
        }

        private float FindClipLength(string clipName, float fallback)
        {
            if (!HasAnimatedModel)
            {
                return fallback;
            }

            AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && clips[i].name == clipName)
                {
                    return clips[i].length;
                }
            }
            return fallback;
        }
    }
}
