using System;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Retour par la porte des étoiles (étape 40d), placé sur l'objet "Mission". Un soldat à côté du DHD compose l'adresse de la base
    /// (1 point d'action) : la porte s'ouvre et le reste jusqu'à la fin. Chaque soldat dans la zone d'arrivée peut alors passer la porte
    /// (1 point d'action). Possible dans tous les types de missions (repli). Sans porte (carte ForestTest), rien n'est proposé.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExtractionController : MonoBehaviour
    {
        private const string LogPrefix = "[ExtractionController] ";

        [Tooltip("Zone d'arrivée (zone de déploiement). Si vide, elle est recherchée.")]
        [SerializeField] private DeploymentController arrivalZone;
        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;

        private StargateView gate;
        private GateVortex vortex; // étape 142 (facultatif)
        private bool hasDialDevice;
        private GridPosition dialCell;

        /// <summary>Prévient qu'un personnage va passer la porte (il est encore sur la carte).</summary>
        public event Action<Unit> UnitLeaving;

        /// <summary>Prévient que la porte vient de s'ouvrir.</summary>
        public event Action GateOpened;

        public bool HasGate => gate != null;
        public bool IsGateOpen { get; private set; }
        /// <summary>Centre de la porte et DHD, pour les repères de l'interface.</summary>
        public Vector3 GatePosition => gate != null ? gate.transform.position : Vector3.zero;
        public Vector3 DialPosition { get; private set; }
        public DeploymentController ArrivalZone => arrivalZone;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(DeploymentController zone, GridManager grid)
        {
            arrivalZone = zone;
            gridManager = grid;
        }

        /// <summary>Porte et DHD de la carte construite au lancement ; ajoute les deux actions à la touche 0.</summary>
        public void Setup(StargateView stargate, GridPosition? dialDevice, Vector3 dialDevicePosition, InteractController interactions)
        {
            gate = stargate;
            hasDialDevice = dialDevice.HasValue;
            dialCell = dialDevice ?? default;
            DialPosition = dialDevice.HasValue ? dialDevicePosition : GatePosition;
            if (gate != null && interactions != null)
            {
                interactions.Register(new DialInteraction(this));
                interactions.Register(new GateInteraction(this));
            }
        }

        /// <summary>Vortex instable de la porte (étape 142).</summary>
        internal void SetVortex(GateVortex gateVortex)
        {
            vortex = gateVortex;
        }

        /// <summary>Vrai si le personnage est dans la zone d'arrivée, devant la porte.</summary>
        public bool IsInArrivalZone(Unit unit)
        {
            return unit != null && arrivalZone != null && unit.IsPlacedOnGrid && arrivalZone.IsExitCell(unit.GridPosition);
        }

        /// <summary>Compose l'adresse de la base : la porte s'ouvre jusqu'à la fin de la mission.</summary>
        public void OpenGate(Unit dialer)
        {
            if (gate == null || IsGateOpen)
            {
                return;
            }
            IsGateOpen = true;
            gate.SetOpen(true);
            Debug.Log(LogPrefix + $"{(dialer != null ? dialer.DisplayName : "?")} compose l'adresse de la base : la porte est ouverte.", this);
            if (vortex != null)
            {
                vortex.Burst(dialer, true);
            }
            GateOpened?.Invoke();
        }

        /// <summary>Porte déjà ouverte quand la mission a été sauvegardée (étape 55).</summary>
        internal void RestoreOpenGate()
        {
            if (gate == null || IsGateOpen)
            {
                return;
            }
            IsGateOpen = true;
            gate.SetOpen(true);
            GateOpened?.Invoke();
        }

        /// <summary>Le personnage passe la porte : il rentre à la base. Retourne false si c'est impossible.</summary>
        public bool Leave(Unit unit)
        {
            return IsGateOpen && IsInArrivalZone(unit) && LeaveMap(unit, "passe la porte");
        }

        /// <summary>Départ par les anneaux d'une mission d'escorte (étape 154) : compté comme un retour par la porte.</summary>
        internal bool LeaveByRings(Unit unit) => LeaveMap(unit, "part par les anneaux");

        private bool LeaveMap(Unit unit, string how)
        {
            if (!TargetFinder.IsInPlay(unit))
            {
                return false;
            }
            if (unit.IsCarrying)
            {
                UnitLeaving?.Invoke(unit.Carried); // étape 45 : le blessé (peut-être le prisonnier) rentre avec son porteur
            }
            UnitLeaving?.Invoke(unit); // l'objectif sait que l'artefact (ou le prisonnier) rentre, avant le décompte de fin de mission
            Debug.Log(LogPrefix + $"{unit.DisplayName} {how}.", this);
            return unit.Evacuate();
        }

        private void Awake()
        {
            if (arrivalZone == null)
            {
                arrivalZone = FindAnyObjectByType<DeploymentController>();
            }
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
        }

        /// <summary>Vrai si ce soldat est à portée du DHD, porte fermée (il peut manquer un point d'action, ou l'un des nôtres gêner le vortex).</summary>
        public bool CanDial(Unit unit)
        {
            if (gate == null || IsGateOpen || unit == null || !unit.IsPlacedOnGrid)
            {
                return false;
            }
            // Sans DHD sur la carte, l'adresse se compose devant la porte.
            return hasDialDevice
                ? gridManager != null && InteractionRules.CanReach(gridManager.Grid, unit.GridPosition, dialCell)
                : IsInArrivalZone(unit);
        }

        private sealed class DialInteraction : IMissionInteraction
        {
            private readonly ExtractionController owner;

            public DialInteraction(ExtractionController controller)
            {
                owner = controller;
            }

            public string Label => IsBlocked ? "DÉGAGEZ LA PORTE" : "COMPOSER LA PORTE";
            public int Priority => 10;
            public bool IsBlocked => owner.vortex != null && owner.vortex.FindFriend() != null; // étape 142
            public bool CanInteract(Unit unit) => owner.CanDial(unit);
            public void Interact(Unit unit) => owner.OpenGate(unit);
        }

        private sealed class GateInteraction : IMissionInteraction
        {
            private readonly ExtractionController owner;

            public GateInteraction(ExtractionController controller)
            {
                owner = controller;
            }

            public string Label => "PASSER LA PORTE";
            public int Priority => 20;
            public bool AllowsVehicle => true;
            public bool CanInteract(Unit unit) => owner.IsGateOpen && owner.IsInArrivalZone(unit);
            public void Interact(Unit unit) => owner.Leave(unit);
        }
    }
}
