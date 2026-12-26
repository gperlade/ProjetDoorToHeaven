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
    /// Objets posés sur le terrain (étape 90) : fumée, leurres, balises et feu, avec leur durée. Ajouté à "Squad" au lancement par GrenadeThrower,
    /// qui y dépose ce qu'il lance. Lu par la visée (fumée), la vue de l'équipe (balise), le tour ennemi (leurre) et les déplacements (feu).
    /// Le feu (étape 124) blesse au début de son tour le camp de ceux qui s'y tiennent encore.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FieldDevices : MonoBehaviour
    {
        private const string LogPrefix = "[FieldDevices] ";

        private readonly List<FieldDevice> devices = new List<FieldDevice>();
        private readonly List<GridPosition> burningCells = new List<GridPosition>();
        private readonly List<GridPosition> zoneCells = new List<GridPosition>();
        private bool hadFire;
        private TurnManager turns;
        private GridManager gridManager;

        /// <summary>Celui de la mission en cours (null hors mission).</summary>
        public static FieldDevices Active { get; private set; }

        /// <summary>Un objet vient d'être posé (ou remis en place à la reprise d'une mission).</summary>
        public event Action<FieldDevice> Deployed;

        /// <summary>Un objet disparaît.</summary>
        public event Action<FieldDevice> Ended;

        /// <summary>Un personnage brûle (étape 124) : lui, et les points de vie perdus.</summary>
        public static event Action<Unit, int> Burned;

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
            if (data == null || data.Deploys == FieldDeviceKind.None)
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
            RefreshBurningCells();
            Deployed?.Invoke(device);
            Changed?.Invoke();
        }

        /// <summary>Tient la grille au courant des cases en feu : personne n'y entre à pied.</summary>
        private void RefreshBurningCells()
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            bool hasFire = devices.Exists(device => device.Kind == FieldDeviceKind.Fire);
            if (grid == null || (!hasFire && !hadFire))
            {
                return;
            }
            hadFire = hasFire;
            burningCells.Clear();
            foreach (FieldDevice device in devices)
            {
                if (device.Kind == FieldDeviceKind.Fire)
                {
                    GrenadeRules.GetBlastCells(grid, device.Cell, device.Radius, zoneCells);
                    burningCells.AddRange(zoneCells);
                }
            }
            gridManager.SetBurningCells(burningCells);
        }

        /// <summary>Le feu blesse les personnages de ce camp encore dans les flammes, sans que l'armure y fasse rien. Les machines ne brûlent pas.</summary>
        private void Burn(UnitTeam team)
        {
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team != team || !TargetFinder.IsExposed(unit) || UnitEnemyType.IsMachine(unit))
                {
                    continue;
                }
                FieldDevice fire = FieldDeviceRules.FindFire(devices, unit.GridPosition);
                if (fire == null)
                {
                    continue;
                }
                int lost = DamageRules.ApplyDamage(unit, fire.Power, false, true, FindOwner(fire), true).HealthDamage;
                Debug.Log(LogPrefix + $"{unit.DisplayName} brûle : −{lost} point(s) de vie.", unit);
                Burned?.Invoke(unit, lost);
            }
        }

        /// <summary>Celui qui a lancé l'objet (null s'il n'est plus là) : ses victimes comptent pour lui.</summary>
        private static Unit FindOwner(FieldDevice device)
        {
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (device.Owner.Length > 0 && unit.name == device.Owner)
                {
                    return unit;
                }
            }
            return null;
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
            if (removed)
            {
                RefreshBurningCells();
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

        /// <summary>
        /// Les durées se comptent au début du tour du joueur, une fois le tour ennemi terminé. Le feu encore allumé blesse le camp dont le tour
        /// commence : il a eu tout son tour précédent pour en sortir.
        /// </summary>
        private void OnPhaseChanged(TurnPhase phase)
        {
            if (devices.Count == 0)
            {
                return;
            }
            if (phase == TurnPhase.Player)
            {
                RemoveOver();
                Changed?.Invoke(); // le nombre de tours affiché change aussi
            }
            if (hadFire && (phase == TurnPhase.Player || phase == TurnPhase.Enemy))
            {
                Burn(phase == TurnPhase.Player ? UnitTeam.Player : UnitTeam.Enemy);
            }
        }
    }
}
