using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Gère le soldat sélectionné. Placé sur l'objet "Squad", parent des soldats.
    /// - Clic gauche sur un soldat : il est sélectionné.
    /// - Tab : soldat suivant qui peut encore agir, dans l'ordre des enfants de Squad.
    /// - Clic dans le vide : la sélection est gardée.
    ///
    /// À chaque sélection, l'événement SelectionChanged prévient les scripts qui l'écoutent
    /// (cercle de sélection, caméra…). Ce script ne connaît pas ces scripts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitSelectionController : MonoBehaviour
    {
        private const string LogPrefix = "[UnitSelectionController] ";
        private const string ActionMapName = "Tactical";

        [Tooltip("Caméra utilisée pour savoir ce qui se trouve sous la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques des soldats cliquables.")]
        [SerializeField] private LayerMask unitLayers;
        [SerializeField, Min(1f)] private float maxClickDistance = 200f;
        [SerializeField] private bool selectFirstUnitOnStart = true;

        private readonly List<Unit> units = new List<Unit>();
        private InputAction selectAction;
        private InputAction nextUnitAction;
        private InputAction pointerPositionAction;
        private TacticalModeState modeState;

        /// <summary>
        /// Prévient qu'un soldat vient d'être sélectionné. Aussi déclenché quand on resélectionne
        /// le même soldat, pour que la caméra se recentre sur lui.
        /// </summary>
        public event Action<Unit> SelectionChanged;

        public Unit SelectedUnit { get; private set; }
        public IReadOnlyList<Unit> Units => units;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Camera cameraForPointer, LayerMask clickableUnitLayers)
        {
            pointerCamera = cameraForPointer;
            unitLayers = clickableUnitLayers;
        }

        /// <summary>Sélectionne un soldat de l'escouade.</summary>
        public void Select(Unit unit)
        {
            if (unit == null || !units.Contains(unit) || !IsSelectable(unit))
            {
                return;
            }

            SelectedUnit = unit;
            SelectionChanged?.Invoke(unit);
        }

        /// <summary>Sélectionne le soldat suivant encore en jeu (le premier si aucun n'est sélectionné).</summary>
        public void SelectNext()
        {
            if (units.Count == 0)
            {
                return;
            }

            int currentIndex = SelectedUnit != null ? units.IndexOf(SelectedUnit) : -1;
            // On parcourt l'escouade au plus une fois, en sautant les soldats éliminés.
            for (int step = 1; step <= units.Count; step++)
            {
                Unit candidate = units[(currentIndex + step) % units.Count];
                if (IsSelectable(candidate))
                {
                    Select(candidate);
                    return;
                }
            }
        }

        /// <summary>Soldat suivant qui a encore des points d'action (étape 104) ; si aucun n'en a, simplement le suivant.</summary>
        public void SelectNextReady()
        {
            int currentIndex = SelectedUnit != null ? units.IndexOf(SelectedUnit) : -1;
            for (int step = 1; step <= units.Count; step++)
            {
                Unit candidate = units[(currentIndex + step) % units.Count];
                if (IsSelectable(candidate) && candidate.TryGetComponent(out UnitActionPoints points) && points.Current > 0)
                {
                    Select(candidate);
                    return;
                }
            }
            SelectNext();
        }

        // Aussi vrai pendant l'image où le lancer (ou la compétence) vient d'être validé : le mode est déjà revenu au déplacement.
        private bool IsChoosingGrenadeTarget => modeState != null
            && (IsClickTargetMode(modeState.Current) || (modeState.ChangedThisFrame && IsClickTargetMode(modeState.Previous)));

        /// <summary>Modes où le clic gauche désigne une cible (case de la grenade, allié d'une compétence) au lieu de sélectionner.</summary>
        private static bool IsClickTargetMode(TacticalMode mode)
        {
            return mode == TacticalMode.Grenade || mode == TacticalMode.SkillTarget || mode == TacticalMode.AirSupport;
        }

        /// <summary>Un soldat éliminé (ou désactivé) ne peut plus être sélectionné.</summary>
        private static bool IsSelectable(Unit unit)
        {
            return unit != null && unit.isActiveAndEnabled && !unit.IsEliminated && !unit.IsDowned && !unit.IsCaptive
                && !unit.IsControlled && !unit.IsEvacuated;
        }

        private void Awake()
        {
            GetComponentsInChildren(false, units);
            modeState = GetComponent<TacticalModeState>(); // facultatif
            if (units.Count == 0)
            {
                Debug.LogWarning(LogPrefix + "Aucun soldat (composant Unit) en enfant de " + name + ".", this);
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
            // Carte partagée (actions du projet) : activée ici, jamais désactivée par ce script.
            selectAction?.actionMap.Enable();

            foreach (Unit unit in units)
            {
                unit.Eliminated += OnUnitEliminated;
                unit.DownedChanged += OnUnitDownedChanged;
                unit.CaptivityChanged += OnUnitCaptivityChanged;
                unit.Evacuated += OnUnitEliminated; // parti par la porte : la sélection passe au suivant
            }
        }

        private void OnDisable()
        {
            foreach (Unit unit in units)
            {
                if (unit != null)
                {
                    unit.Eliminated -= OnUnitEliminated;
                    unit.DownedChanged -= OnUnitDownedChanged;
                    unit.CaptivityChanged -= OnUnitCaptivityChanged;
                    unit.Evacuated -= OnUnitEliminated;
                }
            }
        }

        /// <summary>Si le soldat sélectionné est éliminé, la sélection passe au soldat suivant encore en jeu.</summary>
        private void OnUnitEliminated(Unit unit)
        {
            if (unit == SelectedUnit)
            {
                SelectNext();
            }
        }

        /// <summary>Un soldat à terre (étape 33) ne peut plus être sélectionné : la sélection passe au suivant.</summary>
        private void OnUnitDownedChanged(Unit unit)
        {
            if (unit.IsDowned && unit == SelectedUnit)
            {
                SelectNext();
            }
        }

        /// <summary>Un soldat pris par le Nish'ta (étape 119) n'obéit plus : la sélection passe au suivant.</summary>
        private void OnUnitCaptivityChanged(Unit unit)
        {
            if (unit.IsControlled && unit == SelectedUnit)
            {
                SelectNext();
            }
        }

        private void Start()
        {
            if (selectFirstUnitOnStart && units.Count > 0)
            {
                Select(units[0]);
            }
        }

        private void Update()
        {
            if (nextUnitAction.WasPressedThisFrame())
            {
                SelectNextReady();
            }

            // En visée de grenade, le clic gauche lance la grenade : il ne sélectionne pas le soldat visé.
            // Un clic sur l'interface (ex. bouton "Fin de tour") ne doit pas sélectionner le soldat situé "derrière".
            if (selectAction.WasPressedThisFrame() && !UiPointerGuard.IsPointerOverUi() && !IsChoosingGrenadeTarget)
            {
                TrySelectUnderPointer();
            }
        }

        /// <summary>Lance un rayon depuis la caméra à travers la souris ; s'il touche un soldat, il est sélectionné.</summary>
        private void TrySelectUnderPointer()
        {
            if (pointerCamera == null)
            {
                return;
            }

            Ray ray = pointerCamera.ScreenPointToRay(pointerPositionAction.ReadValue<Vector2>());
            if (!Physics.Raycast(ray, out RaycastHit hit, maxClickDistance, unitLayers, QueryTriggerInteraction.Ignore))
            {
                return; // clic dans le vide : la sélection est gardée
            }

            // Le collider est sur un enfant du soldat : on remonte jusqu'au composant Unit.
            Unit clickedUnit = hit.collider.GetComponentInParent<Unit>();
            if (clickedUnit != null)
            {
                Select(clickedUnit);
            }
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

            selectAction = map.FindAction("Select", true);
            nextUnitAction = map.FindAction("NextUnit", true);
            pointerPositionAction = map.FindAction("PointerPosition", true);
            return true;
        }
    }
}
