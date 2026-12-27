using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Anneaux de transport de la carte (étape 97) : deux plateformes reliées. Un soldat posté sur l'une les active (touche 0, 1 point
    /// d'action) et tout ce qui s'y trouve est échangé avec ce qui se trouve sur l'autre, amis comme ennemis. Il faut ensuite attendre que les
    /// cristaux se rechargent. Créé par MissionMapBuilder ; le choix des places est dans RingPadRules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TransportRings : MonoBehaviour, IMissionInteraction
    {
        private const string LogPrefix = "[TransportRings] ";
        private static readonly Color ReadyColor = new Color(1f, 0.78f, 0.32f);
        private static readonly Color RestingColor = new Color(0.32f, 0.27f, 0.2f);

        private readonly List<Unit> passengers = new List<Unit>();
        private TransportRingsView[] views = Array.Empty<TransportRingsView>();
        private GridManager gridManager;
        private TurnManager turnManager;
        private EnemyAwareness awareness;
        private Vector2 arrival;
        private Vector2 site;
        private Func<GridPosition, bool> isBlocked;
        private List<GridPosition> enemies;
        private int seed;
        private int readyTurn;

        /// <summary>Des personnages viennent d'être transportés, vers ce point du monde.</summary>
        public static event Action<Vector3> Activated;

        /// <summary>D'autres anneaux viennent de servir (escorte, étape 154) : même son.</summary>
        internal static void NotifyActivated(Vector3 position) => Activated?.Invoke(position);

        /// <summary>Vrai une fois les deux plateformes placées.</summary>
        public bool IsSet { get; private set; }
        public GridPosition First { get; private set; }
        public GridPosition Second { get; private set; }

        /// <summary>Tours à attendre avant de pouvoir s'en resservir (0 : prêts).</summary>
        public int TurnsLeft => turnManager == null ? 0 : Mathf.Max(0, readyTurn - turnManager.TurnNumber);

        public string Label => "ACTIVER LES ANNEAUX";
        public int Priority => 90;

        /// <summary>Données de la carte, avant le démarrage : les places sont choisies quand la grille est prête.</summary>
        public void Initialize(int missionSeed, GridManager grid, TurnManager turns, EnemyAwareness enemyAwareness, Vector2 arrivalCenter, Vector2 siteCenter,
            Func<GridPosition, bool> blocked, List<GridPosition> enemyCells)
        {
            seed = missionSeed;
            gridManager = grid;
            turnManager = turns;
            awareness = enemyAwareness;
            arrival = arrivalCenter;
            site = siteCenter;
            isBlocked = blocked;
            enemies = enemyCells;
        }

        private void Start()
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (IsSet || grid == null)
            {
                return;
            }
            if (!RingPadRules.TryChoose(grid, arrival, site, isBlocked, enemies, new MapRandom(unchecked(seed * 89 + 211)), out GridPosition near, out GridPosition far))
            {
                Debug.Log(LogPrefix + "Aucune place pour deux plateformes : pas d'anneaux dans cette mission.", this);
                return;
            }
            Place(near, far);
            Debug.Log(LogPrefix + $"Plateformes en {near} et {far}.", this);
        }

        private void OnDestroy()
        {
            if (turnManager != null)
            {
                turnManager.TurnStarted -= OnTurnStarted;
            }
        }

        private void Place(GridPosition first, GridPosition second)
        {
            First = first;
            Second = second;
            if (!IsSet && turnManager != null)
            {
                turnManager.TurnStarted += OnTurnStarted;
            }
            IsSet = true;
            var model = FindAnyObjectByType<TransportRingsView>();
            if (views.Length == 0 && model != null)
            {
                views = new[] { model.CreateTwin("RingPad_1"), model.CreateTwin("RingPad_2") };
            }
            for (int i = 0; i < views.Length; i++)
            {
                views[i].transform.SetParent(transform, false);
                views[i].ShowPad(GetWorldPosition(i));
            }
            RefreshColor();
        }

        /// <summary>Milieu de la première (0) ou de la seconde plateforme (1).</summary>
        public Vector3 GetWorldPosition(int index) => gridManager.Grid.GridToWorld(index == 0 ? First : Second);

        private void OnTurnStarted(int turn) => RefreshColor();

        private void RefreshColor()
        {
            foreach (TransportRingsView view in views)
            {
                view.SetPadColor(TurnsLeft > 0 ? RestingColor : ReadyColor);
            }
        }

        public bool CanInteract(Unit unit)
        {
            return IsSet && TurnsLeft == 0 && unit != null && unit.Team == UnitTeam.Player
                && (RingPadRules.IsOnPad(unit.GridPosition, First) || RingPadRules.IsOnPad(unit.GridPosition, Second));
        }

        /// <summary>Échange tout ce qui se trouve sur les deux plateformes, chacun gardant sa place.</summary>
        public void Interact(Unit unit)
        {
            TacticalGrid grid = gridManager.Grid;
            bool fromFirst = RingPadRules.IsOnPad(unit.GridPosition, First);
            CollectPassengers(grid, First);
            CollectPassengers(grid, Second);
            var names = new System.Text.StringBuilder();
            foreach (Unit passenger in passengers)
            {
                names.Append(names.Length > 0 ? ", " : string.Empty).Append(passenger.DisplayName);
            }
            Unit.Transport(passengers, cell => RingPadRules.IsOnPad(cell, First)
                ? RingPadRules.GetDestination(cell, First, Second) : RingPadRules.GetDestination(cell, Second, First));
            readyTurn = (turnManager != null ? turnManager.TurnNumber : 1) + RingPadRules.RestTurns;
            Debug.Log(LogPrefix + $"{unit.DisplayName} active les anneaux : {names}.", unit);

            foreach (TransportRingsView view in views)
            {
                view.PlayTransport();
            }
            RefreshColor();
            Vector3 destination = GetWorldPosition(fromFirst ? 1 : 0);
            FindAnyObjectByType<SquadVision>()?.Refresh();
            FindAnyObjectByType<CameraController>()?.FocusOn(destination);
            foreach (Unit passenger in passengers)
            {
                if (passenger.Team == UnitTeam.Enemy && awareness != null)
                {
                    awareness.AlertGroupOf(passenger, $"{passenger.DisplayName} est emporté par les anneaux");
                }
            }
            passengers.Clear();
            Activated?.Invoke(destination);
        }

        private void CollectPassengers(TacticalGrid grid, GridPosition center)
        {
            for (int dz = -RingPadRules.Radius; dz <= RingPadRules.Radius; dz++)
            {
                for (int dx = -RingPadRules.Radius; dx <= RingPadRules.Radius; dx++)
                {
                    if (grid.TryGetCell(new GridPosition(center.X + dx, center.Z + dz, center.Level), out GridCell cell) && cell.Occupant is Unit passenger)
                    {
                        passengers.Add(passenger);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Sauvegarde en mission (étape 55)
        // ------------------------------------------------------------------

        internal RingSnapshot Capture()
        {
            return new RingSnapshot { placed = IsSet, first = new SavedCell(First), second = new SavedCell(Second), readyTurn = readyTurn };
        }

        internal void RestoreState(RingSnapshot saved)
        {
            if (saved != null && saved.placed)
            {
                readyTurn = saved.readyTurn;
                Place(saved.first.ToPosition(), saved.second.ToPosition());
            }
        }
    }
}
