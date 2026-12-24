using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests en mode Play (étape 40) : la scène de mission CombatTest est vraiment lancée et l'on vérifie la carte construite
    /// au lancement (grille, porte des étoiles), les soldats et les ennemis. Un message d'erreur dans la Console fait échouer le test.
    /// La partie de campagne utilisée est une partie d'essai en mémoire : rien n'est écrit dans le dossier des sauvegardes.
    /// </summary>
    public sealed class MissionMapPlayModeTests
    {
        private const string MissionScene = "CombatTest";

        [TearDown]
        public void TearDown()
        {
            MissionMapBuilder.PlanOverrideForTests = null;
            MissionMapBuilder.SiteOverrideForTests = null;
            CampaignSession.End();
        }

        [UnityTest]
        public IEnumerator GeneratedMap_IsBuiltAtLaunch_WithTheSquadAtTheGate_AndTheEnemiesInTheirGroups()
        {
            MissionMapBuilder.PlanOverrideForTests = MissionPlanner.CreatePlan(null, false, 4242);
            yield return LoadMission();

            MissionMapBuilder builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            Assert.IsNotNull(builder, "MissionMapBuilder absent de la scène");
            Assert.IsFalse(builder.UsesTestMap);
            Assert.AreEqual(4242, builder.Seed);
            MapLayout layout = builder.Layout;
            TacticalGrid grid = Object.FindAnyObjectByType<GridManager>().Grid;
            Assert.AreEqual(layout.Width, grid.Width);
            Assert.AreEqual(layout.Depth, grid.Depth);
            CollectionAssert.Contains(MissionMapRules.EliminationSides, layout.Width);

            // Soldats hors campagne : Alpha Soldat, Bravo Scientifique, Charlie Jaffa (7 points de vie), Delta Archéologue.
            List<Unit> soldiers = FindUnits(UnitTeam.Player);
            Assert.AreEqual(4, soldiers.Count);
            foreach (Unit soldier in soldiers)
            {
                AssertPlacedOnItsCell(soldier, grid);
                Assert.IsTrue(layout.IsDeploymentCell(soldier.GridPosition.X, soldier.GridPosition.Z), soldier.DisplayName + " hors de la zone d'arrivée");
            }
            Assert.AreEqual(7, soldiers.Find(soldier => soldier.DisplayName == "Charlie").GetComponent<Health>().Max);

            // Ennemis : un par position du plan, avec les points de vie de leur type et leur groupe d'alerte.
            List<Unit> enemies = FindUnits(UnitTeam.Enemy);
            Assert.AreEqual(layout.EnemyStarts.Count, enemies.Count);
            Assert.GreaterOrEqual(enemies.Count, 6);
            var groups = new HashSet<int>();
            foreach (Unit enemy in enemies)
            {
                AssertPlacedOnItsCell(enemy, grid);
                EnemyTypeData type = enemy.GetComponent<UnitEnemyType>().Data;
                Assert.IsNotNull(type, enemy.DisplayName + " sans type");
                Assert.AreEqual(type.MaxHealth, enemy.GetComponent<Health>().Max, enemy.DisplayName);
                StringAssert.StartsWith(type.DisplayName, enemy.DisplayName);
                groups.Add(enemy.GetComponent<EnemyGroupMember>().GroupId);
            }
            Assert.GreaterOrEqual(groups.Count, 3);

            // Porte des étoiles : ouverte pendant l'arrivée ; ses 7 cases sont bloquées (bas de l'anneau : couverture partielle).
            Assert.IsTrue(Object.FindAnyObjectByType<TurnManager>().IsDeployment);
            StargateView gate = Object.FindAnyObjectByType<StargateView>();
            Assert.IsNotNull(gate, "porte des étoiles absente");
            Assert.IsTrue(gate.IsOpen);
            for (int offset = -MapLayout.GateHalfWidth; offset <= MapLayout.GateHalfWidth; offset++)
            {
                GridCell cell = grid.GetCell(GateCell(layout, offset));
                Assert.IsFalse(cell.IsWalkable, $"case {offset} de la porte praticable");
                Assert.AreEqual(Mathf.Abs(offset) <= 1 ? CoverLevel.Partial : CoverLevel.Full, cell.ObstacleCover, $"couverture de la case {offset} de la porte");
            }
            Assert.IsTrue(layout.HasDialDevice);
            Assert.IsFalse(grid.GetCell(new GridPosition(layout.DialDeviceCell.x, layout.DialDeviceCell.y)).IsWalkable, "DHD praticable");
        }

        [UnityTest]
        public IEnumerator TestMap_IsBuiltAtLaunch_WithItsSoldiersAndEnemiesWhereThePlanPutsThem()
        {
            MissionMapBuilder.PlanOverrideForTests = MissionPlanner.CreatePlan(null, true, 0);
            yield return LoadMission();

            MissionMapBuilder builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            Assert.IsTrue(builder.UsesTestMap);
            MapLayout layout = builder.Layout;
            TacticalGrid grid = Object.FindAnyObjectByType<GridManager>().Grid;
            Assert.AreEqual(layout.Width, grid.Width);
            Assert.AreEqual(layout.Depth, grid.Depth);

            List<Unit> soldiers = FindUnits(UnitTeam.Player);
            Assert.AreEqual(layout.SoldierStarts.Count, soldiers.Count);
            foreach (SoldierStart start in layout.SoldierStarts)
            {
                Assert.IsTrue(grid.GetCell(new GridPosition(start.X, start.Z)).IsOccupied, $"position de départ {start.Number} vide");
            }
            List<Unit> enemies = FindUnits(UnitTeam.Enemy);
            Assert.AreEqual(layout.EnemyStarts.Count, enemies.Count);
            foreach (EnemyStart start in layout.EnemyStarts)
            {
                Assert.IsTrue(grid.GetCell(new GridPosition(start.X, start.Z)).IsOccupied, $"position de l'ennemi '{start.Letter}' vide");
            }
            Assert.IsNull(Object.FindAnyObjectByType<StargateView>(), "la carte de test n'a pas de porte");
        }

        [UnityTest]
        public IEnumerator CampaignMission_PlaysTheSentSoldiers_OnTheMapOfTheMissionSeed()
        {
            // Partie d'essai (numéro de campagne 0) : jamais écrite sur le disque.
            var state = new CampaignState();
            state.soldiers.Add(new SoldierRecord { id = 1, name = "Essai Un", classId = "Class_Jaffa" });
            state.soldiers.Add(new SoldierRecord { id = 2, name = "Essai Deux", classId = "Class_Archeologue" });
            CampaignSession.Begin(state);
            CampaignSession.BeginMission(new[] { 1, 2 }, "TEST", MissionScene, MissionPlanner.CreatePlan(null, false, 999));
            yield return LoadMission();

            MissionMapBuilder builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            Assert.IsFalse(builder.UsesTestMap);
            Assert.AreEqual(999, builder.Seed);
            Assert.AreEqual(2, builder.Layout.SoldierStarts.Count);
            Assert.IsTrue(Object.FindAnyObjectByType<CampaignMissionBridge>().IsCampaignMission);

            List<Unit> soldiers = FindUnits(UnitTeam.Player);
            Assert.AreEqual(2, soldiers.Count);
            Unit jaffa = soldiers.Find(soldier => soldier.DisplayName.Contains("Essai Un"));
            Assert.IsNotNull(jaffa, "soldat « Essai Un » absent");
            Assert.AreEqual(7, jaffa.GetComponent<Health>().Max);
            Assert.IsNotNull(soldiers.Find(soldier => soldier.DisplayName.Contains("Essai Deux")), "soldat « Essai Deux » absent");
        }

        [UnityTest]
        public IEnumerator GeneratedVillage_IsBuilt_AndTheGridKnowsItsWallsDoorsRoofsAndLadders()
        {
            MissionMapBuilder.PlanOverrideForTests = MissionPlanner.CreatePlan(null, false, 5150);
            MissionMapBuilder.SiteOverrideForTests = SiteKind.Village;
            yield return LoadMission();

            MapLayout layout = Object.FindAnyObjectByType<MissionMapBuilder>().Layout;
            Assert.AreEqual(SiteKind.Village, layout.Site);
            Assert.Greater(layout.Structures.Count, 2);
            TacticalGrid grid = Object.FindAnyObjectByType<GridManager>().Grid;

            // Chaque côté du plan (mur, muret, fenêtre, porte) est retrouvé par le scan de la scène construite.
            IGridDoor firstDoor = null;
            GridPosition doorFrom = default, doorTo = default;
            int edgeCount = 0;
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    foreach (CardinalDirection side in new[] { CardinalDirection.North, CardinalDirection.East })
                    {
                        MapEdge planned = layout.GetEdge(x, z, side);
                        (int dx, int dz) = MapLayout.GetOffset(side);
                        if (planned.Kind == EdgeKind.None || !layout.IsInside(x + dx, z + dz))
                        {
                            continue;
                        }
                        var from = new GridPosition(x, z);
                        var to = new GridPosition(x + dx, z + dz);
                        Assert.IsTrue(grid.TryGetEdgeBetween(from, to, out CellEdge scanned));
                        Assert.AreEqual(planned.Kind, scanned.Kind, $"côté entre {from} et {to}");
                        edgeCount++;
                        if (planned.Kind == EdgeKind.Door)
                        {
                            Assert.IsNotNull(scanned.Door, $"porte sans battant entre {from} et {to}");
                            if (firstDoor == null)
                            {
                                firstDoor = scanned.Door;
                                doorFrom = from;
                                doorTo = to;
                            }
                        }
                    }
                }
            }
            Assert.Greater(edgeCount, 40);
            Assert.IsNotNull(firstDoor, "village sans porte");

            // Toits plats : un étage au-dessus de chaque maison, à la hauteur de la dalle ; échelles reliées.
            int roofs = 0;
            foreach (MapStructure structure in layout.Structures)
            {
                if (structure.Roof == RoofKind.Flat)
                {
                    roofs++;
                    var corner = new GridPosition(structure.Area.xMin, structure.Area.yMin, 1);
                    Assert.IsTrue(grid.TryGetCell(corner, out GridCell roofCell), $"toit absent en {corner}");
                    Assert.AreEqual(layout.GetLevel(corner.X, corner.Z) + structure.WallHeight, roofCell.SurfaceHeight, 0.05f);
                }
                if (structure.HasLadder)
                {
                    (int dx, int dz) = MapLayout.GetOffset(structure.LadderSide);
                    var bottom = new GridPosition(structure.LadderCell.x, structure.LadderCell.y);
                    var top = new GridPosition(structure.LadderCell.x + dx, structure.LadderCell.y + dz, 1);
                    Assert.IsTrue(grid.AreLinked(bottom, top), $"échelle absente entre {bottom} et {top}");
                }
            }
            Assert.AreEqual(roofs, RoofSection.ActiveRoofs.Count, "un toit dans la scène par maison");
            Assert.IsNotNull(Object.FindAnyObjectByType<RoofVisibilityController>(), "pas de contrôleur des toits");

            // Une porte s'ouvre : plus rien entre ses deux cases, on passe toujours.
            firstDoor.Open();
            yield return null;
            Assert.IsTrue(grid.TryGetEdgeBetween(doorFrom, doorTo, out CellEdge opened));
            Assert.AreEqual(EdgeKind.None, opened.Kind);
            Assert.IsTrue(grid.CanMoveBetween(doorFrom, doorTo) || !grid.GetCell(doorTo).IsWalkable || !grid.GetCell(doorFrom).IsWalkable);
        }

        private static IEnumerator LoadMission()
        {
            AsyncOperation loading = SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            while (!loading.isDone)
            {
                yield return null;
            }
            // Start des composants, puis une image de jeu.
            yield return null;
            yield return null;
        }

        private static List<Unit> FindUnits(UnitTeam team)
        {
            var units = new List<Unit>();
            foreach (Unit unit in Object.FindObjectsByType<Unit>())
            {
                if (unit.Team == team)
                {
                    units.Add(unit);
                }
            }
            return units;
        }

        private static void AssertPlacedOnItsCell(Unit unit, TacticalGrid grid)
        {
            Assert.IsTrue(unit.IsPlacedOnGrid, unit.DisplayName + " n'est pas sur la grille");
            Assert.AreSame(unit, grid.GetCell(unit.GridPosition).Occupant, unit.DisplayName + " n'occupe pas sa case");
        }

        /// <summary>Case de la rangée de la porte, à offset cases de son centre.</summary>
        private static GridPosition GateCell(MapLayout layout, int offset)
        {
            bool facesNorthOrSouth = layout.GateFacing == CardinalDirection.North || layout.GateFacing == CardinalDirection.South;
            return facesNorthOrSouth
                ? new GridPosition(layout.GateCell.x + offset, layout.GateCell.y)
                : new GridPosition(layout.GateCell.x, layout.GateCell.y + offset);
        }
    }
}
