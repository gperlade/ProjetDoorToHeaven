using System;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Mode visée, placé sur "Squad". Déroulé (GameDesign, section « Combat ») :
    /// 1. Touche 1 (ou bouton "Tirer") : mode visée. Les ennemis visibles et à portée deviennent des cibles.
    /// 2. Clic sur une cible : elle est choisie, la prévision du tir (ShotPrediction) est calculée.
    /// 3. Nouveau clic sur la cible, ou Entrée : tir confirmé (ShotConfirmed). Échap, clic droit ou touche 1 : annulation.
    /// Ciblage rapide : les cibles sont triées de la meilleure à la moins bonne chance de toucher ;
    /// les icônes (TargetIconsHud) et la touche W (NextTarget) choisissent une cible et tournent la caméra vers elle.
    ///
    /// Livraison 9b : la confirmation est seulement annoncée ; le tir lui-même arrive à la livraison 9c.
    /// Les affichages (marqueurs de cibles, panneau de visée) écoutent les événements de ce script.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class TargetingController : MonoBehaviour
    {
        private const string LogPrefix = "[TargetingController] ";
        private const string ActionMapName = "Tactical";

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Caméra utilisée pour savoir quel ennemi est sous la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques des personnages cliquables.")]
        [SerializeField] private LayerMask unitLayers;
        [Tooltip("Calques qui arrêtent la ligne de vue : relief et obstacles.")]
        [SerializeField] private LayerMask sightBlockingLayers;
        [SerializeField, Min(1f)] private float maxPointerDistance = 200f;
        [Tooltip("Caméra recentrée sur la cible choisie par une icône ou la touche W. Si vide, elle est recherchée.")]
        [SerializeField] private CameraController cameraController;

        private readonly List<Unit> enemies = new List<Unit>();
        private readonly List<Unit> visibleTargets = new List<Unit>();
        private readonly ShotPrediction prediction = new ShotPrediction();
        private readonly List<int> targetHitChances = new List<int>();
        private readonly ShotPrediction sortingPrediction = new ShotPrediction();

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private InputAction aimModeAction;
        private InputAction cancelAction;
        private InputAction confirmAction;
        private InputAction selectAction;
        private InputAction moveOrderAction;
        private InputAction pointerPositionAction;
        private InputAction nextTargetAction; // facultative : absente des anciennes actions

        /// <summary>Prévient que le mode visée commence (les cibles visibles sont prêtes).</summary>
        public event Action AimStarted;

        /// <summary>Prévient que le mode visée se termine (annulation ou tir confirmé).</summary>
        public event Action AimEnded;

        /// <summary>Prévient que la cible choisie a changé (Prediction est à jour).</summary>
        public event Action TargetChanged;

        /// <summary>Prévient qu'un tir est confirmé. Il est résolu par ShotController (tirage, dégâts).</summary>
        public event Action<ShotPrediction> ShotConfirmed;

        /// <summary>Prévient qu'un tir sur un fût ou un conteneur est confirmé (étape 87). Il est exécuté par ShotController.</summary>
        public event Action<Unit, ExplosiveCover> ExplosiveConfirmed;

        /// <summary>Prévient qu'un tir de suppression est confirmé (tireur, cible). L'effet est appliqué par SkillController.</summary>
        public event Action<Unit, Unit> SuppressionConfirmed;

        /// <summary>
        /// Prévient qu'une cible est confirmée pour une compétence sans tir (suppression, analyse tactique, onde de force) : tireur, cible, raison.
        /// L'effet est appliqué par SkillController.
        /// </summary>
        public event Action<Unit, Unit, AimPurpose> SkillTargetConfirmed;

        /// <summary>Compétence qui a ouvert la visée (null pour un tir normal ou sans compétence connue).</summary>
        public Skills.SkillData AimSkill { get; private set; }

        /// <summary>Puissance de cette compétence (malus de suppression, bonus de précision…), compétences de l'arbre comprises.</summary>
        public int AimSkillPower { get; private set; }

        /// <summary>Deuxième valeur de cette compétence (critique en plus).</summary>
        public int AimSkillSecondary { get; private set; }

        /// <summary>Portée propre à cette compétence (0 : celle de l'arme).</summary>
        private float skillRange;

        /// <summary>Tir sur les fûts et conteneurs explosifs (étape 87).</summary>
        public ExplosiveTargeting Explosives { get; private set; }

        public bool IsAiming { get; private set; }

        /// <summary>Raison de la visée en cours (tir normal, tir de l'Assaut éclair, tir de suppression).</summary>
        public AimPurpose Purpose { get; private set; } = AimPurpose.Shot;
        public Unit Shooter { get; private set; }
        public Unit CurrentTarget { get; private set; }

        /// <summary>Ennemis visibles et à portée du tireur (vide hors du mode visée).</summary>
        /// <remarks>Triés de la meilleure à la moins bonne chance de toucher.</remarks>
        public IReadOnlyList<Unit> VisibleTargets => visibleTargets;

        /// <summary>Chance de toucher de chaque cible de VisibleTargets (même ordre).</summary>
        public IReadOnlyList<int> TargetHitChances => targetHitChances;

        /// <summary>Prévision du tir sur la cible choisie, ou null si aucune cible n'est choisie.</summary>
        public ShotPrediction Prediction => CurrentTarget != null ? prediction : null;

        /// <summary>Portée des tirs du tireur, en cases : celle de son arme, sans dépasser sa vue (14 cases la nuit, étape 40c) ;
        /// 0 hors du mode visée.</summary>
        public float WeaponRange { get; private set; }

        /// <summary>Vrai si l'arme du tireur porte plus loin que sa vue (la nuit, dans le brouillard).</summary>
        public bool IsRangeLimitedBySight { get; private set; }

        /// <summary>
        /// Vrai si le soldat sélectionné peut passer en mode visée : tour du joueur, mode déplacement,
        /// de quoi payer un tir, une arme, au moins une munition, et aucun soldat en train de se déplacer.
        /// </summary>
        public bool CanStartAiming
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return !IsAiming
                    && (turnManager == null || turnManager.IsPlayerTurn)
                    && modeState.Current == TacticalMode.Move
                    && unit != null && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid && !unit.IsCarrying
                    && unit.TryGetComponent(out Combatant combatant) && combatant.Weapon != null
                    && unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(combatant.ShotCost)
                    && UnitAmmo.HasAmmo(unit)
                    && !IsAnySquadMemberMoving();
            }
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, TurnManager turns, Camera cameraForPointer, LayerMask clickableUnits, LayerMask sightBlockers)
        {
            gridManager = grid;
            turnManager = turns;
            pointerCamera = cameraForPointer;
            unitLayers = clickableUnits;
            sightBlockingLayers = sightBlockers;
        }

        /// <summary>Passe en mode visée avec le soldat sélectionné. Retourne false si c'est impossible.</summary>
        public bool TryStartAiming()
        {
            return CanStartAiming && StartAiming(AimPurpose.Shot);
        }

        /// <summary>
        /// Ouvre la visée pour une compétence (tir de l'Assaut éclair, tir de suppression) avec le soldat sélectionné.
        /// Les points d'action ne sont pas vérifiés ici : c'est la compétence qui les compte.
        /// </summary>
        public bool TryStartSkillAiming(AimPurpose purpose)
        {
            return TryStartSkillAiming(purpose, null, 0, 0);
        }

        /// <summary>
        /// Ouvre la visée pour une compétence connue : sa puissance et sa deuxième valeur sont affichées, et le Tir ajusté
        /// les ajoute à la prévision (précision, critique). L'Analyse tactique et l'Onde de force ne demandent pas de munition.
        /// range : portée propre à la compétence, en cases (0 : celle de l'arme).
        /// </summary>
        public bool TryStartSkillAiming(AimPurpose purpose, Skills.SkillData skill, int power, int secondary, float range = 0f)
        {
            Unit unit = selection != null ? selection.SelectedUnit : null;
            bool possible = !IsAiming && purpose != AimPurpose.Shot
                && (turnManager == null || turnManager.IsPlayerTurn)
                && unit != null && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid
                && unit.TryGetComponent(out Combatant combatant) && combatant.Weapon != null
                && (purpose == AimPurpose.Mark || purpose == AimPurpose.AncientWave || UnitAmmo.HasAmmo(unit))
                && !IsAnySquadMemberMoving();
            if (!possible)
            {
                return false;
            }
            AimSkill = skill;
            AimSkillPower = power;
            AimSkillSecondary = secondary;
            skillRange = range;
            if (purpose == AimPurpose.AimedShot)
            {
                string label = skill != null ? skill.DisplayName : "Tir ajusté";
                prediction.SetShotBonus(power, secondary, label);
                sortingPrediction.SetShotBonus(power, secondary, label);
            }
            if (StartAiming(purpose))
            {
                return true;
            }
            ClearSkillContext();
            return false;
        }

        private void ClearSkillContext()
        {
            AimSkill = null;
            AimSkillPower = 0;
            AimSkillSecondary = 0;
            skillRange = 0f;
            prediction.ClearShotBonus();
            sortingPrediction.ClearShotBonus();
        }

        private bool StartAiming(AimPurpose purpose)
        {
            if (gridManager == null || gridManager.Grid == null)
            {
                return false;
            }

            Purpose = purpose;
            Shooter = selection.SelectedUnit;
            Combatant combatant = Shooter.GetComponent<Combatant>();
            WeaponRange = skillRange > 0f ? Mathf.Min(skillRange, combatant.SightRangeInCells) : combatant.ShotRangeInCells;
            IsRangeLimitedBySight = skillRange > 0f ? combatant.SightRangeInCells < skillRange : combatant.IsShotRangeLimitedBySight;
            CurrentTarget = null;
            FindVisibleTargets(WeaponRange);
            if (purpose == AimPurpose.Shot)
            {
                Explosives.Begin(gridManager.Grid, Shooter, WeaponRange, sightBlockingLayers);
            }

            IsAiming = true;
            modeState.SetMode(TacticalMode.Aim);
            AimStarted?.Invoke();
            return true;
        }

        /// <summary>Quitte le mode visée sans tirer.</summary>
        public void CancelAiming()
        {
            StopAiming();
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();
            Explosives = TryGetComponent(out ExplosiveTargeting existing) ? existing : gameObject.AddComponent<ExplosiveTargeting>();

            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (pointerCamera == null)
            {
                pointerCamera = Camera.main;
            }
            if (cameraController == null)
            {
                cameraController = FindAnyObjectByType<CameraController>();
            }

            if (!ResolveInputActions())
            {
                enabled = false;
            }
        }

        private void OnEnable()
        {
            aimModeAction?.actionMap.Enable();
            selection.SelectionChanged += OnSelectionChanged;
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            selection.SelectionChanged -= OnSelectionChanged;
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
            StopAiming();
        }

        private void Start()
        {
            // Tous les personnages du camp ennemi présents dans la scène.
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Enemy)
                {
                    enemies.Add(unit);
                }
            }
        }

        private void Update()
        {
            if (!IsAiming)
            {
                if (aimModeAction.WasPressedThisFrame())
                {
                    if (!TryStartAiming() && selection.SelectedUnit != null && !UnitAmmo.HasAmmo(selection.SelectedUnit))
                    {
                        Debug.Log(LogPrefix + $"Chargeur vide — rechargez (4) : {selection.SelectedUnit.DisplayName} ne peut pas tirer.", this);
                    }
                }
                return;
            }

            bool pointerOverUi = UiPointerGuard.IsPointerOverUi();

            // La touche 1 n'annule que la visée d'un tir normal ; celle d'une compétence s'annule avec la touche 6 (SkillController).
            bool aimKeyCancels = aimModeAction.WasPressedThisFrame() && Purpose == AimPurpose.Shot;
            if (cancelAction.WasPressedThisFrame() || aimKeyCancels
                || (moveOrderAction.WasPressedThisFrame() && !pointerOverUi))
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                StopAiming();
                return;
            }

            if (nextTargetAction != null && nextTargetAction.WasPressedThisFrame())
            {
                SelectNextTarget();
            }

            if (selectAction.WasPressedThisFrame() && !pointerOverUi)
            {
                HandleClick();
            }
            // Si le mode vient de changer, la touche Entrée a déjà servi (par exemple à autre chose).
            else if (confirmAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
            {
                ConfirmShot();
            }
        }

        private void OnSelectionChanged(Unit unit)
        {
            // Changer de soldat (Tab, clic) annule la visée.
            StopAiming();
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            StopAiming();
        }

        /// <summary>Clic gauche : choisit une cible visible, ou tire si on reclique sur la cible déjà choisie.</summary>
        private void HandleClick()
        {
            if (pointerCamera == null)
            {
                return;
            }

            Ray ray = pointerCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>());
            if (!Physics.Raycast(ray, out RaycastHit hit, maxPointerDistance, unitLayers, QueryTriggerInteraction.Ignore))
            {
                ExplosiveCover cover = Explosives.Find(gridManager.Grid, ray, maxPointerDistance, sightBlockingLayers); // étape 87
                if (cover != null && cover == Explosives.Current)
                {
                    ConfirmShot();
                }
                else if (cover != null)
                {
                    SelectExplosive(cover);
                }
                return;
            }

            Unit clicked = hit.collider.GetComponentInParent<Unit>();
            if (clicked == null || !visibleTargets.Contains(clicked))
            {
                return; // pas une cible possible (allié, ennemi hors de vue ou hors de portée)
            }

            if (clicked == CurrentTarget)
            {
                ConfirmShot();
            }
            else
            {
                SetTarget(clicked, false);
            }
        }

