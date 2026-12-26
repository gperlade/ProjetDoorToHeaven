using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Action « Changer d'arme » (étape 82), ajoutée à "Squad" par MissionMapBuilder : la touche X (ou le bouton au-dessus du panneau
    /// du soldat) passe de l'arme principale à l'arme de poing, sans dépenser de point d'action. Pendant la visée d'un tir, la visée
    /// reprend avec l'autre arme.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class SidearmController : MonoBehaviour
    {
        private const string LogPrefix = "[SidearmController] ";

        private TurnManager turnManager;
        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private TargetingController targeting;
        private InputAction swapAction;

        /// <summary>Armes du soldat sélectionné (null s'il n'a pas d'arme de poing, ou sans sélection).</summary>
        public UnitSidearm Selected
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return unit != null && unit.TryGetComponent(out UnitSidearm sidearm) && sidearm.HasSidearm ? sidearm : null;
            }
        }

        /// <summary>
        /// Vrai si le soldat sélectionné peut changer d'arme : tour du joueur, encore un point d'action (sans lui, l'autre arme ne servirait
        /// à rien), pas de civière sur le dos, et ni déplacement ni autre action en cours.
        /// </summary>
        public bool CanSwap
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return (turnManager == null || turnManager.IsPlayerTurn)
                    && (modeState.Current == TacticalMode.Move || IsAimingShot)
                    && unit != null && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid && !unit.IsCarrying
                    && unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(1)
                    && Selected != null && Selected.CanSwap
                    && !(unit.TryGetComponent(out UnitMovement movement) && movement.IsMoving);
            }
        }

        private bool IsAimingShot => targeting != null && targeting.IsAiming && targeting.Purpose == AimPurpose.Shot;

        /// <summary>Change l'arme en main du soldat sélectionné. Retourne false si c'est impossible.</summary>
        public bool TrySwap()
        {
            if (!CanSwap)
            {
                return false;
            }
            bool aiming = IsAimingShot;
            if (aiming)
            {
                targeting.CancelAiming(); // les cibles et les chances de toucher dépendent de l'arme
            }
            Unit soldier = selection.SelectedUnit;
            Selected.TrySwap();
            Debug.Log(LogPrefix + $"{soldier.DisplayName} prend : {soldier.GetComponent<Combatant>().Weapon.DisplayName}.", this);
            if (aiming)
            {
                targeting.TryStartAiming(); // refusé si l'autre chargeur est vide : retour au déplacement
            }
            return true;
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();
            targeting = GetComponent<TargetingController>();
            turnManager = FindAnyObjectByType<TurnManager>();
            swapAction = InputSystem.actions != null ? InputSystem.actions.FindAction("Tactical/SwapWeapon") : null;
            if (swapAction == null)
            {
                Debug.LogError(LogPrefix + "Action \"Tactical/SwapWeapon\" introuvable dans les actions du projet : seul le bouton change d'arme.", this);
            }
        }

        private void Update()
        {
            if (swapAction != null && swapAction.WasPressedThisFrame())
            {
                TrySwap();
            }
        }
    }
}
