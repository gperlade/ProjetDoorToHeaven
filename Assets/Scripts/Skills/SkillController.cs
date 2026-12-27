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
    /// Compétences actives, placé sur "Squad" (GameDesign, « Classes et compétences ») : touche 6 (ou bouton) pour la compétence
    /// de la classe du soldat sélectionné, touche 8 pour celle de sa spécialisation (étape 37), touche F pour son pouvoir des Anciens
    /// (étape 91).
    /// - Assaut éclair : mode AssaultMove (zone bleue), clic droit pour se déplacer ; la compétence est payée au départ,
    ///   puis la visée s'ouvre à l'arrivée pour un tir gratuit. Sans ennemi en vue, le tir est perdu.
    /// - Tir de suppression, Tir ajusté, Analyse tactique : la visée s'ouvre ; la cible confirmée reçoit l'effet
    ///   (le Tir ajusté est un vrai tir, avec ses bonus, payé par la compétence).
    /// - Onde de force : la visée s'ouvre avec la portée du pouvoir ; la cible confirmée est blessée et assommée, sans jet.
    /// - Soins, Coordination, Bouclier personnel, Bouclier et Guérison des Anciens : mode SkillTarget, clic gauche sur un allié entouré en vert.
    /// - Soins d'urgence, Kel'no'reem, Cri de guerre, Second souffle : effet immédiat à l'appui.
    /// Échap, la touche ou le bouton annulent tant que la compétence n'est pas payée.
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
        private InputAction specialSkillAction; // touche 8 (étape 37), facultative : absente des anciennes actions
        private InputAction ancientSkillAction; // touche F (étape 91), facultative elle aussi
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

        // Emplacement de la compétence en cours de choix d'un allié, et de celle qui a ouvert la visée.
        private int userSlot = -1;
        private int aimingSlot = -1;

        /// <summary>Prévient qu'un choix commence (zone de l'Assaut éclair, choix d'un allié).</summary>
        public event Action ChoiceStarted;

        /// <summary>Prévient qu'un choix se termine (annulation, compétence utilisée).</summary>
        public event Action ChoiceEnded;

        /// <summary>Prévient que la liste des alliés possibles a changé (Soins : le soigneur s'est déplacé).</summary>
        public event Action CandidatesChanged;

        /// <summary>
        /// Prévient qu'une compétence a été utilisée : soldat, cible (null pour l'Assaut éclair et les effets de zone),
        /// compétence, effet obtenu (points de vie rendus, malus ou bonus posé, points d'action rendus, alliés touchés ; 0 sinon).
        /// </summary>
        public event Action<Unit, Unit, SkillData, int> SkillUsed;

        /// <summary>Soldat qui utilise la compétence en cours de choix (null hors choix).</summary>
        public Unit User { get; private set; }

        /// <summary>Compétence en cours de choix (null hors choix).</summary>
        public SkillData ChoosingSkill { get; private set; }

        /// <summary>Emplacement de la compétence en cours de choix ou de visée (-1 hors choix ; le tir de l'Assaut éclair compte pour la classe).</summary>
        public int ChoosingSlot
        {
            get
            {
                if (User != null)
                {
                    return userSlot;
                }
                if (!IsSkillAiming)
                {
                    return -1;
                }
                return aimingSlot >= 0 ? aimingSlot : UnitSkills.ClassSlot;
            }
        }

        /// <summary>Soins : vrai tant que le soigneur peut encore se déplacer (zone bleue) avant de soigner.</summary>
        public bool CanMoveBeforeSkill => User != null && healMoveAvailable;

        /// <summary>Soins : vrai pendant le déplacement du soigneur vers un blessé.</summary>
        public bool IsSkillMoveInProgress => pendingSkillMoveMovement != null;

        /// <summary>Alliés qu'on peut choisir (Soins, Coordination, Bouclier personnel), vide hors choix.</summary>
        public IReadOnlyList<Unit> Candidates => candidates;

        /// <summary>
        /// Vrai pendant un choix : zone de l'Assaut éclair, choix d'un allié, visée d'une compétence (suppression, Tir ajusté,
        /// Analyse tactique, tir de l'Assaut éclair). C'est alors le bouton de la compétence qui devient « ANNULER ».
        /// </summary>
        public bool IsChoosing => User != null || IsSkillAiming;

        private bool IsSkillAiming => targeting != null && targeting.IsAiming && targeting.Purpose != AimPurpose.Shot;

        /// <summary>Numéro du tour en cours (1 sans gestionnaire des tours).</summary>
        public int CurrentTurn => turnManager != null ? turnManager.TurnNumber : 1;

        /// <summary>Compétences du soldat sélectionné (null s'il n'en a aucune).</summary>
        public UnitSkills SelectedUnitSkills
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return unit != null && unit.TryGetComponent(out UnitSkills skills) && skills.HasAnySkill ? skills : null;
            }
        }

        /// <summary>Vrai si le soldat sélectionné peut utiliser la compétence de sa classe maintenant.</summary>
        public bool CanUseSkill => CanUseSkillAt(UnitSkills.ClassSlot);

        /// <summary>Vrai si le soldat sélectionné peut utiliser la compétence de cet emplacement maintenant.</summary>
        public bool CanUseSkillAt(int slot)
        {
            Unit unit = selection != null ? selection.SelectedUnit : null;
            UnitSkills skills = SelectedUnitSkills;
            SkillData skill = skills != null ? skills.GetSkill(slot) : null;
            if (skill == null || IsChoosing || pendingAssaultUnit != null
                || (turnManager != null && !turnManager.IsPlayerTurn)
                || modeState.Current != TacticalMode.Move
                || unit.Team != UnitTeam.Player || !unit.IsPlacedOnGrid || unit.IsCarrying
                || !skills.IsReady(slot, CurrentTurn) || IsAnySquadMemberMoving())
            {
                return false;
            }

            int cost = GetActionCost(unit, skill);
            if (cost > 0 && !(unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(cost)))
            {
                return false;
            }

            switch (skill.Kind)
            {
                case SkillKind.AssaultMove:
                    return moveController != null && unit.GetComponent<UnitMovement>() != null && HasWeaponAndAmmo(unit)
                        && UnitSuppression.GetPenalty(unit) <= 0 // sous suppression, il ne peut pas se déplacer (étape 42)
                        && ShotController.GetShotCost(unit) <= 1; // un fusil de précision ne tire pas en courant (étape 132)
                case SkillKind.Suppression:
                case SkillKind.AimedShot:
                    return HasWeaponAndAmmo(unit);
                case SkillKind.Mark:
                case SkillKind.AncientWave:
                    return unit.TryGetComponent(out Combatant combatant) && combatant.Weapon != null;
                case SkillKind.Heal:
                    CollectCandidates(unit, skill, scratchCandidates);
                    return scratchCandidates.Count > 0 || (CanAffordHealMove(unit, skill) && HasWoundedAlly());
                case SkillKind.Meditation:
                case SkillKind.Rally:
                    return true;
                case SkillKind.SecondWind:
                    // Utile seulement s'il lui manque au moins un point après avoir payé la compétence.
                    return unit.TryGetComponent(out UnitActionPoints own) && own.Current - skill.ActionPointCost < own.Max;
                default:
                    // Coordination, Bouclier personnel : un allié possible ; Soins d'urgence : un blessé à portée.
                    CollectCandidates(unit, skill, scratchCandidates);
                    return scratchCandidates.Count > 0;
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

        /// <summary>Commence la compétence de la classe du soldat sélectionné. Retourne false si c'est impossible.</summary>
        public bool TryStartSkill()
        {
            return TryStartSkill(UnitSkills.ClassSlot);
        }

        /// <summary>Commence la compétence d'un emplacement du soldat sélectionné. Retourne false si c'est impossible.</summary>
        public bool TryStartSkill(int slot)
        {
            if (!CanUseSkillAt(slot))
            {
                return false;
            }

            Unit unit = selection.SelectedUnit;
            UnitSkills skills = unit.GetComponent<UnitSkills>();
            SkillData skill = skills.GetSkill(slot);
            switch (skill.Kind)
            {
                case SkillKind.Suppression:
                    // Le choix de la cible passe par le mode visée ; l'effet est appliqué à la confirmation.
                    return StartSkillAiming(AimPurpose.Suppression, skills, slot, 0);

                case SkillKind.AimedShot:
                    return StartSkillAiming(AimPurpose.AimedShot, skills, slot, skill.SecondaryPower);

                case SkillKind.Mark:
                    return StartSkillAiming(AimPurpose.Mark, skills, slot, skill.SecondaryPower);

                case SkillKind.AncientWave:
                    return StartSkillAiming(AimPurpose.AncientWave, skills, slot, 0, skills.GetRange(slot));

                case SkillKind.FieldTriage:
                case SkillKind.Meditation:
                case SkillKind.Rally:
                case SkillKind.SecondWind:
                    ApplyInstantSkill(unit, skills, slot);
                    return true;

                case SkillKind.AssaultMove:
                    BeginChoice(unit, skill, slot);
                    modeState.SetMode(TacticalMode.AssaultMove);
                    break;

                default:
                    BeginChoice(unit, skill, slot);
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
            if (IsSkillAiming)
            {
                targeting.CancelAiming();
            }
            aimingSlot = -1;
            EndChoice();
        }

        /// <summary>
        /// Remplit results (vidée d'abord) avec les alliés concernés par une compétence de soutien :
        /// Soins : soldat blessé (ou à terre, étape 33) sur la case du soigneur ou l'une des 8 cases autour ;
        /// Coordination : autre soldat en vue, à portée, à qui il manque au moins 1 point, ni en vigilance ni à l'abri ;
        /// Bouclier personnel : le soldat lui-même ou un allié en vue à portée ;
        /// Soins d'urgence : soldat blessé à portée (le soigneur compris) ;
        /// Cri de guerre : soldat à portée (le soldat compris) ;
        /// Bouclier des Anciens : lui-même ou un allié en vue à portée, sans bouclier au moins aussi fort ;
        /// Guérison des Anciens : lui-même ou un allié en vue à portée, blessé ou à terre.
        /// La portée tient compte des compétences de l'arbre du soldat.
        /// </summary>
        public void CollectCandidates(Unit user, SkillData skill, List<Unit> results)
        {
            results.Clear();
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (user == null || skill == null || grid == null)
            {
                return;
            }
            float range = skill.RangeInCells;
            int power = skill.Power;
            if (user.TryGetComponent(out UnitSkills userSkills))
            {
                int slot = userSkills.FindSlot(skill);
                if (slot >= 0)
                {
                    range = userSkills.GetRange(slot);
                    power = userSkills.GetPower(slot);
                }
            }

            IReadOnlyList<Unit> squad = selection.Units;
            for (int i = 0; i < squad.Count; i++)
            {
                Unit ally = squad[i];
                if (ally != null && ally.IsVehicle && skill.Kind != SkillKind.Shield && skill.Kind != SkillKind.AncientShield)
                {
                    continue; // étape 106 : une machine ne se soigne pas et n'écoute pas les ordres ; un bouclier la protège
                }
                if (skill.Kind == SkillKind.Heal && IsRescuable(ally))
                {
                    // Soldat à terre : Soins le relève.
                    if (SkillRules.IsHealNeighbor(user.GridPosition, ally.GridPosition))
                    {
                        results.Add(ally);
                    }
                    continue;
                }
                if (skill.Kind == SkillKind.AncientHealing && IsRescuable(ally))
                {
                    // Soldat à terre : la Guérison des Anciens le relève à distance.
                    if (TargetFinder.CanSee(grid, user, ally, range, sightBlockingLayers))
                    {
                        results.Add(ally);
                    }
                    continue;
                }
                if (!TargetFinder.IsInPlay(ally))
                {
                    continue;
                }

                switch (skill.Kind)
                {
                    case SkillKind.Heal:
                        if (SkillRules.IsHealNeighbor(user.GridPosition, ally.GridPosition)
                            && ally.TryGetComponent(out Health health) && health.IsWounded)
                        {
                            results.Add(ally);
                        }
                        break;
                    case SkillKind.Coordination:
                        if (ally != user
                            && ally.TryGetComponent(out UnitActionPoints points)
                            && SkillRules.CanReceiveCoordination(points.Current, points.Max, IsOnOverwatch(ally), IsHunkered(ally))
                            && TargetFinder.CanSee(grid, user, ally, range, sightBlockingLayers))
                        {
                            results.Add(ally);
                        }
                        break;
                    case SkillKind.Shield:
                        if (ally == user || TargetFinder.CanSee(grid, user, ally, range, sightBlockingLayers))
                        {
                            results.Add(ally);
                        }
                        break;
                    case SkillKind.AncientShield:
                        if ((ally == user || TargetFinder.CanSee(grid, user, ally, range, sightBlockingLayers))
                            && !(ally.TryGetComponent(out UnitEnergyShield shield) && shield.Current >= power))
                        {
                            results.Add(ally);
                        }
                        break;
                    case SkillKind.AncientHealing:
                        if ((ally == user || TargetFinder.CanSee(grid, user, ally, range, sightBlockingLayers))
                            && ally.TryGetComponent(out Health hurt) && hurt.IsWounded)
                        {
                            results.Add(ally);
                        }
                        break;
                    case SkillKind.FieldTriage:
                        if (SkillRules.IsWithinArea(user.GridPosition, ally.GridPosition, range)
                            && ally.TryGetComponent(out Health wounded) && wounded.IsWounded)
                        {
                            results.Add(ally);
                        }
                        break;
                    case SkillKind.Rally:
                        if (SkillRules.IsWithinArea(user.GridPosition, ally.GridPosition, range))
                        {
                            results.Add(ally);
                        }
                        break;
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
            targeting.SkillTargetConfirmed += OnSkillTargetConfirmed;
            targeting.ShotConfirmed += OnShotConfirmed;
            targeting.AimEnded += OnAimEnded;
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
            targeting.SkillTargetConfirmed -= OnSkillTargetConfirmed;
            targeting.ShotConfirmed -= OnShotConfirmed;
            targeting.AimEnded -= OnAimEnded;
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

            if (HandleSkillKey(skillAction, UnitSkills.ClassSlot) || HandleSkillKey(specialSkillAction, UnitSkills.SpecialSlot)
                || HandleSkillKey(ancientSkillAction, UnitSkills.AncientSlot))
            {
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

        /// <summary>Touche d'une compétence : annule le choix en cours, sinon commence la compétence. Vrai si la touche a servi.</summary>
        private bool HandleSkillKey(InputAction action, int slot)
        {
            if (action == null || !action.WasPressedThisFrame())
            {
                return false;
            }
            if (IsChoosing)
            {
                CancelSkill();
            }
            else if (!TryStartSkill(slot) && SelectedUnitSkills != null && SelectedUnitSkills.GetSkill(slot) != null)
            {
                Debug.Log(LogPrefix + $"{SelectedUnitSkills.GetSkill(slot).DisplayName} est indisponible pour le moment.", this);
            }
            return true;
        }

        private bool StartSkillAiming(AimPurpose purpose, UnitSkills skills, int slot, int secondary, float range = 0f)
        {
            aimingSlot = slot;
            if (targeting.TryStartSkillAiming(purpose, skills.GetSkill(slot), skills.GetPower(slot), secondary, range))
            {
                return true;
            }
            aimingSlot = -1;
            return false;
        }

        private void BeginChoice(Unit unit, SkillData skill, int slot)
        {
            User = unit;
            ChoosingSkill = skill;
            userSlot = slot;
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
            userSlot = -1;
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

        private void OnAimEnded()
        {
            aimingSlot = -1;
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
            int slot = userSlot;
            if (unit == null || unit != User || skill == null || skill.Kind != SkillKind.AssaultMove)
            {
                return;
            }

            PaySkill(unit, skill, slot);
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
            if (!TargetFinder.IsInPlay(unit) || UnitStun.IsStunned(unit))
            {
                return; // à terre ou assommé en chemin par un tir de réaction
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

        /// <summary>Emplacement de la compétence qui a ouvert la visée (en secours, le premier emplacement du type attendu).</summary>
        private int ResolveAimingSlot(UnitSkills skills, SkillKind kind)
        {
            if (aimingSlot >= 0 && skills.GetSkill(aimingSlot) != null && skills.GetSkill(aimingSlot).Kind == kind)
            {
                return aimingSlot;
            }
            for (int slot = 0; slot < UnitSkills.SlotCount; slot++)
            {
                SkillData skill = skills.GetSkill(slot);
                if (skill != null && skill.Kind == kind)
                {
                    return slot;
                }
            }
            return -1;
        }

        /// <summary>Tir de suppression, Analyse tactique ou Onde de force confirmés sur une cible.</summary>
        private void OnSkillTargetConfirmed(Unit shooter, Unit target, AimPurpose purpose)
        {
            if (shooter == null || target == null || !shooter.TryGetComponent(out UnitSkills skills))
            {
                return;
            }
            SkillKind kind = purpose == AimPurpose.Mark ? SkillKind.Mark
                : purpose == AimPurpose.AncientWave ? SkillKind.AncientWave : SkillKind.Suppression;
            int slot = ResolveAimingSlot(skills, kind);
            if (slot < 0 || !skills.IsReady(slot, CurrentTurn))
            {
                return;
            }
            SkillData skill = skills.GetSkill(slot);
            int power = skills.GetPower(slot);

            if (kind == SkillKind.Mark)
            {
                PaySkill(shooter, skill, slot);
                UnitBuffs.GetOrAdd(target).Apply(BuffType.Marked, power, skill.SecondaryPower, skill.DurationTurns, skill.DisplayName);
                Debug.Log(LogPrefix + $"{shooter.DisplayName} analyse {target.DisplayName} : +{power} % pour toucher contre lui.", this);
                SkillUsed?.Invoke(shooter, target, skill, power);
                return;
            }

            if (kind == SkillKind.AncientWave)
            {
                PaySkill(shooter, skill, slot);
                SkillUsed?.Invoke(shooter, target, skill, StrikeWithWave(shooter, target, power));
                return;
            }

            if (!target.TryGetComponent(out UnitSuppression suppression))
            {
                Debug.LogWarning(LogPrefix + $"{target.DisplayName} ne peut pas être mis sous suppression (composant UnitSuppression absent).", target);
                return;
            }
            PaySkill(shooter, skill, slot);
            suppression.Apply(power, shooter);
            Debug.Log(LogPrefix + $"{shooter.DisplayName} met {target.DisplayName} sous suppression (−{power} % pour toucher).", this);
            SkillUsed?.Invoke(shooter, target, skill, power);
        }

        /// <summary>
        /// Onde de force (étape 91) : elle traverse la couverture et l'armure, et assomme. Un bouclier levé l'encaisse et empêche
        /// d'assommer ; un super-soldat reste debout. Retourne les points de vie retirés.
        /// </summary>
        private int StrikeWithWave(Unit user, Unit target, int damage)
        {
            // Avant les dégâts : c'est le bouclier encore levé qui protège.
            StunOutcome outcome = StunRules.Resolve(true, true, UnitEnergyShield.IsUp(target), false, UnitStun.IsImmune(target));
            bool stunned = outcome == StunOutcome.Stunned && target.TryGetComponent(out UnitStun stun) && stun.TryStun();
            ArmorHit hit = DamageRules.ApplyDamage(target, damage, false, true, user);
            Debug.Log(LogPrefix + $"{user.DisplayName} projette une onde de force sur {target.DisplayName} : {hit.HealthDamage} dégât(s)"
                + (stunned ? ", assommé." : "."), this);
            return hit.HealthDamage;
        }

        /// <summary>Tir ajusté : le tir part (ShotController, sans dépenser de point) ; la compétence est payée ici.</summary>
        private void OnShotConfirmed(ShotPrediction prediction)
        {
            if (targeting.Purpose != AimPurpose.AimedShot || prediction == null || prediction.Shooter == null
                || !prediction.Shooter.TryGetComponent(out UnitSkills skills))
            {
                return;
            }
            int slot = ResolveAimingSlot(skills, SkillKind.AimedShot);
            if (slot < 0)
            {
                return;
            }
            SkillData skill = skills.GetSkill(slot);
            PaySkill(prediction.Shooter, skill, slot);
            Debug.Log(LogPrefix + $"{prediction.Shooter.DisplayName} : {skill.DisplayName} sur {prediction.Target.DisplayName}.", this);
            SkillUsed?.Invoke(prediction.Shooter, prediction.Target, skill, 0);
        }

        /// <summary>Compétences à effet immédiat : Soins d'urgence, Kel'no'reem, Cri de guerre, Second souffle.</summary>
        private void ApplyInstantSkill(Unit user, UnitSkills skills, int slot)
        {
            SkillData skill = skills.GetSkill(slot);
            int power = skills.GetPower(slot);
            int effect = 0;
            switch (skill.Kind)
            {
                case SkillKind.FieldTriage:
                    CollectCandidates(user, skill, scratchCandidates);
                    for (int i = 0; i < scratchCandidates.Count; i++)
                    {
                        if (scratchCandidates[i].TryGetComponent(out Health health) && health.Heal(power) > 0)
                        {
                            effect++;
                        }
                    }
                    Debug.Log(LogPrefix + $"{user.DisplayName} : {skill.DisplayName}, {effect} soldat(s) soigné(s) de {power} points.", this);
                    break;
                case SkillKind.Meditation:
                    effect = user.TryGetComponent(out Health own) ? own.Heal(power) : 0;
                    UnitBuffs.GetOrAdd(user).Apply(BuffType.Defense, skill.SecondaryPower, 0, skill.DurationTurns, skill.DisplayName);
                    Debug.Log(LogPrefix + $"{user.DisplayName} : {skill.DisplayName}, +{effect} points de vie et +{skill.SecondaryPower} de défense.", this);
                    break;
                case SkillKind.Rally:
                    CollectCandidates(user, skill, scratchCandidates);
                    for (int i = 0; i < scratchCandidates.Count; i++)
                    {
                        UnitBuffs.GetOrAdd(scratchCandidates[i]).Apply(BuffType.Aim, power, 0, skill.DurationTurns, skill.DisplayName);
                    }
                    effect = scratchCandidates.Count;
                    Debug.Log(LogPrefix + $"{user.DisplayName} : {skill.DisplayName}, +{power} % pour toucher à {effect} soldat(s).", this);
                    break;
            }

            PaySkill(user, skill, slot);
            if (skill.Kind == SkillKind.SecondWind && user.TryGetComponent(out UnitActionPoints points))
            {
                // Les points sont rendus après le paiement : le maximum n'est jamais dépassé.
                effect = points.Restore(power);
                Debug.Log(LogPrefix + $"{user.DisplayName} : {skill.DisplayName}, +{effect} point(s) d'action.", this);
            }
            bool targetsSelf = skill.Kind == SkillKind.Meditation || skill.Kind == SkillKind.SecondWind;
            SkillUsed?.Invoke(user, targetsSelf ? user : null, skill, effect);
        }

        /// <summary>Soins, Coordination ou Bouclier personnel : clic gauche sur un allié entouré en vert.</summary>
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

            ApplyToAlly(hit.collider.GetComponentInParent<Unit>());
        }

        /// <summary>Applique la compétence en cours de choix à un allié possible. Faux, sans rien dépenser, si ce n'en est pas un.</summary>
        internal bool ApplyToAlly(Unit clicked)
        {
            if (User == null || clicked == null || !candidates.Contains(clicked))
            {
                return false;
            }

            Unit user = User;
            SkillData skill = ChoosingSkill;
            int slot = userSlot;
            UnitSkills skills = user.GetComponent<UnitSkills>();
            int power = skills != null && slot >= 0 ? skills.GetPower(slot) : skill.Power;
            int effect = 0;
            bool heals = skill.Kind == SkillKind.Heal || skill.Kind == SkillKind.AncientHealing;
            if (heals && clicked.TryGetComponent(out UnitDowned downed) && downed.CanBeRescued)
            {
                // Soldat à terre : il se relève avec les points de la compétence.
                effect = downed.Rescue(power, user) ? clicked.GetComponent<Health>().Current : 0;
                Debug.Log(LogPrefix + $"{user.DisplayName} relève {clicked.DisplayName} : {effect} point(s) de vie.", this);
            }
            else if (heals && clicked.TryGetComponent(out Health health))
            {
                effect = health.Heal(power);
                Debug.Log(LogPrefix + $"{user.DisplayName} soigne {clicked.DisplayName} : +{effect} points de vie.", this);
            }
            else if (skill.Kind == SkillKind.Coordination && clicked.TryGetComponent(out UnitActionPoints points))
            {
                effect = points.Restore(power);
                Debug.Log(LogPrefix + $"{user.DisplayName} coordonne {clicked.DisplayName} : +{effect} point d'action.", this);
            }
            else if (skill.Kind == SkillKind.Shield)
            {
                UnitBuffs.GetOrAdd(clicked).Apply(BuffType.Defense, power, 0, skill.DurationTurns, skill.DisplayName);
                effect = power;
                Debug.Log(LogPrefix + $"{user.DisplayName} protège {clicked.DisplayName} : +{power} de défense.", this);
            }

            else if (skill.Kind == SkillKind.AncientShield)
            {
                UnitEnergyShield.GetOrAdd(clicked).Charge(power);
                effect = power;
                Debug.Log(LogPrefix + $"{user.DisplayName} entoure {clicked.DisplayName} d'un bouclier : {power} point(s).", this);
            }

            PaySkill(user, skill, slot);
            EndChoice();
            SkillUsed?.Invoke(user, clicked, skill, effect);
            return true;
        }

        /// <summary>
        /// Coût de la compétence pour ce soldat : une compétence de tir ne coûte jamais moins qu'un tir de son arme (2 points au fusil de
        /// précision, étape 132).
        /// </summary>
        public static int GetActionCost(Unit unit, SkillData skill)
        {
            return skill.Kind == SkillKind.AimedShot || skill.Kind == SkillKind.Suppression
                ? Mathf.Max(skill.ActionPointCost, ShotController.GetShotCost(unit)) : skill.ActionPointCost;
        }

        /// <summary>Dépense le coût de la compétence et note son utilisation (début du repos).</summary>
        private void PaySkill(Unit user, SkillData skill, int slot)
        {
            int cost = GetActionCost(user, skill);
            if (cost > 0 && user.TryGetComponent(out UnitActionPoints points))
            {
                points.TrySpend(cost);
            }
            if (user.TryGetComponent(out UnitSkills skills))
            {
                skills.MarkUsed(slot >= 0 ? slot : Mathf.Max(0, skills.FindSlot(skill)), CurrentTurn);
            }
        }

        /// <summary>Soins : assez de points pour se déplacer (1) puis soigner (coût de la compétence).</summary>
        private static bool CanAffordHealMove(Unit unit, SkillData skill)
        {
            return unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(skill.ActionPointCost + 1)
                && unit.GetComponent<UnitMovement>() != null && UnitSuppression.GetPenalty(unit) <= 0;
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
            specialSkillAction = map.FindAction("Skill2");
            if (specialSkillAction == null)
            {
                Debug.LogWarning(LogPrefix + $"Action \"{ActionMapName}/Skill2\" introuvable : la touche 8 ne fonctionnera pas (le bouton reste utilisable).", this);
            }
            ancientSkillAction = map.FindAction("Ancient");
            if (ancientSkillAction == null)
            {
                Debug.LogWarning(LogPrefix + $"Action \"{ActionMapName}/Ancient\" introuvable : la touche F ne fonctionnera pas (le bouton reste utilisable).", this);
            }
            cancelAction = map.FindAction("Cancel", true);
            selectAction = map.FindAction("Select", true);
            moveOrderAction = map.FindAction("MoveOrder", true);
            pointerPositionAction = map.FindAction("PointerPosition", true);
            return true;
        }
    }
}