/// <summary>
        /// Ciblage rapide (icône de cible) : choisit une cible visible et tourne la caméra vers elle.
        /// Le tir reste à confirmer (Entrée, bouton ou nouveau clic). Retourne false hors visée ou si l'unité n'est pas une cible.
        /// </summary>
        public bool SelectTarget(Unit target)
        {
            if (!IsAiming || target == null || !visibleTargets.Contains(target))
            {
                return false;
            }

            SetTarget(target, true);
            return true;
        }

        /// <summary>
        /// Touche W : passe à la cible suivante de la liste (triée par chance de toucher), en revenant au début après la dernière.
        /// Sans cible choisie, prend la meilleure.
        /// </summary>
        public void SelectNextTarget()
        {
            if (!IsAiming || visibleTargets.Count == 0)
            {
                return;
            }

            int index = GetNextTargetIndex(visibleTargets.IndexOf(CurrentTarget), visibleTargets.Count);
            SetTarget(visibleTargets[index], true);
        }

        /// <summary>Index de la cible suivante : 0 sans cible (currentIndex négatif), puis on boucle.</summary>
        public static int GetNextTargetIndex(int currentIndex, int count)
        {
            if (count <= 0)
            {
                return -1;
            }
            return currentIndex < 0 ? 0 : (currentIndex + 1) % count;
        }

        /// <summary>
        /// Trie deux listes parallèles de la meilleure à la moins bonne chance de toucher (tri par insertion, stable :
        /// à chance égale, l'ordre d'origine est gardé). Peu de cibles : aucun besoin d'un tri plus rapide, et aucune allocation.
        /// </summary>
        public static void SortByHitChance<T>(List<T> items, List<int> hitChances)
        {
            if (items == null || hitChances == null || items.Count != hitChances.Count)
            {
                return;
            }

            for (int i = 1; i < items.Count; i++)
            {
                T item = items[i];
                int chance = hitChances[i];
                int j = i - 1;
                while (j >= 0 && hitChances[j] < chance)
                {
                    items[j + 1] = items[j];
                    hitChances[j + 1] = hitChances[j];
                    j--;
                }
                items[j + 1] = item;
                hitChances[j + 1] = chance;
            }
        }

        /// <summary>
        /// Choisit un fût ou un conteneur explosif (étape 87) : l'explosion est prévue, le tir reste à confirmer.
        /// Faux hors de la visée d'un tir normal, ou s'il est hors de portée ou de vue.
        /// </summary>
        public bool SelectExplosive(ExplosiveCover cover)
        {
            if (!IsAiming || !Explosives.Select(gridManager.Grid, cover))
            {
                return false;
            }
            CurrentTarget = null;
            TargetChanged?.Invoke();
            return true;
        }

        private void SetTarget(Unit target, bool focusCamera)
        {
            Explosives.Clear();
            CurrentTarget = target;
            prediction.Compute(gridManager.Grid, Shooter, Shooter.GetComponent<Combatant>(), target);

            if (focusCamera && cameraController != null)
            {
                // Vue centrée entre le tireur et sa cible, orientée du tireur vers la cible.
                Vector3 shooterPosition = Shooter.transform.position;
                Vector3 targetPosition = target.transform.position;
                cameraController.FocusOn((shooterPosition + targetPosition) * 0.5f, targetPosition - shooterPosition);
            }

            TargetChanged?.Invoke();
        }

        internal void ConfirmForTests() => ConfirmShot();

        private void ConfirmShot()
        {
            if (Explosives.Current != null)
            {
                ExplosiveConfirmed?.Invoke(Shooter, Explosives.Current);
                StopAiming();
                return;
            }
            if (CurrentTarget == null)
            {
                return;
            }

            if (Purpose == AimPurpose.Suppression)
            {
                Debug.Log(LogPrefix + $"Tir de suppression confirmé : {Shooter.DisplayName} sur {CurrentTarget.DisplayName}.", this);
                SuppressionConfirmed?.Invoke(Shooter, CurrentTarget);
                SkillTargetConfirmed?.Invoke(Shooter, CurrentTarget, Purpose);
            }
            else if (Purpose == AimPurpose.Mark || Purpose == AimPurpose.AncientWave)
            {
                Debug.Log(LogPrefix + $"Cible confirmée : {Shooter.DisplayName} sur {CurrentTarget.DisplayName}.", this);
                SkillTargetConfirmed?.Invoke(Shooter, CurrentTarget, Purpose);
            }
            else
            {
                Debug.Log(LogPrefix + $"Tir confirmé : {Shooter.DisplayName} sur {CurrentTarget.DisplayName} "
                    + $"({prediction.HitChance} %, dégâts {prediction.MinDamage} à {prediction.MaxDamage}).", this);
                ShotConfirmed?.Invoke(prediction);
            }
            StopAiming();
        }

        private void StopAiming()
        {
            if (!IsAiming)
            {
                return;
            }

            IsAiming = false;
            CurrentTarget = null;
            Shooter = null;
            WeaponRange = 0f;
            IsRangeLimitedBySight = false;
            visibleTargets.Clear();
            targetHitChances.Clear();
            Explosives.End();
            modeState.SetMode(TacticalMode.Move);
            AimEnded?.Invoke();
            Purpose = AimPurpose.Shot;
            ClearSkillContext();
        }

        /// <summary>Remplit visibleTargets avec les ennemis en vie, à portée et en ligne de vue du tireur.</summary>
        private void FindVisibleTargets(float rangeInCells)
        {
            TargetFinder.FindVisibleTargets(gridManager.Grid, Shooter, enemies, rangeInCells, sightBlockingLayers, visibleTargets);
            visibleTargets.RemoveAll(IsHiddenFromPlayer); // étape 132 : une lunette porte plus loin que la vue de l'escouade, sans rien révéler

            // Chance de toucher de chaque cible, puis tri de la meilleure à la moins bonne (ciblage rapide).
            targetHitChances.Clear();
            Combatant shooterCombat = Shooter.GetComponent<Combatant>();
            for (int i = 0; i < visibleTargets.Count; i++)
            {
                sortingPrediction.Compute(gridManager.Grid, Shooter, shooterCombat, visibleTargets[i]);
                targetHitChances.Add(sortingPrediction.HitChance);
            }
            SortByHitChance(visibleTargets, targetHitChances);
        }

        /// <summary>
        /// Hors visée (étape 153) : tous les ennemis que voit l'escouade, et parmi eux ceux que ce soldat pourrait viser d'où il est.
        /// soldier null : seulement les premiers. Retourne la grille, dont l'appelant a besoin pour ses calculs.
        /// </summary>
        internal TacticalGrid CollectTargets(Unit soldier, List<Unit> seen, List<Unit> shootable)
        {
            seen.Clear();
            shootable.Clear();
            foreach (Unit enemy in enemies)
            {
                if (TargetFinder.IsExposed(enemy) && !enemy.IsHacked && UnitVisibility.IsVisibleToPlayer(enemy))
                {
                    seen.Add(enemy);
                }
            }
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid != null && soldier != null && soldier.IsPlacedOnGrid && soldier.TryGetComponent(out Combatant combatant) && combatant.Weapon != null)
            {
                TargetFinder.FindVisibleTargets(grid, soldier, seen, combatant.ShotRangeInCells, sightBlockingLayers, shootable);
            }
            return grid;
        }

        private static readonly System.Predicate<Unit> IsHiddenFromPlayer = target => !UnitVisibility.IsVisibleToPlayer(target);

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

            aimModeAction = map.FindAction("AimMode", true);
            cancelAction = map.FindAction("Cancel", true);
            confirmAction = map.FindAction("Confirm", true);
            selectAction = map.FindAction("Select", true);
            moveOrderAction = map.FindAction("MoveOrder", true);
            pointerPositionAction = map.FindAction("PointerPosition", true);
            nextTargetAction = map.FindAction("NextTarget", false);
            return true;
        }
    }
}
