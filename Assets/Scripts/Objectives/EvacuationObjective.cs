using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Évacuation d'un village (étape 105) : dix habitants, que l'ennemi emmène un par un (EnemyTurnController, « rafle »). Un soldat qui passe à
    /// côté de l'un d'eux l'envoie vers la porte, sans point d'action. Les règles sont dans EvacuationRules.
    /// Une explosion à côté d'un habitant le tue, quel que soit le camp.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EvacuationObjective : MissionObjective
    {
        /// <summary>Un villageois est sauvé (vrai) ou perdu (faux), et sa position.</summary>
        public static event Action<bool, Vector3> VillagerLeft;

        /// <summary>Longueur du chemin montré quand un habitant s'enfuit, en cases : ensuite il disparaît.</summary>
        private const int RunLength = 9;

        private readonly List<Villager> villagers = new List<Villager>();
        private readonly List<UnitMovement> squadMoves = new List<UnitMovement>();
        private readonly GridPathfinder pathfinder = new GridPathfinder();
        private readonly ReachableArea area = new ReachableArea();
        private readonly List<GridPosition> path = new List<GridPosition>();
        private GrenadeThrower explosives;
        private GridPosition arrival;

        public IReadOnlyList<Villager> Villagers => villagers;
        public int Total => villagers.Count;
        public int Saved => Count(VillagerState.Saved);
        public int Lost => Count(VillagerState.Lost);
        public int Remaining => Count(VillagerState.Waiting);

        private bool IsDone => EvacuationRules.IsDone(Total, Saved);
        private bool IsFailed => EvacuationRules.IsFailed(Total, Lost);

        public override bool IsTimed => false; // la rafle elle-même presse le joueur
        public override bool ShouldLeave => IsFailed || (IsDone && Remaining == 0);
        public override string Label => string.Empty;
        public override string MarkerText => string.Empty; // chaque habitant a le sien (VillagerLabels)

        /// <summary>Habitants et leurs cases, système d'explosion et zone d'arrivée, avant Initialize.</summary>
        public void Setup(IEnumerable<Villager> people, GrenadeThrower thrower, GridPosition arrivalCell)
        {
            villagers.Clear();
            villagers.AddRange(people);
            explosives = thrower;
            arrival = arrivalCell;
        }

        public override string Describe()
        {
            if (IsFailed)
            {
                return "Trop d'habitants ont été emmenés : se replier par la porte.";
            }
            string count = "\n" + EvacuationRules.FormatCount(Saved, Remaining, Lost);
            return !IsDone ? "Passer à côté des villageois pour les sauver, avant que l'ennemi ne les emmène." + count
                : (Remaining > 0 ? "Objectif atteint : sauver les autres, ou rentrer." : "Le village est évacué : rentrer, ou nettoyer la zone.") + count;
        }

        public override bool CanInteract(Unit unit) => false; // rien à faire : passer à côté suffit

        public override void Interact(Unit unit)
        {
        }

        /// <summary>L'ennemi emmène cet habitant.</summary>
        public void Take(Villager villager)
        {
            Lose(villager, "est emmené par l'ennemi");
        }

        /// <summary>Habitants sauvés à la fin : ceux qui restent aussi, si la zone est sécurisée.</summary>
        public int GetFinalSaved(bool zoneSecured) => Saved + (zoneSecured ? Remaining : 0);

        /// <summary>Un soldat est sur cette case : les habitants voisins s'enfuient vers la porte.</summary>
        internal void ReachFrom(GridPosition cell)
        {
            TacticalGrid grid = GridManager != null ? GridManager.Grid : null;
            if (grid == null)
            {
                return;
            }
            bool changed = false;
            foreach (Villager villager in villagers)
            {
                if (villager.State != VillagerState.Waiting || !InteractionRules.CanReach(grid, cell, villager.Cell))
                {
                    continue;
                }
                changed = true;
                VillagerLeft?.Invoke(true, villager.transform.position);
                villager.Leave(grid, VillagerState.Saved, FindWayOut(grid, villager.Cell));
                Debug.Log(LogPrefix + $"Un villageois est sauvé en {villager.Cell} ({Saved} / {EvacuationRules.Needed}).", this);
            }
            if (changed)
            {
                Report();
            }
        }

        private void Lose(Villager villager, string reason)
        {
            if (villager == null || villager.State != VillagerState.Waiting)
            {
                return;
            }
            VillagerLeft?.Invoke(false, villager.transform.position);
            villager.Leave(GridManager != null ? GridManager.Grid : null, VillagerState.Lost, null);
            Debug.Log(LogPrefix + $"Un villageois {reason} en {villager.Cell} (perdus : {Lost}).", this);
            Report();
        }

        private void Report()
        {
            if (IsDone)
            {
                Mission.MarkObjectiveDone();
            }
            else if (IsFailed)
            {
                Mission.MarkObjectiveFailed();
            }
            NotifyChanged();
        }

        /// <summary>Premières cases du chemin vers la zone d'arrivée.</summary>
        private List<Vector3> FindWayOut(TacticalGrid grid, GridPosition from)
        {
            pathfinder.ComputeReachableArea(grid, from, 200, 1, area);
            GridPosition best = from;
            float nearest = float.MaxValue;
            foreach (GridPosition cell in area.ReachableCells)
            {
                float distance = area.GetDistance(cell) <= RunLength ? Vector2.Distance(new Vector2(cell.X, cell.Z), new Vector2(arrival.X, arrival.Z)) : float.MaxValue;
                if (distance < nearest)
                {
                    nearest = distance;
                    best = cell;
                }
            }
            if (nearest == float.MaxValue || !area.TryGetPath(best, path))
            {
                return null;
            }
            var points = new List<Vector3>();
            foreach (GridPosition cell in path)
            {
                points.Add(grid.GridToWorld(cell));
            }
            return points;
        }

        // Start : la grille connaît le terrain, et tous les personnages existent.
        private void Start()
        {
            TacticalGrid grid = GridManager != null ? GridManager.Grid : null;
            foreach (Villager villager in villagers)
            {
                villager.Occupy(grid);
            }
            foreach (UnitMovement movement in FindObjectsByType<UnitMovement>())
            {
                if (movement.TryGetComponent(out Unit unit) && unit.Team == UnitTeam.Player)
                {
                    movement.CellReached += OnCellReached;
                    squadMoves.Add(movement);
                }
            }
            if (explosives != null)
            {
                explosives.Exploded += OnExploded;
            }
        }

        protected override void OnDestroy()
        {
            foreach (UnitMovement movement in squadMoves)
            {
                if (movement != null)
                {
                    movement.CellReached -= OnCellReached;
                }
            }
            if (explosives != null)
            {
                explosives.Exploded -= OnExploded;
            }
            base.OnDestroy();
        }

        private void OnCellReached(UnitMovement movement, GridPosition cell) => ReachFrom(cell);

        /// <summary>Soldat arrivé autrement qu'en marchant (anneaux de transport) : vérifié à la fin de son tour.</summary>
        protected override void OnPlayerTurnEnded(int turnNumber)
        {
            foreach (UnitMovement movement in squadMoves)
            {
                if (movement != null && movement.TryGetComponent(out Unit unit) && unit.IsPlacedOnGrid && !unit.IsDowned && !unit.IsEliminated && !unit.IsEvacuated)
                {
                    ReachFrom(unit.GridPosition);
                }
            }
        }

        /// <summary>Habitants encore là qu'une explosion sur ces cases tuerait (aperçu avant de lancer ou de tirer, étape 109).</summary>
        public int CountInBlast(IReadOnlyList<GridPosition> cells)
        {
            int count = 0;
            foreach (Villager villager in villagers)
            {
                for (int i = 0; villager.State == VillagerState.Waiting && i < cells.Count; i++)
                {
                    if (cells[i] == villager.Cell)
                    {
                        count++;
                        break;
                    }
                }
            }
            return count;
        }

        /// <summary>« ATTENTION : 2 villageois seraient tués » en couleur, ou vide.</summary>
        public static string FormatBlastWarning(EvacuationObjective village, IReadOnlyList<GridPosition> cells)
        {
            int count = village != null ? village.CountInBlast(cells) : 0;
            return count == 0 ? string.Empty : $"<color=#FF8A70>ATTENTION : {(count == 1 ? "1 villageois serait tué" : count + " villageois seraient tués")}</color>";
        }

        private void OnExploded(GrenadeExplosion explosion)
        {
            if (explosion.Damage <= 0)
            {
                return; // une grenade étourdissante ne tue personne
            }
            for (int i = 0; i < villagers.Count; i++)
            {
                GridPosition cell = villagers[i].Cell;
                if (cell.Level == explosion.Center.Level
                    && Mathf.Max(Mathf.Abs(cell.X - explosion.Center.X), Mathf.Abs(cell.Z - explosion.Center.Z)) <= explosion.Radius)
                {
                    Lose(villagers[i], "est tué par une explosion");
                }
            }
        }

        private int Count(VillagerState state)
        {
            int count = 0;
            foreach (Villager villager in villagers)
            {
                count += villager.State == state ? 1 : 0;
            }
            return count;
        }

        internal override void Capture(ObjectiveSnapshot saved)
        {
            base.Capture(saved);
            saved.villagers.Clear();
            foreach (Villager villager in villagers)
            {
                saved.villagers.Add((int)villager.State);
            }
        }

        internal override void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            TacticalGrid grid = GridManager != null ? GridManager.Grid : null;
            for (int i = 0; i < villagers.Count && saved.villagers != null && i < saved.villagers.Count; i++)
            {
                if (saved.villagers[i] != (int)VillagerState.Waiting)
                {
                    villagers[i].Leave(grid, (VillagerState)saved.villagers[i], null);
                }
            }
            base.RestoreState(saved, findUnit);
        }

        protected override void OnTimeOut()
        {
            // Jamais appelé : IsTimed est faux.
        }
    }
}
