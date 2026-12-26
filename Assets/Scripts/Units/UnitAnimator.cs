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
    /// Chute (mort ou soldat à terre) : le corps reste centré sur sa case pendant toute l'animation, couché dans
    /// la direction choisie par LyingPlacement (diagonale de la case de préférence, jamais dans un mur), au-dessus du sol.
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

        // Corps couché (étape 33).
        /// <summary>
        /// Pose de fin de l'animation de mort mesurée sur le modèle des personnages du projet (repère du modèle) :
        /// tête, milieu des pieds, mains, bassin. Utilisée si la mesure au démarrage échoue.
        /// </summary>
        private static readonly Vector3[] DefaultLyingPoints =
        {
            new Vector3(-0.14f, 0.17f, 1.73f), new Vector3(0.05f, 0.05f, 0.41f),
            new Vector3(-0.61f, 0.04f, 1.93f), new Vector3(0.35f, 0.11f, 1.88f), new Vector3(-0.08f, 0.12f, 1.16f)
        };

        private static readonly HumanBodyBones[] LyingBones =
        {
            HumanBodyBones.Head, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.Hips
        };

        private readonly Vector3[] lyingPoints = new Vector3[5];
        private Vector3 modelLocalPosition;
        private bool placingBody;
        private float bodyStartYaw;
        private LyingPlacement.Result bodyPlacement;
        private Transform headBone;
        private Transform leftFootBone;
        private Transform rightFootBone;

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
                modelLocalPosition = model.localPosition;
                if (animator.isHuman)
                {
                    headBone = animator.GetBoneTransform(HumanBodyBones.Head);
                    leftFootBone = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    rightFootBone = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                }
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
                health.Revived += OnRevived;
            }
            if (shots != null)
            {
                shots.ShotResolved += OnShotResolved;
                shots.CoverShot += OnCoverShot;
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
                health.Revived -= OnRevived;
            }
            if (shots != null)
            {
                shots.ShotResolved -= OnShotResolved;
                shots.CoverShot -= OnCoverShot;
            }
        }

        private void Start()
        {
            // Start : le personnage est posé sur sa case (Unit.Start est passé ou passera avant la première image).
            lastPosition = transform.position;
            MeasureLyingPose();
            RefreshCover(true);
        }

        /// <summary>
        /// Mesure la pose de fin de l'animation de mort (une fois, au démarrage) : l'animation est jouée à sa fin,
        /// les os sont relevés, puis l'Animator revient à son état de départ. Sinon : la pose mesurée sur les modèles du projet.
        /// </summary>
        private void MeasureLyingPose()
        {
            System.Array.Copy(DefaultLyingPoints, lyingPoints, lyingPoints.Length);
            if (!HasAnimatedModel || headBone == null || leftFootBone == null || rightFootBone == null)
            {
                return;
            }

            animator.Play(DeathClipName, 0, 1f);
            animator.Update(0f);
            var measured = new Vector3[LyingBones.Length];
            bool complete = animator.GetCurrentAnimatorStateInfo(0).IsName(DeathClipName);
            for (int i = 0; i < LyingBones.Length && complete; i++)
            {
                Transform bone = animator.GetBoneTransform(LyingBones[i]);
                complete = bone != null;
                if (complete)
                {
                    measured[i] = model.InverseTransformPoint(bone.position);
                }
            }
            animator.Rebind();
            animator.Update(0f);

            // Une tête encore en hauteur : la mesure n'a pas pris la pose couchée, on garde les valeurs par défaut.
            if (!complete || measured[0].y > 0.8f)
            {
                return;
            }
            lyingPoints[0] = measured[0];
            lyingPoints[1] = (measured[1] + measured[2]) * 0.5f;
            lyingPoints[2] = measured[3];
            lyingPoints[3] = measured[4];
            lyingPoints[4] = measured[5];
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

        /// <summary>Pendant la chute : le corps reste centré sur la case, tourne vers la direction choisie et se pose au-dessus du sol.</summary>
        private void LateUpdate()
        {
            if (!placingBody || model == null)
            {
                return;
            }

            AnimatorStateInfo info = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            float progress = info.IsName(DeathClipName) ? Mathf.Clamp01(info.normalizedTime) : 0f;

            float yaw = Mathf.LerpAngle(bodyStartYaw, bodyPlacement.Yaw, Mathf.SmoothStep(0f, 1f, progress / 0.2f));
            model.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Milieu du corps en ce moment (entre la tête et les pieds), ramené au-dessus des pieds du personnage.
            Vector3 head = model.InverseTransformPoint(headBone.position);
            Vector3 feet = model.InverseTransformPoint((leftFootBone.position + rightFootBone.position) * 0.5f);
            Vector3 center = model.rotation * ((head + feet) * 0.5f);
            Vector3 offset = new Vector3(-center.x, bodyPlacement.Offset.y * progress, -center.z);
            model.position = transform.position + offset;

            if (progress >= 1f)
            {
                placingBody = false; // couché : la pose ne bouge plus
            }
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
            if (target != null)
            {
                OnCoverShot(shooter, target.transform.position);
            }
        }

        /// <summary>Le tireur se tourne vers le point visé et tire.</summary>
        private void OnCoverShot(Unit shooter, Vector3 point)
        {
            if (shooter != unit || !HasAnimatedModel || isDead)
            {
                return;
            }

            Vector3 toTarget = point - transform.position;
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

        private void OnDied(Health deadHealth) => Collapse();

        /// <summary>Le personnage s'effondre et ne se relève plus : mort, à terre, ou assommé puis capturé (étape 80).</summary>
        internal void Collapse()
        {
            isDead = true;
            if (HasAnimatedModel)
            {
                animator.ResetTrigger(HitId);
                animator.ResetTrigger(ShootId);
                animator.SetTrigger(DieId);
                if (headBone != null && leftFootBone != null && rightFootBone != null)
                {
                    bodyStartYaw = model.eulerAngles.y;
                    bodyPlacement = LyingPlacement.Choose(unit.Grid, transform.position, bodyStartYaw, lyingPoints);
                    placingBody = true;
                }
            }
        }

        /// <summary>Soldat à terre secouru (étape 33) : le modèle est remis debout, dans sa posture normale.</summary>
        private void OnRevived(Health revived)
        {
            isDead = false;
            placingBody = false;
            if (!HasAnimatedModel)
            {
                return;
            }
            model.localPosition = modelLocalPosition;
            model.rotation = targetRotation;
            animator.Rebind(); // revient à l'état de départ (debout), sans animation pour se relever
            animator.Update(0f);
            currentState = (UnitMoveState)(-1);
            RefreshCover(true);
            ApplyMoveState();
        }

        /// <summary>Direction du modèle (degrés), enregistrée avec la mission (étape 55).</summary>
        internal float FacingYaw => model != null ? targetRotation.eulerAngles.y : transform.eulerAngles.y;

        /// <summary>
        /// Reprise d'une mission sauvegardée : le personnage vient d'être posé sur sa case. Couverture relue, modèle tourné comme avant.
        /// </summary>
        internal void RestoreFacing(float yaw)
        {
            lastPosition = transform.position;
            RefreshCover(false);
            targetRotation = Quaternion.Euler(0f, yaw, 0f);
            if (model != null)
            {
                model.rotation = targetRotation;
            }
            ApplyMoveState();
        }

        /// <summary>Déjà à terre à la reprise de la mission : la pose couchée directement, sans l'animation de chute.</summary>
        internal void LieDownAtOnce()
        {
            isDead = true;
            if (!HasAnimatedModel)
            {
                return;
            }
            animator.Play(DeathClipName, 0, 1f);
            animator.Update(0f);
            if (headBone != null && leftFootBone != null && rightFootBone != null)
            {
                bodyStartYaw = model.eulerAngles.y;
                bodyPlacement = LyingPlacement.Choose(unit.CarryGrid, transform.position, bodyStartYaw, lyingPoints);
                placingBody = true; // LateUpdate place le corps au centre de la case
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
