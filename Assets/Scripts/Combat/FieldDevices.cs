using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Objets posés sur le terrain (étape 90) : fumée, leurres et balises, avec leur durée. Ajouté à "Squad" au lancement par GrenadeThrower,
    /// qui y dépose ce qu'il lance. Lu par la visée (fumée), la vue de l'équipe (balise) et le tour ennemi (leurre).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FieldDevices : MonoBehaviour
    {
        private const string LogPrefix = "[FieldDevices] ";

        private readonly List<FieldDevice> devices = new List<FieldDevice>();
        private TurnManager turns;
        private GridManager gridManager;

        /// <summary>Celui de la mission en cours (null hors mission).</summary>
        public static FieldDevices Active { get; private set; }

        /// <summary>Un objet vient d'être posé (ou remis en place à la reprise d'une mission).</summary>
        public event Action<FieldDevice> Deployed;

        /// <summary>Un objet disparaît.</summary>
        public event Action<FieldDevice> Ended;

        /// <summary>La liste ou l'état d'un objet a changé.</summary>
        public event Action Changed;

        public IReadOnlyList<FieldDevice> Devices => devices;

        /// <summary>Tour du joueur en cours, pour compter les tours restants.</summary>
        public int Turn => turns != null ? turns.TurnNumber : 1;

        /// <summary>Malus de la fumée sur cette case (0 : pas de fumée, ou pas de mission).</summary>
        public static int GetSmokePenalty(GridPosition cell)
        {
            return Active != null && Active.devices.Count > 0 ? FieldDeviceRules.GetSmokePenalty(Active.devices, cell) : 0;
        }

        /// <summary>Vrai si une balise de détection montre cette case.</summary>
        public static bool IsScanned(GridPosition cell)
        {
            return Active != null && Active.devices.Count > 0 && FieldDeviceRules.IsScanned(Active.devices, cell);
        }

        /// <summary>Pose ce que cet objet lancé contient, pour la durée de son fichier.</summary>
        public void Deploy(Unit thrower, GridPosition cell, GrenadeData data)
        {
            if (data == null || !data.IsDevice)
            {
                return;
            }
            Add(new FieldDevice(data.Deploys, cell, data.BlastRadius, data.DevicePower, Turn + data.DeviceTurns - 1, thrower != null ? thrower.name : null));
            Debug.Log(LogPrefix + $"{data.DisplayName} en place en {cell}, {data.DeviceTurns} tour(s).", this);
        }

        /// <summary>Un ennemi vient de tirer sur ce leurre ; il disparaît après le dernier tir supporté.</summary>
        public void HitDecoy(FieldDevice decoy)
        {
            if (decoy == null || !devices.Contains(decoy))
            {
                return;
            }
            decoy.TakeHit();
            RemoveOver();
            Changed?.Invoke();
        }

        /// <summary>Position au sol d'un objet posé.</summary>
        public Vector3 GetWorldPosition(FieldDevice device)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            return grid != null && device != null ? grid.GridToWorld(device.Cell) : Vector3.zero;
        }

        /// <summary>État enregistré avec la mission.</summary>
        internal void Capture(List<DeviceSnapshot> saved)
        {
            foreach (FieldDevice device in devices)
            {
                saved.Add(new DeviceSnapshot
                {
                    kind = (int)device.Kind,
                    cell = new SavedCell(device.Cell),
                    radius = device.Radius,
                    power = device.Power,
                    lastTurn = device.LastTurn,
                    owner = device.Owner
                });
            }
        }

        internal void RestoreState(List<DeviceSnapshot> saved)
        {
            if (saved == null)
            {
                return; // sauvegarde d'avant l'étape 90
            }
            foreach (DeviceSnapshot entry in saved)
            {
                Add(new FieldDevice((FieldDeviceKind)entry.kind, entry.cell.ToPosition(), entry.radius, entry.power, entry.lastTurn, entry.owner));
            }
        }

        private void Add(FieldDevice device)
        {
            devices.Add(device);
            Deployed?.Invoke(device);
            Changed?.Invoke();
        }

        private bool RemoveOver()
        {
            bool removed = false;
            for (int i = devices.Count - 1; i >= 0; i--)
            {
                FieldDevice device = devices[i];
                if (FieldDeviceRules.IsOver(device, Turn))
                {
                    devices.RemoveAt(i);
                    Ended?.Invoke(device);
                    removed = true;
                }
            }
            return removed;
        }

        private void Awake()
        {
            turns = FindAnyObjectByType<TurnManager>();
            gridManager = FindAnyObjectByType<GridManager>();
        }

        private void OnEnable()
        {
            Active = this;
            if (turns != null)
            {
                turns.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (Active == this)
            {
                Active = null;
            }
            if (turns != null)
            {
                turns.PhaseChanged -= OnPhaseChanged;
            }
        }

        /// <summary>Les durées se comptent au début du tour du joueur, une fois le tour ennemi terminé.</summary>
        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Player && devices.Count > 0)
            {
                RemoveOver();
                Changed?.Invoke(); // le nombre de tours affiché change aussi
            }
        }
    }
}
