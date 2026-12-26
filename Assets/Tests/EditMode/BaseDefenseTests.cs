using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Défense de la base (étape 56) : le plan des salles, les vagues par la porte, la fin de mission.</summary>
    public sealed class BaseDefenseTests
    {
        // ------------------------------------------------------------------
        // Poste de sécurité et iris (étape 72)
        // ------------------------------------------------------------------

        [Test]
        public void IrisConsole_StandsFree_InTheControlRoom()
        {
            for (int seed = 1; seed <= 60; seed++)
            {
                string context = $"graine {seed}";
                MapLayout layout = BaseMapPlanner.Generate(seed, 6);
                Vector2Int cell = BaseMapPlanner.GetConsoleCell(layout);
                Assert.AreEqual(MapLayout.EmptySymbol, layout.GetObject(cell.x, cell.y), context);
                CollectionAssert.Contains(layout.DefenseCells, cell, context + " : dans la salle de contrôle");
                Assert.AreEqual(BaseDefenseRules.GetGuardCount(true), layout.GuardStarts.Count, context + " : une place pour chaque garde");
            }
            Assert.AreEqual(2, BaseDefenseRules.GetGuardCount(false));
            Assert.AreEqual(4, BaseDefenseRules.GetGuardCount(true));
        }

        [Test]
        public void BlockedWave_DoesNotHurryTheNextOne()
        {
            var normal = new ReinforcementSchedule(3, BaseDefenseRules.RestTurns);
            var blocked = new ReinforcementSchedule(3, BaseDefenseRules.RestTurns);
            Assert.IsFalse(blocked.Block(), "rien n'est annoncé");
            Assert.AreEqual(ReinforcementStep.Announce, normal.Advance(true));
            Assert.AreEqual(ReinforcementStep.Announce, blocked.Advance(true));
            Assert.IsTrue(blocked.Block());
            Assert.IsFalse(blocked.Block());
            Assert.AreEqual(2, blocked.WavesLeft);
            Assert.AreEqual(ReinforcementStep.Arrive, normal.Advance(true));
            Assert.AreEqual(ReinforcementStep.None, blocked.Advance(true));
            for (int phase = 0; phase < 8; phase++)
            {
                Assert.AreEqual(normal.Advance(true), blocked.Advance(true), "phase " + phase);
            }
            Assert.AreEqual(0, blocked.WavesLeft);
        }

        // ------------------------------------------------------------------
        // Plan de la base
        // ------------------------------------------------------------------

        [Test]
        public void Plan_IsAlwaysValid_AndEveryRoomCanBeReached()
        {
            bool sawMirror = false, sawPlain = false;
            for (int seed = 1; seed <= 60; seed++)
            {
                string context = $"graine {seed}";
                int squad = 1 + seed % 6;
                MapLayout layout = BaseMapPlanner.Generate(seed, squad);
                Assert.IsEmpty(layout.Validate(), context);
                Assert.AreEqual(BaseMapPlanner.Width, layout.Width);
                Assert.AreEqual(BaseMapPlanner.Depth, layout.Depth);
                Assert.AreEqual(squad, layout.SoldierStarts.Count, context);
                Assert.GreaterOrEqual(layout.GuardStarts.Count, BaseDefenseRules.GuardCount, context);
                Assert.IsEmpty(layout.EnemyStarts, context + " : ils arrivent tous par la porte");
                Assert.IsFalse(layout.HasDialDevice, context);
                Assert.AreEqual(MapLayout.DeviceSymbol, layout.ObjectiveSymbol, context);
                Assert.AreEqual(SiteKind.StargateBase, layout.Site, context);

                // Toute case libre à l'intérieur est atteinte depuis l'arrivée des ennemis, et aucune à l'extérieur.
                HashSet<Vector2Int> reached = Reach(layout, BaseMapPlanner.GetArrivalCell(layout));
                for (int z = 0; z < layout.Depth; z++)
                {
                    for (int x = 0; x < layout.Width; x++)
                    {
                        bool inside = x > 0 && z > 0 && x < layout.Width - 1 && z < layout.Depth - 1;
                        bool free = layout.GetObject(x, z) == MapLayout.EmptySymbol && !layout.IsGateFootprint(x, z);
                        Assert.AreEqual(inside && free, reached.Contains(new Vector2Int(x, z)), $"{context}, case ({x}, {z})");
                    }
                }

                // Personne sur la même case, tout le monde dans la zone de déploiement ou à son poste.
                var cells = new HashSet<Vector2Int>();
                foreach (SoldierStart start in layout.SoldierStarts)
                {
                    Assert.IsTrue(cells.Add(new Vector2Int(start.X, start.Z)), context);
                    CollectionAssert.Contains(layout.StartCells, new Vector2Int(start.X, start.Z), context);
                }
                foreach (Vector2Int guard in layout.GuardStarts)
                {
                    Assert.IsTrue(cells.Add(guard), context);
                    Assert.AreEqual(MapLayout.EmptySymbol, layout.GetObject(guard.x, guard.y), context);
                }
                Vector2Int device = layout.ObjectiveCell;
                sawMirror |= device.x < layout.GateCell.x || layout.GateCell.x < layout.Width / 2;
                sawPlain |= layout.GateCell.x >= layout.Width / 2;
            }
            Assert.IsTrue(sawMirror && sawPlain, "le plan est parfois retourné");
        }

        [Test]
        public void Plan_IsTheSameForTheSameSeed_AndFurnitureChangesWithTheSeed()
        {
            Assert.AreEqual(Objects(BaseMapPlanner.Generate(7, 4)), Objects(BaseMapPlanner.Generate(7, 4)));
            Assert.AreNotEqual(Objects(BaseMapPlanner.Generate(7, 4)), Objects(BaseMapPlanner.Generate(8, 4)));
        }

        [Test]
        public void ShockGrenade_NeverLeavesTheGateRoom_AndTheSquadStartsOutOfItsReach()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                MapLayout layout = BaseMapPlanner.Generate(seed, 6);
                Vector2Int arrival = BaseMapPlanner.GetArrivalCell(layout);
                int room = layout.GetStructureAt(arrival.x, arrival.y);
                for (int dz = -BaseDefenseRules.ShockRadius; dz <= BaseDefenseRules.ShockRadius; dz++)
                {
                    for (int dx = -BaseDefenseRules.ShockRadius; dx <= BaseDefenseRules.ShockRadius; dx++)
                    {
                        Assert.AreEqual(room, layout.GetStructureAt(arrival.x + dx, arrival.y + dz), "le rayon ne traverse pas les murs");
                    }
                }
                foreach (Vector2Int cell in layout.StartCells)
                {
                    Assert.AreNotEqual(room, layout.GetStructureAt(cell.x, cell.y), "l'équipe se place hors de la salle de la porte");
                }
            }
        }

        private static string Objects(MapLayout layout)
        {
            var text = new System.Text.StringBuilder();
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    text.Append(layout.GetObject(x, z));
                }
            }
            return text.ToString();
        }

        private static HashSet<Vector2Int> Reach(MapLayout layout, Vector2Int start)
        {
            var seen = new HashSet<Vector2Int> { start };
            var frontier = new Queue<Vector2Int>();
            frontier.Enqueue(start);
            while (frontier.Count > 0)
            {
                Vector2Int current = frontier.Dequeue();
                foreach (CardinalDirection side in Enum.GetValues(typeof(CardinalDirection)))
                {
                    (int dx, int dz) = MapLayout.GetOffset(side);
                    var next = current + new Vector2Int(dx, dz);
                    EdgeKind edge = layout.GetEdge(current.x, current.y, side).Kind;
                    if (layout.IsInside(next.x, next.y) && edge != EdgeKind.Wall && edge != EdgeKind.Window
                        && layout.GetObject(next.x, next.y) == MapLayout.EmptySymbol && !layout.IsGateFootprint(next.x, next.y) && seen.Add(next))
                    {
                        frontier.Enqueue(next);
                    }
                }
            }
            return seen;
        }

        // ------------------------------------------------------------------
        // Mission
        // ------------------------------------------------------------------

        [Test]
        public void MissionPlan_IsAlwaysInsideTheBase()
        {
            MissionPlan plan = MissionPlanner.CreatePlanFromDescription("Marais brumeux.", false, 5, MissionType.BaseDefense);
            Assert.AreEqual(EnvironmentChoice.Base, plan.environmentId);
            Assert.AreEqual(TimeOfDay.Day, plan.timeOfDay);
            Assert.AreEqual(LiquidKind.None, plan.liquid);
            Assert.IsFalse(plan.misty);
            CollectionAssert.DoesNotContain(MissionTypeRules.All, MissionType.BaseDefense);
            Assert.AreEqual("Défense de la base", MissionTypeRules.GetName(MissionType.BaseDefense));
            Assert.AreEqual(0, MissionTypeRules.GetTurnLimit(MissionType.BaseDefense, 40));
        }

        [Test]
        public void Waves_AreThreeThenFour_AndTheDeviceIsStrongerLater()
        {
            Assert.AreEqual(3, ReinforcementRules.GetWaveCount(MissionType.BaseDefense, 1));
            Assert.AreEqual(3, ReinforcementRules.GetWaveCount(MissionType.BaseDefense, 5));
            Assert.AreEqual(4, ReinforcementRules.GetWaveCount(MissionType.BaseDefense, 8));
            Assert.Greater(BaseDefenseRules.GetDeviceHealth(8), BaseDefenseRules.GetDeviceHealth(1));
        }

        [Test]
        public void MissionEnd_IsAVictoryWhenEveryWaveIsBeaten_EvenWithoutTheDevice()
        {
            var status = new MissionStatus { Type = MissionType.BaseDefense, SoldiersInField = 2, EnemiesAlive = 3, ObjectiveFailed = true };
            Assert.AreEqual(MissionOutcome.InProgress, MissionRules.Evaluate(status, out _));
            status.EnemiesAlive = 0;
            Assert.AreEqual(MissionOutcome.Victory, MissionRules.Evaluate(status, out MissionEndReason reason));
            Assert.AreEqual(MissionEndReason.ZoneSecured, reason);
            Assert.IsTrue(MissionRules.IsDownedSoldierSaved(status, false));
            status.EnemiesAlive = 1;
            status.SoldiersInField = 0;
            Assert.AreEqual(MissionOutcome.Defeat, MissionRules.Evaluate(status, out reason));
            Assert.AreEqual(MissionEndReason.SquadLost, reason);
            foreach (MissionEndReason value in Enum.GetValues(typeof(MissionEndReason)))
            {
                Assert.AreEqual(value == MissionEndReason.None, MissionEndText.GetSentence(MissionType.BaseDefense, value).Length == 0, value.ToString());
            }
        }

        /// <summary>
        /// Un ennemi derrière un mur : à vol d'oiseau il est au plus près et resterait là ; la distance de marche le fait contourner.
        /// </summary>
        [Test]
        public void ApproachField_LeadsAroundAWall()
        {
            var grid = new TacticalGrid(7, 5, 1f, Vector3.zero, 0.6f);
            for (int x = 0; x < 7; x++)
            {
                for (int z = 0; z < 5; z++)
                {
                    bool wall = z == 2 && x < 6; // passage seulement par la colonne 6
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, wall));
                }
            }
            var field = new ApproachField();
            Assert.IsFalse(field.Compute(grid, new List<GridPosition>()), "aucun soldat connu");
            Assert.IsTrue(field.Compute(grid, new[] { new GridPosition(1, 4) }));
            Assert.AreEqual(0, field.GetDistance(new GridPosition(1, 4)));
            Assert.AreEqual(5, field.GetDistance(new GridPosition(6, 4)));
            Assert.AreEqual(9, field.GetDistance(new GridPosition(6, 0)));
            Assert.AreEqual(13, field.GetDistance(new GridPosition(1, 1)), "juste derrière le mur : 5 + 3 + 5 cases à pied");
            Assert.AreEqual(ApproachField.Unreachable, field.GetDistance(new GridPosition(1, 2)), "dans le mur");
            field.Compute(grid, new[] { new GridPosition(1, 4), new GridPosition(1, 0) });
            Assert.AreEqual(1, field.GetDistance(new GridPosition(1, 1)), "le soldat le plus proche");
        }

        [Test]
        public void Guards_HaveDifferentNames_AlwaysTheSameForAMission()
        {
            List<string> names = BaseDefenseRules.CreateGuardNames(4, 99, null);
            CollectionAssert.AllItemsAreUnique(names);
            CollectionAssert.AreEqual(names, BaseDefenseRules.CreateGuardNames(4, 99, null));
            foreach (string name in names)
            {
                StringAssert.StartsWith("Garde ", name);
                Assert.Greater(name.Length, 7);
            }
        }
    }
}
