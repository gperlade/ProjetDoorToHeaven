using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Interface du combat, placée sur le Canvas "TacticalHud".
    /// - Haut, au centre : numéro du tour.
    /// - Bas, à gauche : nom du soldat sélectionné (dans sa couleur), ses points d'action, ses munitions et la mention « VIGILANCE » ou « À L'ABRI ».
    /// - Bas, à droite : bouton "Fin de tour", aussi déclenché par la touche Entrée.
    /// - Centre, en haut : bandeau "TOUR ENNEMI", visible seulement pendant la phase ennemie.
    ///
    /// Les textes ne sont mis à jour que lorsque quelque chose change (sélection, points, tour),
    /// pas à chaque image. Le bouton est grisé tant que la fin du tour est impossible (soldat en mouvement).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TacticalHud : MonoBehaviour
    {
        private const string LogPrefix = "[TacticalHud] ";
        private const string ActionMapName = "Tactical";
        private const string CarryingMention = "   <size=24><color=#FFD060>PORTEUR</color></size>";
        private const string SuppressedMention = "   <size=24><color=#FF8060>SUPPRESSION</color></size>";
        private const string OverwatchMention = "   <size=24><color=#7CFFA0>VIGILANCE</color></size>";
        private const string HunkerMention = "   <size=24><color=#8FC8FF>À L'ABRI</color></size>";
        private const string BondMention = "   <size=24><color=#8CFF8C>BINÔME</color></size>";
        private const string ShakenMention = "   <size=24><color=#CC99FF>SECOUÉ</color></size>";
        private const string EmptyMagazineWarning = "   <size=22><color=#FF7A5C>VIDE — rechargez ({Tactical/Reload})</color></size>";
        private const string EmptySidearmWarning = "   <size=22><color=#FF7A5C>VIDE — rangez-la ({Tactical/SwapWeapon})</color></size>";
        private const string ClassSeparator = " — ";
        public const string InfiniteAmmoText = "Munitions : ∞";

        [Header("Systèmes de jeu")]
        [Tooltip("Gestionnaire des tours. Si vide, celui de la scène est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Sélection des soldats. Si vide, celle de la scène est recherchée.")]
        [SerializeField] private UnitSelectionController selection;

        [Header("Éléments de l'interface")]
        [SerializeField] private Text turnLabel;
        [SerializeField] private Text unitNameLabel;
        [SerializeField] private Text actionPointsLabel;
        [SerializeField] private Text ammoLabel;
        [SerializeField] private Button endTurnButton;
        [SerializeField] private GameObject enemyPhaseBanner;

        private InputAction endTurnAction;
        private TacticalModeState modeState;
        private UnitActionPoints watchedPoints;
        private UnitOverwatch watchedOverwatch;
        private UnitSuppression watchedSuppression;
        private Unit watchedUnit;
        private UnitHunker watchedHunker;
        private UnitAmmo watchedAmmo;
        private UnitBond watchedBond;
        private bool bondShown;
        private UnitMorale watchedMorale;
        private bool shakenShown;
        private TurnFlowHud flow;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns, UnitSelectionController unitSelection,
            Text turnText, Text unitNameText, Text actionPointsText, Button endTurn, GameObject enemyBanner, Text ammoText = null)
        {
            turnManager = turns;
            selection = unitSelection;
            turnLabel = turnText;
            unitNameLabel = unitNameText;
            actionPointsLabel = actionPointsText;
            ammoLabel = ammoText;
            endTurnButton = endTurn;
            enemyPhaseBanner = enemyBanner;
        }

        private void Awake()
        {
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (selection == null)
            {
                selection = FindAnyObjectByType<UnitSelectionController>();
            }

            if (turnManager == null || selection == null)
            {
                Debug.LogError(LogPrefix + "TurnManager ou UnitSelectionController introuvable : l'interface est désactivée.", this);
                enabled = false;
                return;
            }

            // Mode tactique, sur le même objet que la sélection ("Squad"). Optionnel : sans lui, toujours en mode déplacement.
            modeState = selection.GetComponent<TacticalModeState>();
            ResolveInputActions();
        }

        private void OnEnable()
        {
            endTurnAction?.actionMap.Enable();
            turnManager.TurnStarted += OnTurnStarted;
            turnManager.PhaseChanged += OnPhaseChanged;
            selection.SelectionChanged += OnSelectionChanged;
            KeyBindings.Changed += RefreshAmmo; // « rechargez (4) »
            if (endTurnButton != null)
            {
                endTurnButton.onClick.AddListener(OnEndTurnButtonClicked);
            }

            RefreshTurn();
            OnPhaseChanged(turnManager.Phase);
            OnSelectionChanged(selection.SelectedUnit);
        }

        private void OnDisable()
        {
            turnManager.TurnStarted -= OnTurnStarted;
            turnManager.PhaseChanged -= OnPhaseChanged;
            selection.SelectionChanged -= OnSelectionChanged;
            KeyBindings.Changed -= RefreshAmmo;
            if (endTurnButton != null)
            {
                endTurnButton.onClick.RemoveListener(OnEndTurnButtonClicked);
            }
            WatchActionPoints(null);
            WatchOverwatch(null);
            WatchHunker(null);
            WatchSuppression(null);
            WatchCarry(null);
            WatchAmmo(null);
        }

        private void Start()
        {
            if (ammoLabel != null && endTurnButton != null && ammoLabel.transform.parent is RectTransform unitPanel)
            {
                SidearmHud.Create(unitPanel, endTurnButton, selection); // étape 82
                ActionCameraHud.Create(this); // étape 110
                MissionHints.Create(this, turnManager, selection, unitPanel); // étape 152
                flow = TurnFlowHud.Create(this, turnManager, selection, endTurnButton); // étape 104
                SkillHud skillHud = FindAnyObjectByType<SkillHud>();
                ActionBarFit.Create(skillHud != null ? skillHud.ActionBar : null, unitPanel, (RectTransform)endTurnButton.transform); // étape 91
            }
        }

        private void Update()
        {
            // En mode visée, Entrée confirme le tir : elle ne termine pas le tour.
            // Si le mode vient de changer (tir confirmé à l'instant), la touche a déjà servi.
            bool inMoveMode = modeState == null || (modeState.Current == TacticalMode.Move && !modeState.ChangedThisFrame);
            if (inMoveMode && endTurnAction != null && endTurnAction.WasPressedThisFrame())
            {
                RequestEndTurn();
            }

            // Binôme (étape 64) : la mention suit les déplacements des deux soldats. Secoué (étape 66) : début et fin de l'état.
            if ((watchedBond != null && watchedBond.IsActive != bondShown) || (watchedMorale != null && watchedMorale.IsActive != shakenShown))
            {
                RefreshUnitName(selection.SelectedUnit);
            }

            // Simple lecture d'un booléen : le bouton n'est modifié que si son état doit changer.
            bool canEndTurn = turnManager.CanEndTurn && (modeState == null || modeState.Current == TacticalMode.Move);
            if (endTurnButton != null && endTurnButton.interactable != canEndTurn)
            {
                endTurnButton.interactable = canEndTurn;
            }
        }

        private void RequestEndTurn()
        {
            if (flow != null)
            {
                flow.RequestEndTurn();
            }
            else
            {
                turnManager.EndTurn();
            }
        }

        private void OnEndTurnButtonClicked()
        {
            RequestEndTurn();

            // Après un clic, Unity garde le bouton "sélectionné" : la touche Entrée le déclencherait
            // alors une seconde fois (en plus de l'action EndTurn). On le désélectionne donc.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            RefreshTurn(); // « DÉPLOIEMENT » puis « TOUR 1 »
            if (enemyPhaseBanner != null)
            {
                enemyPhaseBanner.SetActive(phase == TurnPhase.Enemy);
            }
        }

        private void OnTurnStarted(int turnNumber)
        {
            RefreshTurn();
        }

        private void OnSelectionChanged(Unit unit)
        {
            WatchActionPoints(unit != null ? unit.GetComponent<UnitActionPoints>() : null);
            WatchOverwatch(unit != null ? unit.GetComponent<UnitOverwatch>() : null);
            WatchHunker(unit != null ? unit.GetComponent<UnitHunker>() : null);
            WatchSuppression(unit != null ? unit.GetComponent<UnitSuppression>() : null);
            WatchCarry(unit);
            WatchAmmo(unit != null ? unit.GetComponent<UnitAmmo>() : null);
            watchedBond = unit != null ? unit.GetComponent<UnitBond>() : null;
            watchedMorale = unit != null ? unit.GetComponent<UnitMorale>() : null;

            if (unitNameLabel != null)
            {
                RefreshUnitName(unit);
                Color nameColor = unit != null ? unit.Color : Color.white;
                nameColor.a = 1f;
                unitNameLabel.color = nameColor;
            }
            RefreshActionPoints();
            RefreshAmmo();
        }

        private void OnActionPointsChanged(UnitActionPoints points)
        {
            RefreshActionPoints();
        }

        private void OnOverwatchChanged(UnitOverwatch overwatch)
        {
            RefreshUnitName(selection.SelectedUnit);
        }

        private void OnHunkerChanged(UnitHunker hunker)
        {
            RefreshUnitName(selection.SelectedUnit);
        }

        private void OnAmmoChanged(UnitAmmo ammo)
        {
            RefreshAmmo();
        }

        /// <summary>Écoute les munitions du soldat sélectionné (et plus celles du précédent).</summary>
        private void WatchAmmo(UnitAmmo ammo)
        {
            if (watchedAmmo == ammo)
            {
                return;
            }
            if (watchedAmmo != null)
            {
                watchedAmmo.Changed -= OnAmmoChanged;
            }

            watchedAmmo = ammo;
            if (watchedAmmo != null)
            {
                watchedAmmo.Changed += OnAmmoChanged;
            }
        }

        /// <summary>Écoute l'abri du soldat sélectionné (et plus celui du précédent).</summary>
        private void WatchHunker(UnitHunker hunker)
        {
            if (watchedHunker == hunker)
            {
                return;
            }
            if (watchedHunker != null)
            {
                watchedHunker.Changed -= OnHunkerChanged;
            }

            watchedHunker = hunker;
            if (watchedHunker != null)
            {
                watchedHunker.Changed += OnHunkerChanged;
            }
        }

        /// <summary>Écoute la suppression subie par le soldat sélectionné (étape 42 : gardes d'élite).</summary>
        private void WatchSuppression(UnitSuppression suppression)
        {
            if (watchedSuppression == suppression)
            {
                return;
            }
            if (watchedSuppression != null)
            {
                watchedSuppression.Changed -= OnSuppressionChanged;
            }

            watchedSuppression = suppression;
            if (watchedSuppression != null)
            {
                watchedSuppression.Changed += OnSuppressionChanged;
            }
        }

        /// <summary>Écoute le soldat sélectionné : il prend ou pose un blessé (étape 45).</summary>
        private void WatchCarry(Unit unit)
        {
            if (watchedUnit == unit)
            {
                return;
            }
            if (watchedUnit != null)
            {
                watchedUnit.CarryChanged -= RefreshUnitName;
            }
            watchedUnit = unit;
            if (watchedUnit != null)
            {
                watchedUnit.CarryChanged += RefreshUnitName;
            }
        }

        private void OnSuppressionChanged(UnitSuppression suppression)
        {
            RefreshUnitName(selection.SelectedUnit);
        }

        /// <summary>Écoute la vigilance du soldat sélectionné (et plus celle du précédent).</summary>
        private void WatchOverwatch(UnitOverwatch overwatch)
        {
            if (watchedOverwatch == overwatch)
            {
                return;
            }
            if (watchedOverwatch != null)
            {
                watchedOverwatch.Changed -= OnOverwatchChanged;
            }

            watchedOverwatch = overwatch;
            if (watchedOverwatch != null)
            {
                watchedOverwatch.Changed += OnOverwatchChanged;
            }
        }

        /// <summary>Écoute les points du soldat sélectionné (et plus ceux du précédent).</summary>
        private void WatchActionPoints(UnitActionPoints points)
        {
            if (watchedPoints == points)
            {
                return;
            }
            if (watchedPoints != null)
            {
                watchedPoints.Changed -= OnActionPointsChanged;
            }

            watchedPoints = points;
            if (watchedPoints != null)
            {
                watchedPoints.Changed += OnActionPointsChanged;
            }
        }

        private void RefreshTurn()
        {
            if (turnLabel != null)
            {
                turnLabel.text = turnManager.IsDeployment ? "DÉPLOIEMENT" : "TOUR " + turnManager.TurnNumber;
            }
        }

        /// <summary>Nom du soldat sélectionné et sa classe (« ALPHA — SOLDAT »), suivis de la mention « VIGILANCE » ou « À L'ABRI ».</summary>
        private void RefreshUnitName(Unit unit)
        {
            if (unitNameLabel == null)
            {
                return;
            }

            string unitName = unit != null ? UnitRank.GetRankedName(unit).ToUpperInvariant() : "—";
            if (unit != null && unit.TryGetComponent(out UnitClass unitClass) && !string.IsNullOrEmpty(unitClass.DisplayName))
            {
                unitName += FormatClassName(unitClass.DisplayName);
            }
            if (watchedOverwatch != null && watchedOverwatch.IsActive)
            {
                unitName += OverwatchMention;
            }
            else if (watchedHunker != null && watchedHunker.IsActive)
            {
                unitName += HunkerMention;
            }
            if (watchedSuppression != null && watchedSuppression.IsActive)
            {
                unitName += SuppressedMention;
            }
            if (unit != null && unit.IsCarrying)
            {
                unitName += CarryingMention;
            }
            shakenShown = watchedMorale != null && watchedMorale.IsActive;
            if (shakenShown)
            {
                unitName += ShakenMention;
            }
            bondShown = watchedBond != null && watchedBond.IsActive;
            if (bondShown)
            {
                unitName += BondMention;
            }
            unitNameLabel.text = unitName;
        }

        /// <summary>Partie « — SOLDAT » de la ligne du nom, en plus petit (public pour les tests).</summary>
        public static string FormatClassName(string className)
        {
            return string.IsNullOrEmpty(className) ? string.Empty : ClassSeparator + "<size=22>" + className.ToUpperInvariant() + "</size>";
        }

        private void RefreshActionPoints()
        {
            if (actionPointsLabel == null)
            {
                return;
            }

            actionPointsLabel.text = watchedPoints != null
                ? "Points d'action : " + watchedPoints.Current + "/" + watchedPoints.Max
                : "Points d'action : —";
        }

        /// <summary>« Munitions : 3/4 », avec un avertissement quand le chargeur est vide.</summary>
        private void RefreshAmmo()
        {
            if (ammoLabel == null)
            {
                return;
            }

            ammoLabel.text = FormatAmmo(watchedAmmo != null, watchedAmmo != null ? watchedAmmo.Current : 0, watchedAmmo != null ? watchedAmmo.Max : 0,
                watchedAmmo != null && watchedAmmo.IsInfinite, watchedAmmo == null || watchedAmmo.IsReloadable,
                watchedAmmo != null && watchedAmmo.TryGetComponent(out Combatant combatant) ? combatant.ShotCost : 1);
        }

        /// <summary>
        /// Texte de la ligne des munitions (public pour les tests). Munitions infinies : « Munitions : ∞ ». Une seconde arme ne se
        /// recharge pas (étape 82) : vide, elle se range. shotCost : points d'action d'un tir, écrits s'il en faut plus d'un (étape 132).
        /// </summary>
        public static string FormatAmmo(bool hasAmmoCounter, int current, int max, bool infinite = false, bool reloadable = true, int shotCost = 1)
        {
            if (!hasAmmoCounter)
            {
                return "Munitions : —";
            }
            if (infinite)
            {
                return InfiniteAmmoText;
            }
            string text = "Munitions : " + current + "/" + max;
            return current <= 0 ? text + ControlsCatalog.Format(reloadable ? EmptyMagazineWarning : EmptySidearmWarning)
                : shotCost > 1 ? text + $"   ·   {shotCost} points par tir" : text;
        }

        private void ResolveInputActions()
        {
            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            endTurnAction = map?.FindAction("EndTurn");
            if (endTurnAction == null)
            {
                Debug.LogWarning(LogPrefix + $"Action \"{ActionMapName}/EndTurn\" introuvable : la touche Entrée ne terminera pas le tour.", this);
            }
        }
    }
}
