using DoorToHeaven.Combat;
using DoorToHeaven.Objectives;
using DoorToHeaven.Skills;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Véhicule de l'équipe (étape 106, M.A.L.P. armé) : posé par MissionMapBuilder à la place de ce qu'un soldat sait faire. Il roule, tire,
    /// surveille et recharge, c'est tout. Il ne se cache pas, mais on peut s'abriter derrière lui (Unit.OccupantCover). Un Scientifique le
    /// répare sur place (RepairInteraction).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit), typeof(Health))]
    public sealed class UnitVehicle : MonoBehaviour
    {
        /// <summary>Cases par action : une de moins qu'un soldat.</summary>
        public const int MovementRange = 5;

        /// <summary>Points de vie rendus par une réparation, et réparations par mission.</summary>
        public const int RepairAmount = 3;
        public const int MaxRepairs = 2;

        /// <summary>Réparations déjà faites pendant cette mission (sauvegardé avec elle).</summary>
        public int Repairs { get; private set; }

        public Unit Unit { get; private set; }
        public Health Health { get; private set; }

        public bool CanBeRepaired => Repairs < MaxRepairs && Health != null && Health.IsWounded && TargetFinder.IsInPlay(Unit);

        /// <summary>Transforme ce personnage, encore désactivé, en véhicule.</summary>
        public static UnitVehicle Setup(GameObject instance, int cellsPerAction = MovementRange)
        {
            instance.GetComponent<Unit>().SetVehicle();
            if (instance.TryGetComponent(out UnitMovement movement))
            {
                movement.SetMovementRange(cellsPerAction);
            }
            if (instance.TryGetComponent(out UnitGrenades grenades))
            {
                grenades.SetLoadout(null);
            }
            if (instance.TryGetComponent(out UnitDowned downed))
            {
                downed.enabled = false; // détruit d'un coup : une machine n'est jamais « à terre »
            }
            return instance.TryGetComponent(out UnitVehicle vehicle) ? vehicle : instance.AddComponent<UnitVehicle>();
        }

        /// <summary>Remet des points de vie. Retourne ce qui a été rendu.</summary>
        public int Repair()
        {
            if (!CanBeRepaired)
            {
                return 0;
            }
            Repairs++;
            return Health.Heal(RepairAmount);
        }

        /// <summary>Reprise d'une mission sauvegardée.</summary>
        internal void RestoreState(int repairs) => Repairs = Mathf.Max(0, repairs);

        private void Awake()
        {
            Unit = GetComponent<Unit>();
            Health = GetComponent<Health>();
        }
    }

    /// <summary>Touche 0 : un Scientifique répare le véhicule à côté de lui (étape 106).</summary>
    public sealed class RepairInteraction : IMissionInteraction
    {
        private readonly UnitVehicle vehicle;

        public RepairInteraction(UnitVehicle repairable)
        {
            vehicle = repairable;
        }

        public string Label => "RÉPARER LE M.A.L.P.";
        public int Priority => 30;

        public bool CanInteract(Unit unit)
        {
            return vehicle != null && unit != null && unit != vehicle.Unit && UnitClass.CanHack(unit) && vehicle.CanBeRepaired
                && InteractionRules.CanReach(unit.Grid, unit.GridPosition, vehicle.Unit.GridPosition);
        }

        public void Interact(Unit unit)
        {
            int repaired = vehicle.Repair();
            Debug.Log($"[RepairInteraction] {unit.DisplayName} répare {vehicle.Unit.DisplayName} : {repaired} point(s).", unit);
        }
    }
}
