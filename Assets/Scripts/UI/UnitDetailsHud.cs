using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre de détail d'un personnage (GameDesign, « Fenêtre de détail »), placée sur le Canvas "TacticalHud".
    /// F1 l'ouvre au milieu de l'écran pour : la cible choisie en visée, sinon le garde sélectionné, sinon le soldat
    /// sélectionné. Fenêtre bloquante : un voile couvre l'écran (aucun clic vers le jeu) et toutes les touches du jeu
    /// et de la caméra sont coupées, sauf Tab (soldat suivant : la fenêtre affiche alors sa fiche). F1 ou Échap la ferme.
    /// Elle s'ouvre pendant le tour du joueur et le déploiement, et se ferme si la phase change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitDetailsHud : MonoBehaviour
    {
        private const string LogPrefix = "[UnitDetailsHud] ";
        private const string ActionMapName = "Tactical";

        /// <summary>Cartes de touches coupées pendant que la fenêtre est ouverte.</summary>
        private static readonly string[] LockedMaps = { "Tactical", "Camera" };

        /// <summary>Seules actions qui restent actives : Tab, F1, Échap (fermeture) et la position de la souris.</summary>
        private static readonly string[] AllowedActions = { "NextUnit", "UnitDetails", "CloseDetails", "PointerPosition" };

        [Tooltip("Sélection des soldats. Si vide, elle est recherchée.")]
        [SerializeField] private UnitSelectionController selection;
        [Tooltip("Mode visée : sa cible est affichée en priorité. Si vide, il est recherché.")]
        [SerializeField] private TargetingController targeting;
        [Tooltip("Sélection des gardes. Si vide, elle est recherchée.")]
        [SerializeField] private EnemyInspectionController inspection;
        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Vision de l'escouade (distance de vue). Si vide, elle est recherchée.")]
        [SerializeField] private SquadVision squadVision;
        [Tooltip("Réglages de la vigilance (malus normal du tir de réaction). Si vide, les valeurs par défaut.")]
        [SerializeField] private OverwatchSettings overwatchSettings;
        [Tooltip("Racine de la fenêtre : voile plein écran et fenêtre centrée.")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text leftColumnLabel;
        [SerializeField] private Text rightColumnLabel;

        private readonly UnitDetailsSheet sheet = new UnitDetailsSheet();
        private readonly InputActionLock inputLock = new InputActionLock();
        private InputAction detailsAction;
        private InputAction closeAction;

        /// <summary>Vrai quand la fenêtre est ouverte.</summary>
        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Personnage affiché (null fenêtre fermée).</summary>
        public Unit ShownUnit { get; private set; }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitSelectionController unitSelection, TargetingController targetingController, EnemyInspectionController enemyInspection,
            TurnManager turns, SquadVision vision, OverwatchSettings overwatch, GameObject panelRoot, Text title, Text leftColumn, Text rightColumn)
        {
            selection = unitSelection;
            targeting = targetingController;
            inspection = enemyInspection;
            turnManager = turns;
            squadVision = vision;
            overwatchSettings = overwatch;
            panel = panelRoot;
            titleLabel = title;
            leftColumnLabel = leftColumn;
            rightColumnLabel = rightColumn;
        }

        /// <summary>Personnage à afficher (public pour les tests) : la cible en visée, sinon le garde sélectionné, sinon le soldat.</summary>
        public static Unit ChooseUnitToShow(Unit aimTarget, Unit inspectedEnemy, Unit selectedSoldier)
        {
            if (aimTarget != null)
            {
                return aimTarget;
            }
            return inspectedEnemy != null ? inspectedEnemy : selectedSoldier;
        }

        /// <summary>Vrai si la fenêtre peut être ouverte dans cette phase (public pour les tests) : tour du joueur ou déploiement.</summary>
        public static bool CanOpenDuring(TurnPhase phase)
        {
            return phase == TurnPhase.Player || phase == TurnPhase.Deployment;
        }

        /// <summary>Ouvre la fenêtre, ou la ferme si elle est ouverte.</summary>
        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        /// <summary>Ouvre la fenêtre pour le personnage choisi (voir ChooseUnitToShow).</summary>
        public void Open()
        {
            if (IsOpen || panel == null || (turnManager != null && !CanOpenDuring(turnManager.Phase)))
            {
                return;
            }

            Unit aimTarget = targeting != null && targeting.IsAiming ? targeting.CurrentTarget : null;
            Unit unit = ChooseUnitToShow(aimTarget, inspection != null ? inspection.InspectedEnemy : null,
                selection != null ? selection.SelectedUnit : null);
            if (unit == null)
            {
                return;
            }

            panel.SetActive(true);
            inputLock.Lock(InputSystem.actions, LockedMaps, AllowedActions);
            Show(unit);
        }

        /// <summary>Ferme la fenêtre et rend les touches du jeu.</summary>
        public void Close()
        {
            ShownUnit = null;
            inputLock.Unlock();
            if (panel != null && panel.activeSelf)
            {
                panel.SetActive(false);
            }
        }

        private void Show(Unit unit)
        {
            ShownUnit = unit;
            int turn = turnManager != null ? turnManager.TurnNumber : 1;
            float visionRange = squadVision != null ? squadVision.VisionRangeInCells : VisionRules.DefaultVisionRangeInCells;
            bool night = squadVision != null && squadVision.VisionFactor < 1f; // étape 40c : vue réduite la nuit
            sheet.Read(unit, turn, OverwatchSettings.OrDefault(overwatchSettings).ReactionShotPenalty, visionRange, night);

            if (titleLabel != null)
            {
                titleLabel.text = UnitDetailsFormatter.FormatTitle(sheet.UnitName, sheet.ClassName, sheet.IsEnemy);
            }
            if (leftColumnLabel != null)
            {
                leftColumnLabel.text = UnitDetailsFormatter.FormatLeftColumn(sheet);
            }
            if (rightColumnLabel != null)
            {
                // Étape 116 : le conseil allonge la fiche d'un chef ; le texte rapetisse plutôt que de déborder.
                rightColumnLabel.resizeTextMaxSize = rightColumnLabel.fontSize;
                rightColumnLabel.resizeTextMinSize = 14;
                rightColumnLabel.resizeTextForBestFit = true;
                rightColumnLabel.verticalOverflow = VerticalWrapMode.Truncate;
                rightColumnLabel.text = UnitDetailsFormatter.FormatRightColumn(sheet);
            }
        }

        private void Awake()
        {
            if (selection == null)
            {
                selection = FindAnyObjectByType<UnitSelectionController>();
            }
            if (targeting == null)
            {
                targeting = FindAnyObjectByType<TargetingController>();
            }
            if (inspection == null)
            {
                inspection = FindAnyObjectByType<EnemyInspectionController>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (squadVision == null)
            {
                squadVision = FindAnyObjectByType<SquadVision>();
            }
            if (panel != null)
            {
                panel.SetActive(false);
            }

            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            detailsAction = map != null ? map.FindAction("UnitDetails") : null;
            closeAction = map != null ? map.FindAction("CloseDetails") : null;
            if (detailsAction == null)
            {
                Debug.LogError(LogPrefix + $"Action \"{ActionMapName}/UnitDetails\" introuvable : la touche F1 ne fonctionnera pas.", this);
            }
            if (closeAction == null)
            {
                Debug.LogWarning(LogPrefix + $"Action \"{ActionMapName}/CloseDetails\" introuvable : seule F1 fermera la fenêtre.", this);
            }
        }

        private void OnEnable()
        {
            if (selection != null)
            {
                selection.SelectionChanged += OnSelectionChanged;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= OnSelectionChanged;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
            Close(); // ne jamais laisser les touches du jeu coupées
        }

        private void Update()
        {
            if (detailsAction != null && detailsAction.WasPressedThisFrame())
            {
                Toggle();
                return;
            }
            if (IsOpen && closeAction != null && closeAction.WasPressedThisFrame())
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                Close();
            }
        }

        /// <summary>Tab (ou toute autre sélection) pendant que la fenêtre est ouverte : fiche du nouveau soldat.</summary>
        private void OnSelectionChanged(Unit unit)
        {
            if (IsOpen && unit != null)
            {
                Show(unit);
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (IsOpen && !CanOpenDuring(phase))
            {
                Close();
            }
        }
    }
}
