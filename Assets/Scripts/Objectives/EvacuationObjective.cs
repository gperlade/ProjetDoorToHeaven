using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Évacuation d'un village (étape 105) : dix habitants, que l'ennemi emmène un par un (EnemyTurnController, « rafle »). Un soldat qui passe à
    /// côté de l'un d'eux l'envoie vers la porte, sans point d'action. Les règles sont dans EvacuationRules.
    /// Une explosion à côté d'un habitant le tue, quel que soit le camp.
    /// Infiltrés (étape 112, InfiltrationRules) : certains habitants sont des Goa'uld. Ils attaquent quand un soldat vient les chercher.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EvacuationObjective : MissionObjective
    {
        /// <summary>Un villageois est sauvé (vrai) ou perdu (faux), et sa position.</summary>
        public static event Action<bool, Vector3> VillagerLeft;

        /// <summary>Un habitant était un Goa'uld : l'ennemi qui vient d'apparaître à sa place (étape 112).</summary>
        public static event Action<Unit> InfiltratorUnmasked;

        /// <summary>Un infiltré vient d'être repéré sans être démasqué, et sa position.</summary>
        public static event Action<Vector3> InfiltratorSensed;

        /// <summary>Longueur du chemin montré quand un habitant s'enfuit, en cases : ensuite il disparaît.</summary>
        private const int RunLength = 9;

        private readonly List<Villager> villagers = new List<Villager>();
        private readonly List<UnitMovement> squadMoves = new List<UnitMovement>();
        private readonly GridPathfinder pathfinder = new GridPathfinder();
        private readonly ReachableArea area = new ReachableArea();
        private readonly List<GridPosition> path = new List<GridPosition>();
        private GrenadeThrower explosives;
        private FieldDevices devices;
        private GridPosition arrival;

        public IReadOnlyList<Villager> Villagers => villagers;
        /// <summary>Habitants, pour ce que le joueur en sait : un infiltré compte tant qu'il n'est pas repéré.</summary>
        public int Total => Saved + Lost + Remaining;
        public int Saved => Count(VillagerState.Saved);
        public int Lost => Count(VillagerState.Lost);
        public int Remaining
        {
            get
            {
                int count = 0;
                foreach (Villager villager in villagers)
                {
                    count += villager.LooksInnocent ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>Un infiltré repéré est encore là, sous son déguisement.</summary>
        public bool HasSuspect => villagers.Exists(villager => villager.State == VillagerState.Waiting && villager.IsSuspected);

        public bool HasUnmasked => Count(VillagerState.Unmasked) > 0;

        /// <summary>Vrais habitants, pour le rapport de mission.</summary>
        public int RealTotal => villagers.Count - CountInfiltrators(false);
        /// <summary>Vrais habitants encore sur la carte.</summary>
        private int RealRemaining => Count(VillagerState.Waiting) - CountInfiltrators(true);

        private bool IsDone => EvacuationRules.IsDone(Total, Saved);
        private bool IsFailed => EvacuationRules.IsFailed(Total, Lost);

        public override bool IsTimed => false; // la rafle elle-même presse le joueur
        public override bool ShouldLeave => IsFailed || (IsDone && Remaining == 0);
        public override string Label => string.Empty;
        public override string MarkerText => string.Empty; // chaque habitant a le sien (VillagerLabels)

        /// <summary>Goa'uld cachés (étape 112), par numéro d'habitant : des ennemis en réserve. À appeler après Setup.</summary>
        internal void SetInfiltrators(IReadOnlyDictionary<int, Unit> hidden)
        {
            foreach (KeyValuePair<int, Unit> pair in hidden)
            {
                villagers[pair.Key].Infiltrator = pair.Value;
            }
        }

        private int CountInfiltrators(bool waitingOnly)
        {
            int count = 0;
            foreach (Villager villager in villagers)
            {
                count += villager.Infiltrator != null && (!waitingOnly || villager.State == VillagerState.Waiting) ? 1 : 0;
            }
            return count;
        }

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
            string count = "\n" + EvacuationRules.FormatCount(Saved, Remaining, Lost)
                + (HasSuspect ? "\n<color=#FF8A70>Un Goa'uld se cache parmi eux : il attaque si on l'approche.</color>" : string.Empty);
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
        public int GetFinalSaved(bool zoneSecured) => Saved + (zoneSecured ? RealRemaining : 0);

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
                if (villager.Infiltrator != null)
                {
                    Unmask(villager);
                    continue;
                }
                VillagerLeft?.Invoke(true, villager.transform.position);
                villager.Leave(grid, VillagerState.Saved, FindWayOut(grid, villager.Cell));
                Debug.Log(LogPrefix + $"Un villageois est sauvé en {villager.Cell} ({Saved} / {EvacuationRules.Needed}).", this);
            }
            if (changed)
            {
                Report();
            }
        }

        /// <summary>L'infiltré quitte son rôle : un ennemi prend sa place, en alerte. Il ne joue qu'à partir du prochain tour ennemi.</summary>
        private void Unmask(Villager villager)
        {
            Unit enemy = villager.Infiltrator;
            villager.Leave(GridManager != null ? GridManager.Grid : null, VillagerState.Unmasked, null);
            if (!enemy.ArriveFromReserve(villager.Cell))
            {
                Debug.LogWarning(LogPrefix + $"Pas de place pour {enemy.DisplayName} en {villager.Cell}.", this);
                enemy.StayInReserve();
                return;
            }
            if (enemy.TryGetComponent(out UnitVisibility visibility))
            {
                visibility.Reapply();
            }
            FindAnyObjectByType<SquadVision>()?.Refresh();
            var awareness = FindAnyObjectByType<EnemyAwareness>();
            if (awareness != null)
            {
                awareness.CallGroup(awareness.GetGroupId(enemy), "Infiltré démasqué");
            }
            Debug.Log(LogPrefix + $"{enemy.DisplayName} se démasque en {villager.Cell}.", this);
            InfiltratorUnmasked?.Invoke(enemy);
        }

        /// <summary>Un porteur de symbiote (Jaffa) sent celui d'un autre ; une balise de détection aussi.</summary>
        private void Sense(Predicate<Villager> isSensed)
        {
            bool changed = false;
            foreach (Villager villager in villagers)
            {
                if (villager.Infiltrator != null && villager.LooksInnocent && isSensed(villager))
                {
                    villager.IsSuspected = true;
                    changed = true;
                    Debug.Log(LogPrefix + $"Un infiltré est repéré en {villager.Cell}.", this);
                    InfiltratorSensed?.Invoke(villager.transform.position);
                }
            }
            if (changed)
            {
                Report();
            }
        }

        internal void SenseFrom(Unit soldier, GridPosition cell)
        {
            if (PassiveRules.TryGetPassive(soldier, PassiveKind.Symbiote, out _))
            {
                Sense(villager => InfiltrationRules.CanSense(cell, villager.Cell));
            }
        }

        private void OnDeviceDeployed(FieldDevice device) => Sense(villager => FieldDevices.IsScanned(villager.Cell));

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
            devices = FieldDevices.Active;
            if (devices != null)
            {
                devices.Deployed += OnDeviceDeployed;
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
            if (devices != null)
            {
                devices.Deployed -= OnDeviceDeployed;
            }
            base.OnDestroy();
        }

        private void OnCellReached(UnitMovement movement, GridPosition cell)
        {
            SenseFrom(movement.Unit, cell); // avant de le toucher : le Jaffa est prévenu
            ReachFrom(cell);
        }

        /// <summary>
        /// Soldat arrivé autrement qu'en marchant (anneaux de transport) : vérifié à la fin de son tour. Quand il ne reste que des infiltrés, ils
        /// n'ont plus personne derrière qui se cacher : ils se démasquent.
        /// </summary>
        protected override void OnPlayerTurnEnded(int turnNumber)
        {
            foreach (UnitMovement movement in squadMoves)
            {
                if (movement != null && movement.TryGetComponent(out Unit unit) && unit.IsPlacedOnGrid && !unit.IsDowned && !unit.IsEliminated && !unit.IsEvacuated)
                {
                    SenseFrom(unit, unit.GridPosition);
                    ReachFrom(unit.GridPosition);
                }
            }
            if (RealRemaining == 0 && CountInfiltrators(true) > 0)
            {
                foreach (Villager villager in villagers)
                {
                    if (villager.Infiltrator != null && villager.State == VillagerState.Waiting)
                    {
                        Unmask(villager);
                    }
                }
                Report();
            }
        }

        /// <summary>Habitants encore là qu'une explosion sur ces cases tuerait (aperçu avant de lancer ou de tirer, étape 109).</summary>
        public int CountInBlast(IReadOnlyList<GridPosition> cells)
        {
            int count = 0;
            foreach (Villager villager in villagers)
            {
                for (int i = 0; villager.LooksInnocent && i < cells.Count; i++)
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
            for (int i = 0; i < villagers.Count; i++)
            {
                GridPosition cell = villagers[i].Cell;
                if (villagers[i].State != VillagerState.Waiting || cell.Level != explosion.Center.Level
                    || Mathf.Max(Mathf.Abs(cell.X - explosion.Center.X), Mathf.Abs(cell.Z - explosion.Center.Z)) > explosion.Radius)
                {
                    continue;
                }
                if (villagers[i].Infiltrator != null)
                {
                    HitInfiltrator(villagers[i], explosion);
                }
                else if (explosion.Damage > 0) // une grenade étourdissante ne tue personne
                {
                    Lose(villagers[i], "est tué par une explosion");
                }
            }
        }

        /// <summary>L'explosion le démasque, et il la reçoit comme n'importe quel ennemi.</summary>
        private void HitInfiltrator(Villager villager, GrenadeExplosion explosion)
        {
            Unit enemy = villager.Infiltrator;
            Unmask(villager);
            if (explosion.IsStun && enemy.TryGetComponent(out UnitStun stun))
            {
                stun.TryStun();
            }
            if (explosion.Damage > 0 && enemy.IsPlacedOnGrid)
            {
                DamageRules.ApplyDamage(enemy, explosion.Damage, true, false, explosion.Thrower);
            }
            Report();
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
            saved.infiltrators.Clear();
            saved.suspects.Clear();
            for (int i = 0; i < villagers.Count; i++)
            {
                saved.villagers.Add((int)villagers[i].State);
                if (villagers[i].Infiltrator != null)
                {
                    saved.infiltrators.Add(i);
                }
                if (villagers[i].IsSuspected)
                {
                    saved.suspects.Add(i);
                }
            }
        }

        internal override void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            TacticalGrid grid = GridManager != null ? GridManager.Grid : null;
            for (int i = 0; i < villagers.Count && saved.villagers != null && i < saved.villagers.Count; i++)
            {
                if (saved.infiltrators == null || !saved.infiltrators.Contains(i))
                {
                    villagers[i].Infiltrator = null; // sauvegarde d'avant l'étape 112
                }
                villagers[i].IsSuspected = saved.suspects != null && saved.suspects.Contains(i);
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
