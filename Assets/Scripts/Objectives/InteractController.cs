using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Action « Interagir » (étape 40d), placée sur "Squad" : touche 0 (ou bouton). Le soldat sélectionné agit sur ce qui est à côté de
    /// lui : prendre l'artefact, libérer le prisonnier, poser la charge, composer la porte, passer la porte, porter ou poser un soldat à terre,
    /// ouvrir une porte, capturer un ennemi assommé, sommer un ennemi de se rendre. Coûte 1 point d'action (sauf poser un blessé et ouvrir une porte).
    /// Les objets de la mission s'inscrivent au lancement (Register) ; ce script ne connaît pas leur détail.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class InteractController : MonoBehaviour
    {
        private const string LogPrefix = "[InteractController] ";
        private const string ActionMapName = "Tactical";

        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private readonly List<IMissionInteraction> interactions = new List<IMissionInteraction>();
        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private InputAction interactAction;

        /// <summary>Prévient qu'une interaction vient d'être faite (soldat, texte de l'action).</summary>
        public event Action<Unit, string> Interacted;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns)
        {
            turnManager = turns;
        }

        /// <summary>Ajoute une action possible (la plus prioritaire d'abord).</summary>
        public void Register(IMissionInteraction interaction)
        {
            if (interaction != null && !interactions.Contains(interaction))
            {
                interactions.Add(interaction);
                interactions.Sort((a, b) => a.Priority.CompareTo(b.Priority));
            }
        }

        /// <summary>Action proposée au soldat sélectionné là où il se trouve (null : rien à faire ici).</summary>
        public IMissionInteraction Available
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                if (!TargetFinder.IsInPlay(unit) || (turnManager != null && !turnManager.IsPlayerTurn))
                {
                    return null;
                }
                IMissionInteraction blocked = null;
                for (int i = 0; i < interactions.Count; i++)
                {
                    if ((unit.IsVehicle && !interactions[i].AllowsVehicle) || !interactions[i].CanInteract(unit))
                    {
                        continue;
                    }
                    if (!interactions[i].IsBlocked)
                    {
                        return interactions[i];
                    }
                    blocked ??= interactions[i];
                }
                return blocked;
            }
        }

        /// <summary>Vrai si l'action proposée peut être faite maintenant (mode déplacement, 1 point d'action, personne en mouvement).</summary>
        public bool CanInteract => CanDo(Available);

        private bool CanDo(IMissionInteraction interaction)
        {
            return interaction != null && !interaction.IsBlocked && modeState.Current == TacticalMode.Move
                && (interaction.ActionCost <= 0
                    || (selection.SelectedUnit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(interaction.ActionCost)))
                && !IsAnySquadMemberMoving();
        }

        /// <summary>Le soldat sélectionné fait l'action proposée. Retourne false, sans rien dépenser, si c'est impossible.</summary>
        public bool TryInteract()
        {
            IMissionInteraction interaction = Available;
            if (!CanDo(interaction))
            {
                return false;
            }
            Unit unit = selection.SelectedUnit;
            if (interaction.ActionCost > 0 && !unit.GetComponent<UnitActionPoints>().TrySpend(interaction.ActionCost))
            {
                return false;
            }
            string label = interaction.Label;
            interaction.Interact(unit);
            Interacted?.Invoke(unit, label);
            return true;
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();
            Register(new DoorInteraction()); // étape 50 : toutes les missions, ce n'est pas un objet de la carte
            Register(new CaptureInteraction(FindAnyObjectByType<MissionController>())); // étape 80 : ennemi assommé à côté
            LayerMask sightBlockers = LayerMask.GetMask("Ground", "Obstacle");
            Register(new NishtaInteraction(selection.Units, sightBlockers)); // étape 119 : camarade sous contrôle
            Register(new SurrenderInteraction(FindAnyObjectByType<EnemyAwareness>(), FindAnyObjectByType<ShotController>(),
                FindAnyObjectByType<MissionController>(), sightBlockers)); // étape 139 : à portée de voix, à défaut d'autre chose
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }

            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            interactAction = map?.FindAction("Interact");
            if (interactAction == null)
            {
                Debug.LogError(LogPrefix + $"Action \"{ActionMapName}/Interact\" introuvable dans les actions du projet.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            interactAction?.actionMap.Enable();
        }

        private void Update()
        {
            if (interactAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
            {
                TryInteract();
            }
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
    }
}
