using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>Un butin posé au sol, ramassé ou perdu.</summary>
    public sealed class LootDrop
    {
        public Loot Loot { get; internal set; }
        public GridPosition Cell { get; internal set; }
        public int LastTurn { get; internal set; }
        public bool IsTaken { get; internal set; }
        public bool IsLost { get; internal set; }
        public bool IsAvailable => !IsTaken && !IsLost;
        internal GameObject Model { get; set; }
    }

    /// <summary>
    /// Butin de la mission (étape 167), créé par MissionMapBuilder. Un ennemi éliminé peut laisser quelque chose sur sa case ; un soldat qui
    /// passe dessus ou juste à côté le ramasse, sans point d'action. Au bout de trois tours il est perdu, sauf si la zone est sécurisée avant.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LootController : MonoBehaviour
    {
        private const string LogPrefix = "[LootController] ";
        private const float ModelScale = 0.55f;
        private static readonly Color MaterialsColor = new Color(2.6f, 0.55f, 0.05f);
        private static readonly Color DocumentsColor = new Color(0.4f, 1.6f, 3f);
        private static readonly Color ValuablesColor = new Color(2.4f, 1.9f, 0.3f);

        private readonly List<LootDrop> drops = new List<LootDrop>();
        private readonly List<Unit> watched = new List<Unit>();
        private TurnManager turns;
        private GridManager gridManager;
        private GameObject chest;
        private MissionPlan plan;

        /// <summary>Un butin vient d'apparaître, d'être pris ou d'être perdu.</summary>
        public event Action Changed;

        /// <summary>Un ennemi vient de laisser un butin (tours restants).</summary>
        public static event Action<LootDrop, int> Dropped;

        /// <summary>Un soldat vient de le ramasser.</summary>
        public static event Action<LootDrop, Unit> Taken;

        /// <summary>Trop tard.</summary>
        public static event Action<LootDrop> Lost;

        public IReadOnlyList<LootDrop> Drops => drops;

        private int Turn => turns != null ? Mathf.Max(1, turns.TurnNumber) : 1;

        /// <summary>Tours restants pour ce butin, celui en cours compris.</summary>
        public int GetTurnsLeft(LootDrop drop) => Mathf.Max(1, drop.LastTurn - Turn + 1);

        /// <param name="chestModel">Coffre des caches ennemies, réduit ; sans lui, un simple cube.</param>
        public void Initialize(TurnManager turnManager, GridManager grid, GameObject chestModel, MissionPlan missionPlan)
        {
            turns = turnManager;
            gridManager = grid;
            chest = chestModel;
            plan = missionPlan;
            UnitMovement.AnyCellReached += OnCellReached;
            if (turns != null)
            {
                turns.PhaseChanged += OnPhaseChanged;
            }
        }

        private void Start() => WatchEnemies();

        private void OnDestroy()
        {
            UnitMovement.AnyCellReached -= OnCellReached;
            if (turns != null)
            {
                turns.PhaseChanged -= OnPhaseChanged;
            }
            foreach (Unit unit in watched)
            {
                if (unit != null)
                {
                    unit.Eliminated -= OnEliminated;
                }
            }
        }

        /// <summary>Les renforts arrivent en cours de mission : la liste est complétée à chaque changement de tour.</summary>
        private void WatchEnemies()
        {
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Enemy && !unit.IsEliminated && !watched.Contains(unit))
                {
                    watched.Add(unit);
                    unit.Eliminated += OnEliminated;
                }
            }
        }

        private void OnEliminated(Unit enemy)
        {
            if (enemy.IsDetained || enemy.IsInReserve || drops.Count >= LootRules.MaxDrops || plan == null)
            {
                return; // capturé vivant : il est fouillé à la base ; en réserve : il n'est pas encore sur la carte
            }
            EnemyTypeData type = UnitEnemyType.GetData(enemy);
            Loot loot = LootRules.Draw(type != null ? type.Key : null, enemy.DisplayName, plan.seed, plan.threatLevel);
            if (loot.Kind != LootKind.None)
            {
                Drop(enemy.GridPosition, loot);
            }
        }

        /// <summary>Pose un butin sur cette case ; un soldat déjà à côté le ramasse aussitôt.</summary>
        internal LootDrop Drop(GridPosition cell, Loot loot)
        {
            bool isEnemyPhase = turns != null && turns.Phase == TurnPhase.Enemy;
            LootDrop drop = Add(cell, loot, LootRules.GetLastTurn(Turn, isEnemyPhase, plan != null ? plan.options : CampaignOption.None));
            Debug.Log(LogPrefix + $"Butin en {cell} : {LootRules.GetName(loot.Kind)}.", this);
            Dropped?.Invoke(drop, LootRules.Turns);
            CollectNearby();
            Changed?.Invoke();
            return drop;
        }

        private LootDrop Add(GridPosition cell, Loot loot, int lastTurn)
        {
            var drop = new LootDrop { Loot = loot, Cell = cell, LastTurn = lastTurn };
            drop.Model = CreateModel(drop);
            drops.Add(drop);
            return drop;
        }

        private GameObject CreateModel(LootDrop drop)
        {
            GameObject model = chest != null ? Instantiate(chest, transform) : GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.name = "Loot_" + (drops.Count + 1);
            model.transform.SetParent(transform, false);
            model.transform.position = GetPosition(drop);
            model.transform.localScale *= ModelScale;
            foreach (Collider part in model.GetComponentsInChildren<Collider>())
            {
                part.enabled = false; // ne gêne ni les clics ni les tirs
            }
            if (model.TryGetComponent(out MissionCache cache))
            {
                cache.ShowAs(drop.Loot.Kind == LootKind.Materials ? MaterialsColor : drop.Loot.Kind == LootKind.Documents ? DocumentsColor : ValuablesColor);
            }
            return model;
        }

        private Vector3 GetPosition(LootDrop drop)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            return grid != null ? grid.GridToWorld(drop.Cell) : Vector3.zero;
        }

        /// <summary>Point où l'interface pose son repère.</summary>
        public Vector3 GetMarkerPosition(LootDrop drop) => GetPosition(drop) + Vector3.up * 1.2f;

        private void OnCellReached(UnitMovement movement)
        {
            if (drops.Count > 0 && movement.TryGetComponent(out Unit unit))
            {
                CollectFrom(unit, movement.LastCell);
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            WatchEnemies();
            if (phase == TurnPhase.Enemy)
            {
                foreach (LootDrop drop in drops)
                {
                    if (drop.IsAvailable && Turn >= drop.LastTurn)
                    {
                        drop.IsLost = true;
                        drop.Model.SetActive(false);
                        Lost?.Invoke(drop);
                    }
                }
            }
            else
            {
                CollectNearby(); // arrivé à côté sans marcher (anneaux, relevé par un camarade)
            }
            Changed?.Invoke();
        }

        private void CollectNearby()
        {
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid)
                {
                    CollectFrom(unit, unit.GridPosition);
                }
            }
        }

        private void CollectFrom(Unit unit, GridPosition cell)
        {
            if (unit.Team != UnitTeam.Player || unit.IsCaptive || unit.IsDowned || unit.IsEliminated)
            {
                return;
            }
            foreach (LootDrop drop in drops)
            {
                if (drop.IsAvailable && drop.Cell.Level == cell.Level && InteractionRules.CanReach(gridManager != null ? gridManager.Grid : null, cell, drop.Cell))
                {
                    drop.IsTaken = true;
                    drop.Model.SetActive(false);
                    Debug.Log(LogPrefix + $"{unit.DisplayName} ramasse : {LootRules.FormatTaken(drop.Loot)}.", this);
                    Taken?.Invoke(drop, unit);
                    Changed?.Invoke();
                }
            }
        }

        /// <summary>Ce que l'escouade rapporte. zoneSecured : plus d'ennemi, ce qui reste au sol est ramassé aussi.</summary>
        public void Report(MissionReport report, bool zoneSecured)
        {
            foreach (LootDrop drop in drops)
            {
                if (drop.IsTaken || (zoneSecured && drop.IsAvailable))
                {
                    report.lootNaquadah += drop.Loot.Naquadah;
                    report.lootTrinium += drop.Loot.Trinium;
                    report.lootTactics += drop.Loot.Tactics;
                    report.lootMoney += drop.Loot.Money;
                }
            }
        }

        internal void Capture(List<LootSnapshot> saved)
        {
            saved.Clear();
            foreach (LootDrop drop in drops)
            {
                saved.Add(new LootSnapshot
                {
                    kind = (int)drop.Loot.Kind, naquadah = drop.Loot.Naquadah, trinium = drop.Loot.Trinium, tactics = drop.Loot.Tactics, money = drop.Loot.Money,
                    cell = new SavedCell(drop.Cell), lastTurn = drop.LastTurn, taken = drop.IsTaken, lost = drop.IsLost
                });
            }
        }

        internal void RestoreState(List<LootSnapshot> saved)
        {
            for (int i = 0; saved != null && i < saved.Count; i++)
            {
                LootSnapshot entry = saved[i];
                LootDrop drop = Add(entry.cell.ToPosition(), new Loot((LootKind)entry.kind, entry.naquadah, entry.trinium, entry.tactics, entry.money), entry.lastTurn);
                drop.IsTaken = entry.taken;
                drop.IsLost = entry.lost;
                drop.Model.SetActive(drop.IsAvailable);
            }
            Changed?.Invoke();
        }
    }
}
