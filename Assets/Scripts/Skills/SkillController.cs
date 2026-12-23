using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Compétences actives des classes, placé sur "Squad" (GameDesign, « Classes et compétences ») :
    /// touche 6 (ou bouton de la compétence) pour le soldat sélectionné.
    /// - Assaut éclair (Soldat) : mode AssaultMove (zone bleue), clic droit pour se déplacer ; la compétence est payée
    ///   au départ (1 point, repos), puis la visée s'ouvre à l'arrivée pour un tir gratuit. Sans ennemi en vue, le tir est perdu.
    /// - Tir de suppression (Jaffa) : la visée s'ouvre (AimPurpose.Suppression) ; la cible confirmée est mise sous suppression.
    /// - Soins (Scientifique) et Coordination (Archéologue) : mode SkillTarget, clic gauche sur un allié entouré en vert.
    /// Échap, la touche 6 ou le bouton annulent tant que la compétence n'est pas payée.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState), typeof(TargetingController))]
    public sealed class SkillController : MonoBehaviour
    {
        private const string LogPrefix = "[SkillController] ";
        private const string ActionMapName = "Tactical";

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Gestionnaire des tours (numéro du tour pour le repos). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Déplacements (Assaut éclair). Si vide, celui de \"Squad\".")]
        [SerializeField] private UnitMoveController moveController;
        [Tooltip("Caméra utilisée pour savoir quel allié est sous la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques des personnages cliquables.")]
        [SerializeField] private LayerMask unitLayers;
        [Tooltip("Calques qui arrêtent la ligne de vue (Coordination : allié en vue).")]
        [SerializeField] private LayerMask sightBlockingLayers;
        [SerializeField, Min(1f)] private float maxPointerDistance = 200f;

        private readonly List<Unit> candidates = new List<Unit>();
        private readonly List<Unit> scratchCandidates = new List<Unit>();

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private TargetingController targeting;
        private InputAction skillAction;
        private InputAction cancelAction;
        private InputAction selectAction;
        private InputAction moveOrderAction;
        private InputAction pointerPositionAction;

        // Soins : déplacement possible dans la zone bleue avant de soigner (1 point de plus, soit 2 au total).
        private bool healMoveAvailable;
        private UnitMovement pendingSkillMoveMovement;
        private int skillMoveStartFrame = -1;

        // Assaut éclair : soldat parti, la visée s'ouvre à son arrivée.
        private Unit pendingAssaultUnit;
        private UnitMovement pendingAssaultMovement;

        /// <summary>Prévient qu'un choix commence (zone de l'Assaut éclair, choix d'un allié).</summary>
        public event Action ChoiceStarted;

        /// <summary>Prévient qu'un choix se termine (annulation, compétence utilisée).</summary>
        public event Action ChoiceEnded;

        /// <summary>Prévient que la liste des alliés possibles a changé (Soins : le soigneur s'est déplacé).</summary>
        public event Action CandidatesChanged;

        /// <summary>
        /// Prévient qu'une compétence a été utilisée : soldat, cible (null pour l'Assaut éclair), compétence,
        /// effet obtenu (points de vie rendus, malus posé, points d'action rendus ; 0 pour l'Assaut éclair).
        /// </summary>
        public event Action<Unit, Unit, SkillData, int> SkillUsed;

        /// <summary>Soldat qui utilise la compétence en cours de choix (null hors choix).</summary>
        public Unit User { get; private set; }

        /// <summary>Compétence en cours de choix (null hors choix).</summary>
        public SkillData ChoosingSkill { get; private set; }

        /// <summary>Soins : vrai tant que le soigneur peut encore se déplacer (zone bleue) avant de soigner.</summary>
        public bool CanMoveBeforeSkill => User != null && healMoveAvailable;

        /// <summary>Soins : vrai pendant le déplacement du soigneur vers un blessé.</summary>
        public bool IsSkillMoveInProgress => pendingSkillMoveMovement != null;

        /// <summary>Alliés qu'on peut choisir (Soins, Coordination), vide hors choix.</summary>
        public IReadOnlyList<Unit> Candidates => candidates;

        /// <summary>
        /// Vrai pendant un choix : zone de l'Assaut éclair, choix d'un allié, visée d'une compétence (tir de suppression,
        /// tir de l'Assaut éclair). C'est alors le bouton de la compétence qui devient « ANNULER ».
        /// </summary>
        public bool IsChoosing => User != null || (targeting != null && targeting.IsAiming && targeting.Purpose != AimPurpose.Shot);

        /// <summary>Numéro du tour en cours (1 sans gestionnaire des tours).</summary>
        public int CurrentTurn => turnManager != null ? turnManager.TurnNumber : 1;

        /// <summary>État de la compétence du soldat sélectionné (null s'il n'en a pas).</summary>
        public UnitSkills SelectedUnitSkills
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return unit != null && unit.TryGetComponent(out UnitSkills skills) && skills.Skill != null ? skills : null;
            }
        }

        /// <summary>Vrai si le soldat sélectionné peut utiliser sa compétence maintenant.</summary>
        public bool CanUseSkill
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                UnitSkills skills = SelectedUnitSkills;
                if (skills == null || IsChoosing || pendingAssaultUnit != null
                    || (turnManager != null && !turnManager.IsPlayerTurn)
                    || modeState.Current != TacticalMode.Move
                    || unit.Team != UnitTeam.Player || !unit.IsPlacedOnGrid
                    || !skills.IsReady(CurrentTurn) || IsAnySquadMemberMoving())
                {
                    return false;
                }

                SkillData skill = skills.Skill;
                if (skill.ActionPointCost > 0
                    && !(unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(skill.ActionPointCost)))
                {
                    return false;
                }

                switch (skill.Kind)
                {
                    case SkillKind.AssaultMove:
                        return moveController != null && unit.GetComponent<UnitMovement>() != null && HasWeaponAndAmmo(unit);
                    case SkillKind.Suppression:
                        return HasWeaponAndAmmo(unit);
                    case SkillKind.Heal:
                        CollectCandidates(unit, skill, scratchCandidates);
                        return scratchCandidates.Count > 0 || (CanAffordHealMove(unit, skill) && HasWoundedAlly());
                    default:
                        CollectCandidates(unit, skill, scratchCandidates);
                        return scratchCandidates.Count > 0;
                }
            }
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, TurnManager turns, UnitMoveController moves, Camera cameraForPointer,
            LayerMask clickableUnits, LayerMask sightBlockers)
        {
            gridManager = grid;
            turnManager = turns;
            moveController = moves;
            pointerCamera = cameraForPointer;
            unitLayers = clickableUnits;
            sightBlockingLayers = sightBlockers;
        }

        /// <summary>Commence la compétence du soldat sélectionné. Retourne false si c'est impossible.</summary>
        public bool TryStartSkill()
        {
            if (!CanUseSkill)
            {
                return false;
            }

            Unit unit = selection.SelectedUnit;
            SkillData skill = unit.GetComponent<UnitSkills>().Skill;
            switch (skill.Kind)
            {
                case SkillKind.Suppression:
                    // Le choix de la cible passe par le mode visée ; l'effet est appliqué à la confirmation.
                    return targeting.TryStartSkillAiming(AimPurpose.Suppression);

                case SkillKind.AssaultMove:
                    BeginChoice(unit, skill);
                    modeState.SetMode(TacticalMode.AssaultMove);
                    break;

                default:
                    BeginChoice(unit, skill);
                    CollectCandidates(unit, skill, candidates);
                    if (skill.Kind == SkillKind.Heal && CanAffordHealMove(unit, skill) && moveController != null)
                    {
                        healMoveAvailable = true;
                        moveController.SetSkillMoveAllowed(true);
                    }
                    modeState.SetMode(TacticalMode.SkillTarget);
                    break;
            }

            ChoiceStarted?.Invoke();
            return true;
        }

        /// <summary>Annule le choix en cours sans rien dépenser.</summary>
        public void CancelSkill()
        {
            if (targeting.IsAiming && targeting.Purpose != AimPurpose.Shot)
            {
                targeting.CancelAiming();
            }
            EndChoice();
        }

        /// <summary>
        /// Remplit results (vidée d'abord) avec les alliés qu'on peut choisir pour une compétence de soutien :
        /// Soins : soldat blessé (ou à terre, étape 33) sur la case du soigneur ou l'une des 8 cases autour ;
        /// Coordination : autre soldat en vue, à RangeInCells cases ou moins, à qui il manque au moins 1 point,
        /// ni en vigilance ni à l'abri.
        /// </summary>
        public void CollectCandidates(Unit user, SkillData skill, List<Unit> results)
        {
            results.Clear();
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (user == null || skill == null || grid == null)
            {
                return;
            }

            IReadOnlyList<Unit> squad = selection.Units;
            for (int i = 0; i < squad.Count; i++)
            {
                Unit ally = squad[i];
                if (skill.Kind == SkillKind.Heal && IsRescuable(ally))
                {
                    // Soldat à terre : Soins le relève.
                    if (SkillRules.IsHealNeighbor(user.GridPosition, ally.GridPosition))
                    {
                        results.Add(ally);
                    }
                    continue;
                }
                if (!TargetFinder.IsInPlay(ally))
                {
                    continue;
                }

                if (skill.Kind == SkillKind.Heal)
                {
                    if (SkillRules.IsHealNeighbor(user.GridPosition, ally.GridPosition)
                        && ally.TryGetComponent(out Health health) && health.IsWounded)
                    {
                        results.Add(ally);
                    }
                }
                else if (skill.Kind == SkillKind.Coordination)
                {
                    if (ally != user
                        && ally.TryGetComponent(out UnitActionPoints points)
                        && SkillRules.CanReceiveCoordination(points.Current, points.Max, IsOnOverwatch(ally), IsHunkered(ally))
                        && TargetFinder.CanSee(grid, user, ally, skill.RangeInCells, sightBlockingLayers))
                    {
                        results.Add(ally);
                    }
                }
            }
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();
            targeting = GetComponent<TargetingController>();

            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (moveController == null)
            {
                moveController = GetComponent<UnitMoveController>();
            }
            if (pointerCamera == null)
            {
                pointerCamera = Camera.main;
            }

            if (!ResolveInputActions())
            {
                enabled = false;
            }
        }

        private void OnEnable()
        {
            skillAction?.actionMap.Enable();
            selection.SelectionChanged += OnSelectionChanged;
            targeting.SuppressionConfirmed += OnSuppressionConfirmed;
            if (moveController != null)
            {
                moveController.AssaultMoveStarted += OnAssaultMoveStarted;
                moveController.SkillMoveStarted += OnSkillMoveStarted;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            selection.SelectionChanged -= OnSelectionChanged;
            targeting.SuppressionConfirmed -= OnSuppressionConfirmed;
            if (moveController != null)
            {
                moveController.AssaultMoveStarted -= OnAssaultMoveStarted;
                moveController.SkillMoveStarted -= OnSkillMoveStarted;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
            EndChoice();
        }

        private void Update()
        {
            if (pendingAssaultUnit != null)
            {
                UpdatePendingAssault();
            }
            if (pendingSkillMoveMovement != null && !pendingSkillMoveMovement.IsMoving)
            {
                // Soins : le soigneur est arrivé, les blessés autour de sa nouvelle case peuvent être choisis.
                pendingSkillMoveMovement = null;
                if (User != null && ChoosingSkill != null)
                {
                    CollectCandidates(User, ChoosingSkill, candidates);
                    CandidatesChanged?.Invoke();
                }
            }

            if (skillAction.WasPressedThisFrame())
            {
                if (IsChoosing)
                {
                    CancelSkill();
                }
                else if (!TryStartSkill() && SelectedUnitSkills != null)
                {
                    Debug.Log(LogPrefix + $"{SelectedUnitSkills.Skill.DisplayName} est indisponible pour le moment.", this);
                }
                return;
            }

            if (User == null)
            {
                return;
            }

            // Le mode a été changé par un autre système : le choix n'a plus lieu d'être.
            if (modeState.Current != TacticalMode.AssaultMove && modeState.Current != TacticalMode.SkillTarget)
            {
                EndChoice(false);
                return;
            }

            bool pointerOverUi = UiPointerGuard.IsPointerOverUi();
            if (cancelAction.WasPressedThisFrame())
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                CancelSkill();
                return;
            }

            // En choix d'allié, le clic droit annule, sauf s'il peut servir à se déplacer (Soins) ;
            // en Assaut éclair, il commande le déplacement (UnitMoveController).
            if (modeState.Current == TacticalMode.SkillTarget)
            {
                bool rightClickMoves = healMoveAvailable || pendingSkillMoveMovement != null || skillMoveStartFrame == Time.frameCount;
                if (moveOrderAction.WasPressedThisFrame() && !pointerOverUi && !rightClickMoves)
                {
                    CancelSkill();
                }
                else if (selectAction.WasPressedThisFrame() && !pointerOverUi && !modeState.ChangedThisFrame)
                {
                    TryApplyToClickedAlly();
                }
            }
        }

        private void BeginChoice(Unit unit, SkillData skill)
        {
            User = unit;
            ChoosingSkill = skill;
            candidates.Clear();
        }

        /// <summary>Termine le choix en cours ; revient au mode déplacement si demandé.</summary>
        private void EndChoice(bool restoreMoveMode = true)
        {
            if (User == null)
            {
                return;
            }

            User = null;
            ChoosingSkill = null;
            candidates.Clear();
            healMoveAvailable = false;
            pendingSkillMoveMovement = null;
            if (moveController != null)
            {
                moveController.SetSkillMoveAllowed(false);
            }
            if (restoreMoveMode && (modeState.Current == TacticalMode.AssaultMove || modeState.Current == TacticalMode.SkillTarget))
            {
                modeState.SetMode(TacticalMode.Move);
            }
            ChoiceEnded?.Invoke();
        }

        private void OnSelectionChanged(Unit unit)
        {
            if (User != null && unit != User)
            {
                CancelSkill(); // changer de soldat annule le choix
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            CancelSkill();
            pendingAssaultUnit = null;
            pendingAssaultMovement = null;
        }

        /// <summary>Soins : le soigneur se rapproche (1 point, dépensé par le déplacement) ; un seul déplacement possible.</summary>
        private void OnSkillMoveStarted(Unit unit)
        {
            if (unit == null || unit != User)
            {
                return;
            }

            healMoveAvailable = false;
            skillMoveStartFrame = Time.frameCount;
            moveController.SetSkillMoveAllowed(false);
            pendingSkillMoveMovement = unit.GetComponent<UnitMovement>();
            candidates.Clear();
            CandidatesChanged?.Invoke();
        }

        /// <summary>Assaut éclair : le déplacement a commencé, la compétence est payée (point d'action, repos).</summary>
        private void OnAssaultMoveStarted(Unit unit)
        {
            SkillData skill = ChoosingSkill;
            if (unit == null || unit != User || skill == null || skill.Kind != SkillKind.AssaultMove)
            {
                return;
            }

            PaySkill(unit, skill);
            pendingAssaultUnit = unit;
            pendingAssaultMovement = unit.GetComponent<UnitMovement>();
            EndChoice();
            Debug.Log(LogPrefix + $"{unit.DisplayName} lance un Assaut éclair : déplacement, puis tir.", this);
            SkillUsed?.Invoke(unit, null, skill, 0);
        }

        /// <summary>Assaut éclair : à l'arrivée, la visée s'ouvre pour le tir gratuit (annulable : il est alors perdu).</summary>
        private void UpdatePendingAssault()
        {
            if (pendingAssaultMovement != null && pendingAssaultMovement.IsMoving)
            {
                return;
            }

            Unit unit = pendingAssaultUnit;
            pendingAssaultUnit = null;
            pendingAssaultMovement = null;
            if (!TargetFinder.IsInPlay(unit))
            {
                return;
            }

            if (selection.SelectedUnit != unit)
            {
                selection.Select(unit);
            }
            if (!targeting.TryStartSkillAiming(AimPurpose.AssaultShot))
            {
                Debug.Log(LogPrefix + $"{unit.DisplayName} ne peut pas tirer à l'arrivée : le tir de l'Assaut éclair est perdu.", this);
            }
        }

        private void OnSuppressionConfirmed(Unit shooter, Unit target)
        {
            if (shooter == null || target == null || !shooter.TryGetComponent(out UnitSkills skills))
            {
                return;
            }
            SkillData skill = skills.Skill;
            if (skill == null || skill.Kind != SkillKind.Suppression || !skills.IsReady(CurrentTurn))
            {
                return;
            }
            if (!target.TryGetComponent(out UnitSuppression suppression))
            {
                Debug.LogWarning(LogPrefix + $"{target.DisplayName} ne peut pas être mis sous suppression (composant UnitSuppression absent).", target);
                return;
            }

            PaySkill(shooter, skill);
            suppression.Apply(skill.Power, shooter);
            Debug.Log(LogPrefix + $"{shooter.DisplayName} met {target.DisplayName} sous suppression (−{skill.Power} % pour toucher).", this);
            SkillUsed?.Invoke(shooter, target, skill, skill.Power);
        }

        /// <summary>Soins ou Coordination : clic gauche sur un allié entouré en vert.</summary>
        private void TryApplyToClickedAlly()
        {
            if (pointerCamera == null)
            {
                return;
            }

            Ray ray = pointerCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>());
            if (!Physics.Raycast(ray, out RaycastHit hit, maxPointerDistance, unitLayers, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            Unit clicked = hit.collider.GetComponentInParent<Unit>();
            if (clicked == null || !candidates.Contains(clicked))
            {
                return; // pas un allié possible
            }

            Unit user = User;
            SkillData skill = ChoosingSkill;
            int effect = 0;
            if (skill.Kind == SkillKind.Heal && clicked.TryGetComponent(out UnitDowned downed) && downed.CanBeRescued)
            {
                // Soldat à terre : il se relève avec les points de la compétence.
                effect = downed.Rescue(skill.Power, user) ? clicked.GetComponent<Health>().Current : 0;
                Debug.Log(LogPrefix + $"{user.DisplayName} relève {clicked.DisplayName} : {effect} point(s) de vie.", this);
            }
            else if (skill.Kind == SkillKind.Heal && clicked.TryGetComponent(out Health health))
            {
                effect = health.Heal(skill.Power);
                Debug.Log(LogPrefix + $"{user.DisplayName} soigne {clicked.DisplayName} : +{effect} points de vie.", this);
            }
            else if (skill.Kind == SkillKind.Coordination && clicked.TryGetComponent(out UnitActionPoints points))
            {
                effect = points.Restore(skill.Power);
                Debug.Log(LogPrefix + $"{user.DisplayName} coordonne {clicked.DisplayName} : +{effect} point d'action.", this);
            }

            PaySkill(user, skill);
            EndChoice();
            SkillUsed?.Invoke(user, clicked, skill, effect);
        }

        /// <summary>Dépense le coût de la compétence et note son utilisation (début du repos).</summary>
        private void PaySkill(Unit user, SkillData skill)
        {
            if (skill.ActionPointCost > 0 && user.TryGetComponent(out UnitActionPoints points))
            {
                points.TrySpend(skill.ActionPointCost);
            }
            if (user.TryGetComponent(out UnitSkills skills))
            {
                skills.MarkUsed(CurrentTurn);
            }
        }

        /// <summary>Soins : assez de points pour se déplacer (1) puis soigner (coût de la compétence).</summary>
        private static bool CanAffordHealMove(Unit unit, SkillData skill)
        {
            return unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(skill.ActionPointCost + 1)
                && unit.GetComponent<UnitMovement>() != null;
        }

        /// <summary>Vrai si un soldat en jeu est blessé (Soins possibles après un déplacement).</summary>
        private bool HasWoundedAlly()
        {
            IReadOnlyList<Unit> squad = selection.Units;
            for (int i = 0; i < squad.Count; i++)
            {
                if ((TargetFinder.IsInPlay(squad[i]) && squad[i].TryGetComponent(out Health health) && health.IsWounded) || IsRescuable(squad[i]))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Soldat à terre qui peut encore être secouru (étape 33).</summary>
        private static bool IsRescuable(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitDowned downed) && downed.CanBeRescued;
        }

        private static bool HasWeaponAndAmmo(Unit unit)
        {
            return unit.TryGetComponent(out Combatant combatant) && combatant.Weapon != null && UnitAmmo.HasAmmo(unit);
        }

        private static bool IsOnOverwatch(Unit unit)
        {
            return unit.TryGetComponent(out UnitOverwatch overwatch) && overwatch.IsActive;
        }

        private static bool IsHunkered(Unit unit)
        {
            return unit.TryGetComponent(out UnitHunker hunker) && hunker.IsActive;
        }

        private bool IsAnySquadMemberMoving()
        {
            IReadOnlyList<Unit> squad = selection.Units;
            for (int i = 0; i < squad.Count; i++)
            {
                if (squad[i] != null && squad[i].TryGetComponent(out UnitMovement movement) && movement.IsMoving)
                {
                    return true;
                }
            }
            return false;
        }

        private bool ResolveInputActions()
        {
            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            if (map == null)
            {
                Debug.LogError(LogPrefix + $"Carte d'actions \"{ActionMapName}\" introuvable dans les actions du projet.", this);
                return false;
            }

            skillAction = map.FindAction("Skill");
            if (skillAction == null)
            {
                Debug.LogError(LogPrefix + $"Action \"{ActionMapName}/Skill\" introuvable : la touche 6 ne fonctionnera pas.", this);
                return false;
            }
            cancelAction = map.FindAction("Cancel", true);
            selectAction = map.FindAction("Select", true);
            moveOrderAction = map.FindAction("MoveOrder", true);
            pointerPositionAction = map.FindAction("PointerPosition", true);
            return true;
        }
    }
}
