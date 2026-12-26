using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Action « Recharger », placée sur "Squad" (GameDesign, section « Arsenal ») :
    /// touche 4 (ou bouton "Recharger") ; coûte 1 point d'action et remet le chargeur plein.
    /// Impossible si le chargeur est déjà plein, ou avec l'arme de poing portée en seconde arme (un seul chargeur, étape 82).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController), typeof(TacticalModeState))]
    public sealed class ReloadController : MonoBehaviour
    {
        private const string LogPrefix = "[ReloadController] ";
        private const string ActionMapName = "Tactical";

        /// <summary>Coût du rechargement en points d'action (GameDesign).</summary>
        public const int ReloadActionCost = 1;

        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private InputAction reloadAction;

        /// <summary>
        /// Vrai si le soldat sélectionné peut recharger : tour du joueur, mode déplacement, au moins 1 point,
        /// chargeur pas plein, et aucun soldat en train de se déplacer.
        /// </summary>
        public bool CanReload
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return (turnManager == null || turnManager.IsPlayerTurn)
                    && modeState.Current == TacticalMode.Move
                    && unit != null && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid && !unit.IsCarrying
                    && unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(ReloadActionCost)
                    && unit.TryGetComponent(out UnitAmmo ammo) && !ammo.IsFull && ammo.IsReloadable
                    && !IsAnySquadMemberMoving();
            }
        }

        /// <summary>
        /// Faux si l'arme du soldat sélectionné n'a pas besoin de munitions (lance Jaffa) : le bouton Recharger est alors
        /// caché. Vrai sans soldat sélectionné.
        /// </summary>
        public bool SelectedWeaponUsesAmmo
        {
            get
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                return unit == null || !unit.TryGetComponent(out UnitAmmo ammo) || !ammo.IsInfinite;
            }
        }

        /// <summary>Rechargements gratuits qui restent au soldat sélectionné (chargeurs jumelés, étape 100).</summary>
        public int SelectedFreeReloads => selection != null && selection.SelectedUnit != null ? UnitWeaponModule.GetFreeReloads(selection.SelectedUnit) : 0;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns)
        {
            turnManager = turns;
        }

        /// <summary>Prix d'un rechargement : rien tant qu'il reste des chargeurs jumelés (étape 100).</summary>
        public static int GetCost(Unit unit) => UnitWeaponModule.GetFreeReloads(unit) > 0 ? 0 : ReloadActionCost;

        /// <summary>Recharge l'arme du soldat sélectionné. Retourne false si c'est impossible.</summary>
        public bool TryReload()
        {
            if (!CanReload)
            {
                Unit unit = selection != null ? selection.SelectedUnit : null;
                if (unit != null && unit.TryGetComponent(out UnitAmmo full) && full.IsFull && !full.IsInfinite)
                {
                    Debug.Log(LogPrefix + $"Le chargeur de {unit.DisplayName} est déjà plein.", this);
                }
                return false;
            }

            Unit soldier = selection.SelectedUnit;
            // Étape 100 : un rechargement gratuit demande quand même qu'il reste un point, comme changer d'arme.
            if (!UnitWeaponModule.TryUseFreeReload(soldier) && !soldier.GetComponent<UnitActionPoints>().TrySpend(ReloadActionCost))
            {
                return false;
            }
            UnitAmmo ammo = soldier.GetComponent<UnitAmmo>();
            ammo.Reload();
            Debug.Log(LogPrefix + $"{soldier.DisplayName} recharge ({ammo.Current}/{ammo.Max}).", this);
            return true;
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            modeState = GetComponent<TacticalModeState>();

            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }

            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            reloadAction = map?.FindAction("Reload");
            if (reloadAction == null)
            {
                Debug.LogError(LogPrefix + $"Action \"{ActionMapName}/Reload\" introuvable dans les actions du projet.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            reloadAction?.actionMap.Enable();
        }

        private void Update()
        {
            if (reloadAction.WasPressedThisFrame() && !modeState.ChangedThisFrame)
            {
                TryReload();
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
