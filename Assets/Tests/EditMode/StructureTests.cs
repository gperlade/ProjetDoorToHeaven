using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Bâtiments (étape 40b) : murs fins entre les cases (passage et couverture), toits praticables reliés par des échelles,
    /// construction dans la scène lue par le scan de la grille (murs, porte, fenêtre, toit, parapet, échelle),
    /// et sites des cartes générées (les 5 sortes, chemins, garde du site, toutes les cases accessibles).
    /// </summary>
    public sealed class StructureTests
    {
        private static readonly SiteKind[] AllSites =
            { SiteKind.Village, SiteKind.RuinedTemple, SiteKind.Temple, SiteKind.JaffaCamp, SiteKind.EarthOutpost,
              SiteKind.NaquadahMine, SiteKind.Pyramid, SiteKind.Fortress };

        private static readonly CardinalDirection[] Sides =
            { CardinalDirection.North, CardinalDirection.East, CardinalDirection.South, CardinalDirection.West };

        // ------------------------------------------------------------------
        // Grille : murs, couverture, étages, échelles
        // ------------------------------------------------------------------

        /// <summary>Grille plate (hauteur 0) sans obstacle.</summary>
        private static TacticalGrid FlatGrid(int width, int depth)
        {
            var grid = new TacticalGrid(width, depth, 1f, Vector3.zero, MapGenerator.MaxStepHeight);
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, false));
                }
            }
            return grid;
        }

        private static void SetEdge(TacticalGrid grid, GridPosition cell, int direction, EdgeKind kind)
        {
            grid.GetCell(cell).SetEdge(direction, new CellEdge(kind, CellEdge.GetDefaultCover(kind)));
        }

        [Test]
        public void Edges_WallLowWallAndWindow_BlockTheWay_ButADoorIsCrossed()
        {
            var left = new GridPosition(0, 0);
            var right = new GridPosition(1, 0);
            foreach (EdgeKind kind in new[] { EdgeKind.Wall, EdgeKind.LowWall, EdgeKind.Window, EdgeKind.Door })
            {
                // Le côté n'est posé que sur une des deux cases : il compte dans les deux sens.
                TacticalGrid grid = FlatGrid(2, 1);
                SetEdge(grid, left, 1, kind); // est
                bool crossed = kind == EdgeKind.Door;
                Assert.AreEqual(crossed, grid.CanMoveBetween(left, right), $"{kind} de gauche à droite");
                Assert.AreEqual(crossed, grid.CanMoveBetween(right, left), $"{kind} de droite à gauche");
                Assert.IsTrue(grid.TryGetEdgeBetween(right, left, out CellEdge edge));
                Assert.AreEqual(kind, edge.Kind, "le côté est vu depuis la case voisine");
            }
        }

        [Test]
        public void Edges_GiveCover_OnlyAgainstAShooterOnTheirSide()
        {
            var target = new GridPosition(2, 2);
            var shooterWest = new GridPosition(0, 2);
            var shooterEast = new GridPosition(4, 2);

            TacticalGrid grid = FlatGrid(5, 5);
            SetEdge(grid, target, 3, EdgeKind.LowWall); // ouest
            Assert.AreEqual(CoverLevel.Partial, CoverEvaluator.GetCover(grid, target, shooterWest), "muret face au tireur");
            Assert.AreEqual(CoverLevel.None, CoverEvaluator.GetCover(grid, target, shooterEast), "muret dans le dos");

            grid = FlatGrid(5, 5);
            SetEdge(grid, new GridPosition(1, 2), 1, EdgeKind.Wall); // le mur est posé sur la case voisine, côté est
            Assert.AreEqual(CoverLevel.Full, CoverEvaluator.GetCover(grid, target, shooterWest), "mur posé du côté de la voisine");

            grid = FlatGrid(5, 5);
            SetEdge(grid, target, 3, EdgeKind.Window);
            Assert.AreEqual(CoverLevel.Partial, CoverEvaluator.GetCover(grid, target, shooterWest), "fenêtre");

            grid = FlatGrid(5, 5);
            SetEdge(grid, target, 3, EdgeKind.Door);
            Assert.AreEqual(CoverLevel.Full, CoverEvaluator.GetCover(grid, target, shooterWest), "porte fermée");
        }

        /// <summary>Grille 6 × 3 avec un toit (hauteur 3) sur les colonnes x = 3 à 5, et une échelle de (2, 1) au toit en (3, 1).</summary>
        private static TacticalGrid GridWithRoof(bool withLadder)
        {
            TacticalGrid grid = FlatGrid(6, 3);
            for (int z = 0; z < 3; z++)
            {
                for (int x = 3; x < 6; x++)
                {
                    grid.SetCell(new GridCell(new GridPosition(x, z, 1), true, 3f, false));
                }
            }
            if (withLadder)
            {
                grid.AddLink(new GridPosition(2, 1), new GridPosition(3, 1, 1));
            }
            return grid;
        }

        [Test]
        public void Ladder_LeadsFromTheGroundToTheRoof_ForOneStep()
        {
            var pathfinder = new GridPathfinder();
            var start = new GridPosition(0, 1);

            ReachableArea withoutLadder = pathfinder.ComputeReachableArea(GridWithRoof(false), start, 20, 1);
            Assert.IsFalse(withoutLadder.IsReachable(new GridPosition(3, 1, 1)), "pas d'échelle : le toit est trop haut");
            Assert.IsTrue(withoutLadder.IsReachable(new GridPosition(4, 1)), "le sol sous le toit reste accessible");

            ReachableArea area = pathfinder.ComputeReachableArea(GridWithRoof(true), start, 20, 1);
            Assert.AreEqual(3, area.GetDistance(new GridPosition(3, 1, 1)), "deux pas jusqu'au pied de l'échelle, un pour monter");
            Assert.AreEqual(5, area.GetDistance(new GridPosition(5, 1, 1)));
            Assert.AreEqual(4, area.GetDistance(new GridPosition(4, 1)), "on passe toujours sous le toit");

            var path = new List<GridPosition>();
            Assert.IsTrue(area.TryGetPath(new GridPosition(5, 2, 1), path));
            CollectionAssert.Contains(path, new GridPosition(2, 1), "le chemin passe par le pied de l'échelle");
        }

        [Test]
        public void Ladder_BothEnds_SeeAndReachEachOther()
        {
            // Un mur entre les deux cases : sans l'échelle, personne ne se voit (étape 109).
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetPositionAndRotation(new Vector3(3f, 1.5f, 1.5f), Quaternion.identity);
            wall.transform.localScale = new Vector3(0.2f, 4f, 3f);
            Physics.SyncTransforms();
            GridPosition foot = new GridPosition(2, 1), top = new GridPosition(3, 1, 1);
            try
            {
                Assert.IsFalse(TargetFinder.CanSeeFrom(GridWithRoof(false), foot, top, 20f, ~0));
                TacticalGrid grid = GridWithRoof(true);
                Assert.IsTrue(TargetFinder.CanSeeFrom(grid, foot, top, 20f, ~0));
                Assert.IsTrue(TargetFinder.CanSeeFrom(grid, top, foot, 20f, ~0));
                Assert.IsFalse(TargetFinder.CanSeeFrom(grid, foot, new GridPosition(4, 1, 1), 20f, ~0), "seulement le bout de l'échelle");
                Assert.IsTrue(MeleeRules.CanReach(grid, foot, top));
                Assert.IsFalse(MeleeRules.CanReach(GridWithRoof(false), foot, top), "le toit est trop haut");
            }
            finally
            {
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void WorldToGrid_ChoosesTheRoof_AboveHalfItsHeight()
        {
            TacticalGrid grid = GridWithRoof(false);
            Assert.AreEqual(new GridPosition(4, 1), grid.WorldToGrid(new Vector3(4.5f, 0.1f, 1.5f)));
            Assert.AreEqual(new GridPosition(4, 1), grid.WorldToGrid(new Vector3(4.5f, 1.4f, 1.5f)));
            Assert.AreEqual(new GridPosition(4, 1, 1), grid.WorldToGrid(new Vector3(4.5f, 3.05f, 1.5f)));
            Assert.AreEqual(new GridPosition(1, 1), grid.WorldToGrid(new Vector3(1.5f, 3.05f, 1.5f)), "pas de toit : toujours le sol");
            Assert.AreEqual(new GridPosition(4, 1, 1), grid.WorldToGrid(grid.GridToWorld(new GridPosition(4, 1, 1))));
        }

        [Test]
        public void MapLayout_Edge_IsSharedByTheTwoCells_AndOnlyLowWallsCanBeDestroyed()
        {
            MapLayout layout = MapLayout.CreateEmpty(4, 4);
            layout.SetEdge(1, 1, CardinalDirection.North, EdgeKind.Wall, StructureStyle.Stone);
            layout.SetEdge(2, 2, CardinalDirection.West, EdgeKind.LowWall, StructureStyle.Sandbags, -1, destructible: true);
            layout.SetEdge(3, 3, CardinalDirection.South, EdgeKind.Window, StructureStyle.Stone, -1, destructible: true);

            Assert.AreEqual(EdgeKind.Wall, layout.GetEdge(1, 2, CardinalDirection.South).Kind);
            Assert.AreEqual(EdgeKind.LowWall, layout.GetEdge(1, 2, CardinalDirection.East).Kind);
            Assert.IsTrue(layout.GetEdge(1, 2, CardinalDirection.East).IsDestructible);
            Assert.IsFalse(layout.GetEdge(3, 2, CardinalDirection.North).IsDestructible, "une fenêtre n'est pas destructible");
            Assert.IsTrue(layout.IsEdgeBlocking(1, 1, 0, 1));
            Assert.IsFalse(layout.IsEdgeBlocking(1, 1, 1, 0));
            Assert.AreEqual(1, layout.CountEdges(EdgeKind.Wall));
            Assert.AreEqual(1, layout.CountEdges(EdgeKind.LowWall));
            Assert.AreEqual(1, layout.CountEdges(EdgeKind.Window));
        }

        // ------------------------------------------------------------------
        // Construction dans la scène, lue par le scan
        // ------------------------------------------------------------------

        [Test]
        public void BuiltHouse_IsReadByTheScan_WallsDoorWindowRoofParapetAndLadder()
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            int obstacleLayer = LayerMask.NameToLayer("Obstacle");
            if (groundLayer < 0 || obstacleLayer < 0)
            {
                Assert.Ignore("Calques « Ground » et « Obstacle » absents du projet.");
            }

            // Maison 3 × 3 (x et z de 3 à 5), toit plat à 3 m avec parapet, échelle contre le mur ouest depuis (2, 4).
            MapLayout layout = MapLayout.CreateEmpty(10, 10);
            var house = new MapStructure
            {
                Area = new RectInt(3, 3, 3, 3), Style = StructureStyle.Stone, Roof = RoofKind.Flat, WallHeight = 3f, HasParapet = true,
                HasLadder = true, LadderCell = new Vector2Int(2, 4), LadderSide = CardinalDirection.East
            };
            int index = layout.AddStructure(house);
            for (int i = 3; i < 6; i++)
            {
                layout.SetEdge(i, 3, CardinalDirection.South, i == 4 ? EdgeKind.Door : EdgeKind.Wall, StructureStyle.Stone, index);
                layout.SetEdge(i, 5, CardinalDirection.North, i == 4 ? EdgeKind.Window : EdgeKind.Wall, StructureStyle.Stone, index);
                layout.SetEdge(3, i, CardinalDirection.West, EdgeKind.Wall, StructureStyle.Stone, index);
                layout.SetEdge(5, i, CardinalDirection.East, EdgeKind.Wall, StructureStyle.Stone, index);
            }
            layout.SetEdge(7, 7, CardinalDirection.North, EdgeKind.LowWall, StructureStyle.Sandbags, -1, destructible: true);

            var before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            var kit = ScriptableObject.CreateInstance<StructureKitData>();
            try
            {
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.layer = groundLayer;
                ground.transform.position = new Vector3(5f, -0.5f, 5f);
                ground.transform.localScale = new Vector3(10f, 1f, 10f);
                StructureBuilder.Build(layout, kit, groundLayer, obstacleLayer, 7);
                var manager = new GameObject("Grid").AddComponent<GridManager>();
                manager.Configure(10, 10, 1f, Vector3.zero, 1 << groundLayer, 1 << obstacleLayer);
                manager.Scan();
                TacticalGrid grid = manager.Grid;

                // Murs : on ne passe pas ; fenêtre : on ne passe pas, couverture partielle ; porte : on passe.
                AssertEdge(grid, new GridPosition(2, 4), new GridPosition(3, 4), EdgeKind.Wall);
                AssertEdge(grid, new GridPosition(5, 4), new GridPosition(6, 4), EdgeKind.Wall);
                AssertEdge(grid, new GridPosition(4, 5), new GridPosition(4, 6), EdgeKind.Window);
                AssertEdge(grid, new GridPosition(4, 3), new GridPosition(4, 2), EdgeKind.Door);
                AssertEdge(grid, new GridPosition(4, 4), new GridPosition(4, 3), EdgeKind.None);
                AssertEdge(grid, new GridPosition(7, 7), new GridPosition(7, 8), EdgeKind.LowWall);
                Assert.IsFalse(grid.CanMoveBetween(new GridPosition(2, 4), new GridPosition(3, 4)));
                Assert.IsFalse(grid.CanMoveBetween(new GridPosition(4, 5), new GridPosition(4, 6)));
                Assert.IsTrue(grid.CanMoveBetween(new GridPosition(4, 2), new GridPosition(4, 3)));
                Assert.AreEqual(CoverLevel.Partial, CoverEvaluator.GetCover(grid, new GridPosition(4, 5), new GridPosition(4, 9)), "fenêtre");
                Assert.AreEqual(CoverLevel.Full, CoverEvaluator.GetCover(grid, new GridPosition(3, 4), new GridPosition(0, 4)), "mur");
                for (int x = 0; x < 10; x++)
                {
                    for (int z = 0; z < 10; z++)
                    {
                        Assert.IsTrue(grid.GetCell(new GridPosition(x, z)).IsWalkable, $"les murs fins n'occupent aucune case ({x}, {z})");
                    }
                }

                // Toit : un étage au-dessus des 9 cases, à 3 m ; parapet (muret) sur le pourtour, sauf au débouché de l'échelle.
                for (int x = 0; x < 10; x++)
                {
                    for (int z = 0; z < 10; z++)
                    {
                        Assert.AreEqual(house.Contains(x, z), grid.HasUpperLevel(x, z), $"étage en ({x}, {z})");
                    }
                }
                Assert.AreEqual(3f, grid.GetCell(new GridPosition(4, 4, 1)).SurfaceHeight, 0.01f);
                Assert.IsTrue(grid.GetCell(new GridPosition(4, 4, 1)).IsWalkable);
                AssertEdge(grid, new GridPosition(5, 4, 1), new GridPosition(6, 4, 1), EdgeKind.LowWall);
                AssertEdge(grid, new GridPosition(4, 5, 1), new GridPosition(4, 6, 1), EdgeKind.LowWall);
                AssertEdge(grid, new GridPosition(3, 4, 1), new GridPosition(2, 4, 1), EdgeKind.None);
                AssertEdge(grid, new GridPosition(3, 3, 1), new GridPosition(2, 3, 1), EdgeKind.LowWall);

                // Échelle : du pied du mur au toit.
                Assert.IsTrue(grid.AreLinked(new GridPosition(2, 4), new GridPosition(3, 4, 1)), "échelle absente de la grille");
                var area = new GridPathfinder().ComputeReachableArea(grid, new GridPosition(0, 0), 40, 1);
                Assert.IsTrue(area.IsReachable(new GridPosition(5, 5, 1)), "toit accessible par l'échelle");
                Assert.IsTrue(area.IsReachable(new GridPosition(4, 4)), "intérieur accessible par la porte");

                // La porte s'ouvre : plus rien entre les deux cases.
                Assert.IsTrue(grid.TryGetClosedDoorBetween(new GridPosition(4, 2), new GridPosition(4, 3), out IGridDoor door));
                // Des deux côtés de la porte, on peut l'ouvrir sans la franchir (étape 50) ; plus loin, non.
                Assert.IsTrue(InteractionRules.TryFindClosedDoor(grid, new GridPosition(4, 2), out IGridDoor outside));
                Assert.IsTrue(InteractionRules.TryFindClosedDoor(grid, new GridPosition(4, 3), out IGridDoor inside));
                Assert.AreSame(outside, inside);
                Assert.IsFalse(InteractionRules.TryFindClosedDoor(grid, new GridPosition(4, 1), out _));
                Assert.IsFalse(InteractionRules.TryFindClosedDoor(grid, new GridPosition(4, 2), out _, UnitTeam.Player), "personne derrière");
                door.Open();
                Assert.IsTrue(door.IsOpen);
                Assert.IsFalse(InteractionRules.TryFindClosedDoor(grid, new GridPosition(4, 2), out _));
                AssertEdge(grid, new GridPosition(4, 3), new GridPosition(4, 2), EdgeKind.None);
                Assert.IsFalse(grid.TryGetClosedDoorBetween(new GridPosition(4, 2), new GridPosition(4, 3), out _));
            }
            finally
            {
                foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (!before.Contains(root))
                    {
                        Object.DestroyImmediate(root);
                    }
                }
                Object.DestroyImmediate(kit);
            }
        }

        [Test]
        public void Scan_TallReliefBlock_IsOneFloorOnItsTop_NotAGroundUnderARoof()
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            int obstacleLayer = LayerMask.NameToLayer("Obstacle");
            if (groundLayer < 0 || obstacleLayer < 0)
            {
                Assert.Ignore("Calques « Ground » et « Obstacle » absents du projet.");
            }

            var before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            try
            {
                // Sol à 0 sur 3 × 1 cases, bloc plein de 3 m de haut sur la case du milieu (il recouvre le sol).
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.layer = groundLayer;
                ground.transform.position = new Vector3(1.5f, -0.5f, 0.5f);
                ground.transform.localScale = new Vector3(3f, 1f, 1f);
                GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.layer = groundLayer;
                block.transform.position = new Vector3(1.5f, 1.5f, 0.5f);
                block.transform.localScale = new Vector3(1f, 3f, 1f);
                var manager = new GameObject("Grid").AddComponent<GridManager>();
                manager.Configure(3, 1, 1f, Vector3.zero, 1 << groundLayer, 1 << obstacleLayer);
                manager.Scan();

                TacticalGrid grid = manager.Grid;
                Assert.IsFalse(grid.HasUpperLevel(1, 0), "le dessus du bloc n'est pas un toit");
                Assert.AreEqual(3f, grid.GetCell(new GridPosition(1, 0)).SurfaceHeight, 0.01f, "la case est sur le bloc");
                Assert.AreEqual(0f, grid.GetCell(new GridPosition(0, 0)).SurfaceHeight, 0.01f);
            }
            finally
            {
                foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (!before.Contains(root))
                    {
                        Object.DestroyImmediate(root);
                    }
                }
            }
        }

        private static void AssertEdge(TacticalGrid grid, GridPosition from, GridPosition to, EdgeKind expected)
        {
            Assert.IsTrue(grid.TryGetEdgeBetween(from, to, out CellEdge edge), $"pas de côté entre {from} et {to}");
            Assert.AreEqual(expected, edge.Kind, $"côté entre {from} et {to}");
        }

        // ------------------------------------------------------------------
        // Sites des cartes générées
        // ------------------------------------------------------------------

        private static MapGenerationSettings Settings(SiteKind site, int width = 48, int depth = 48)
        {
            var settings = new MapGenerationSettings { Width = width, Depth = depth, SquadSize = 4, Site = site, IsolatedStructureCount = 5 };
            settings.EnemyGroups.Add(new[] { "officier", "jaffa", "jaffa" });
            settings.EnemyGroups.Add(new[] { "jaffa", "zat" });
            settings.EnemyGroups.Add(new[] { "jaffa", "jaffa" });
            return settings;
        }

        /// <summary>
        /// Grille construite d'après le plan comme le ferait le scan : hauteurs, obstacles, eau et lave (étape 40c), côtés des cases,
        /// toits plats (un étage au-dessus du bâtiment) et échelles. Utilisée aussi par EnvironmentTests.
        /// </summary>
        internal static TacticalGrid BuildGrid(MapLayout layout)
        {
            var grid = new TacticalGrid(layout.Width, layout.Depth, 1f, Vector3.zero, MapGenerator.MaxStepHeight);
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    float height = layout.GetLevel(x, z) + (layout.GetRamp(x, z) != RampDirection.None ? 0.5f : 0f);
                    char symbol = layout.GetObject(x, z);
                    bool liquid = MapLayout.IsLiquidSymbol(symbol);
                    bool obstacle = (symbol != MapLayout.EmptySymbol && !liquid) || layout.IsGateFootprint(x, z);
                    var cell = new GridCell(new GridPosition(x, z), true, height, obstacle, isLiquid: liquid);
                    for (int direction = 0; direction < 4; direction++)
                    {
                        EdgeKind kind = layout.GetEdge(x, z, Sides[direction]).Kind;
                        if (kind != EdgeKind.None)
                        {
                            cell.SetEdge(direction, new CellEdge(kind, CellEdge.GetDefaultCover(kind)));
                        }
                    }
                    grid.SetCell(cell);
                }
            }
            foreach (MapStructure structure in layout.Structures)
            {
                if (structure.Roof == RoofKind.Flat)
                {
                    for (int z = structure.Area.yMin; z < structure.Area.yMax; z++)
                    {
                        for (int x = structure.Area.xMin; x < structure.Area.xMax; x++)
                        {
                            grid.SetCell(new GridCell(new GridPosition(x, z, 1), true, layout.GetLevel(x, z) + structure.WallHeight, false));
                        }
                    }
                }
                if (structure.HasLadder)
                {
                    (int dx, int dz) = MapLayout.GetOffset(structure.LadderSide);
                    grid.AddLink(new GridPosition(structure.LadderCell.x, structure.LadderCell.y),
                        new GridPosition(structure.LadderCell.x + dx, structure.LadderCell.y + dz, 1));
                }
            }
            return grid;
        }

        [Test]
        public void Generate_EachSiteKind_BuildsItsSiteFarFromTheGate_WithItsBuildings()
        {
            foreach (SiteKind kind in AllSites)
            {
                for (int seed = 1; seed <= 6; seed++)
                {
                    MapLayout layout = MapGenerator.Generate(Settings(kind, seed % 2 == 0 ? 48 : 56), seed * 31 + (int)kind);
                    string context = $"{kind}, graine {seed * 31 + (int)kind}";
                    Assert.AreEqual(kind, layout.Site, context);
                    Assert.Greater(layout.SiteArea.width, 0, context);
                    Assert.Greater(layout.Structures.Count, 0, context + " : aucun bâtiment");

                    // Loin de la porte : à plus du tiers de la diagonale.
                    float gateDistance = Vector2.Distance(layout.GateCell, layout.SiteArea.center);
                    Assert.Greater(gateDistance, new Vector2(layout.Width, layout.Depth).magnitude / 3f, context + " : site trop près de la porte");

                    int doors = layout.CountEdges(EdgeKind.Door);
                    int ladders = 0, flatRoofs = 0, tents = 0, enclosures = 0;
                    foreach (MapStructure structure in layout.Structures)
                    {
                        ladders += structure.HasLadder ? 1 : 0;
                        flatRoofs += structure.Roof == RoofKind.Flat ? 1 : 0;
                        tents += structure.Roof == RoofKind.Tent ? 1 : 0;
                        enclosures += structure.IsEnclosure ? 1 : 0;
                        Assert.IsTrue(layout.SiteArea.Contains(structure.Area.min) || kind == SiteKind.Temple, context + " : bâtiment hors du site");
                    }
                    switch (kind)
                    {
                        case SiteKind.Village:
                            Assert.GreaterOrEqual(flatRoofs, 3, context + " : maisons");
                            Assert.GreaterOrEqual(doors, 3, context + " : portes");
                            Assert.GreaterOrEqual(ladders, 1, context + " : échelle");
                            Assert.Greater(layout.CountEdges(EdgeKind.Window), 0, context + " : fenêtres");
                            break;
                        case SiteKind.RuinedTemple:
                            Assert.AreEqual(0, flatRoofs, context + " : une ruine n'a pas de toit");
                            Assert.Greater(layout.CountEdges(EdgeKind.LowWall), 0, context + " : murs effondrés");
                            break;
                        case SiteKind.Temple:
                            Assert.GreaterOrEqual(flatRoofs, 1, context);
                            Assert.GreaterOrEqual(doors, 2, context + " : portes du temple et du sanctuaire");
                            Assert.GreaterOrEqual(ladders, 1, context);
                            break;
                        case SiteKind.JaffaCamp:
                            Assert.AreEqual(1, enclosures, context + " : palissade");
                            Assert.GreaterOrEqual(tents, 3, context + " : tentes");
                            break;
                        case SiteKind.NaquadahMine:
                            Assert.GreaterOrEqual(flatRoofs, 1, context + " : baraque");
                            Assert.Greater(CountCells(layout, MapLayout.CrateSymbol), 5, context + " : minerai");
                            AssertHeights(layout, context, 60, 30, 5);
                            break;
                        case SiteKind.Pyramid:
                            Assert.AreEqual(1, flatRoofs, context + " : sanctuaire");
                            Assert.AreEqual(2, doors, context + " : portes du sanctuaire");
                            AssertHeights(layout, context, 80, 40, 9);
                            break;
                        case SiteKind.Fortress:
                            Assert.AreEqual(1, enclosures, context + " : enceinte");
                            Assert.GreaterOrEqual(flatRoofs, 4, context + " : tours et donjon");
                            Assert.GreaterOrEqual(ladders, 3, context);
                            break;
                        case SiteKind.EarthOutpost:
                            Assert.GreaterOrEqual(flatRoofs, 2, context);
                            Assert.GreaterOrEqual(ladders, 2, context);
                            Assert.Greater(layout.CountEdges(EdgeKind.LowWall), 0, context + " : sacs de sable");
                            break;
                    }
                }
            }
        }

        /// <summary>Étape 143 : le relief du site lui-même (cases de niveau 1, de niveau 2, rampes).</summary>
        private static void AssertHeights(MapLayout layout, string context, int firstLevel, int secondLevel, int ramps)
        {
            int first = 0, second = 0, slopes = 0;
            foreach (Vector2Int cell in layout.SiteArea.allPositionsWithin)
            {
                first += layout.GetLevel(cell.x, cell.y) == 1 ? 1 : 0;
                second += layout.GetLevel(cell.x, cell.y) == 2 ? 1 : 0;
                slopes += layout.GetRamp(cell.x, cell.y) != RampDirection.None ? 1 : 0;
            }
            Assert.GreaterOrEqual(first, firstLevel, context + " : première terrasse\n" + layout.ToText());
            Assert.GreaterOrEqual(second, secondLevel, context + " : seconde terrasse\n" + layout.ToText());
            Assert.GreaterOrEqual(slopes, ramps, context + " : rampes\n" + layout.ToText());
        }

        private static int CountCells(MapLayout layout, char symbol)
        {
            int count = 0;
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    count += layout.GetObject(x, z) == symbol ? 1 : 0;
                }
            }
            return count;
        }

        [Test]
        public void Generate_WithASite_EveryCellCanBeReached_AndEveryRoofWithALadder()
        {
            var pathfinder = new GridPathfinder();
            foreach (SiteKind kind in AllSites)
            {
                for (int seed = 1; seed <= 8; seed++)
                {
                    int width = seed % 2 == 0 ? 48 : 56;
                    int mapSeed = seed * 97 + (int)kind * 7;
                    MapLayout layout = MapGenerator.Generate(Settings(kind, width, width), mapSeed);
                    TacticalGrid grid = BuildGrid(layout);
                    var start = new GridPosition(layout.SoldierStarts[0].X, layout.SoldierStarts[0].Z);
                    ReachableArea area = pathfinder.ComputeReachableArea(grid, start, grid.CellIndexCount, 1);

                    var unreachable = new List<string>();
                    for (int z = 0; z < layout.Depth; z++)
                    {
                        for (int x = 0; x < layout.Width; x++)
                        {
                            var ground = new GridPosition(x, z);
                            if (grid.GetCell(ground).IsWalkable && ground != start && !area.IsReachable(ground))
                            {
                                unreachable.Add(ground.ToString());
                            }
                        }
                    }
                    foreach (MapStructure structure in layout.Structures)
                    {
                        if (structure.HasLadder && structure.Roof == RoofKind.Flat)
                        {
                            var roofCell = new GridPosition(structure.Area.xMin, structure.Area.yMin, 1);
                            if (!area.IsReachable(roofCell))
                            {
                                unreachable.Add(roofCell.ToString());
                            }
                        }
                    }
                    Assert.IsEmpty(unreachable, $"{kind}, graine {mapSeed} : cases inaccessibles {string.Join(" ", unreachable)}\n{layout.ToText()}");
                }
            }
        }

        [Test]
        public void Generate_WithASite_PathsLeadFromTheArrivalZoneToTheSite_AndTheFirstGroupGuardsIt()
        {
            foreach (SiteKind kind in AllSites)
            {
                for (int seed = 1; seed <= 4; seed++)
                {
                    int mapSeed = seed * 53 + (int)kind * 11;
                    MapLayout layout = MapGenerator.Generate(Settings(kind), mapSeed);
                    string context = $"{kind}, graine {mapSeed}";

                    // Chemin : d'un seul tenant entre les abords de la zone d'arrivée et le site.
                    var pathCells = new HashSet<Vector2Int>();
                    for (int z = 0; z < layout.Depth; z++)
                    {
                        for (int x = 0; x < layout.Width; x++)
                        {
                            if (layout.IsPath(x, z))
                            {
                                pathCells.Add(new Vector2Int(x, z));
                                Assert.AreEqual(MapLayout.EmptySymbol, layout.GetObject(x, z), $"{context} : objet sur le chemin en ({x}, {z})");
                            }
                        }
                    }
                    Assert.Greater(pathCells.Count, 10, context + " : pas de chemin");
                    Vector2Int nearArrival = Closest(pathCells, layout.DeploymentCells);
                    Assert.LessOrEqual(DistanceTo(nearArrival, layout.DeploymentCells), 3, context + " : le chemin ne part pas de la zone d'arrivée");
                    HashSet<Vector2Int> connected = Flood(pathCells, nearArrival);
                    RectInt site = layout.SiteArea;
                    bool reachesSite = false;
                    foreach (Vector2Int cell in connected)
                    {
                        reachesSite |= cell.x >= site.xMin - 1 && cell.x <= site.xMax && cell.y >= site.yMin - 1 && cell.y <= site.yMax;
                    }
                    Assert.IsTrue(reachesSite, context + " : le chemin n'arrive pas au site");

                    // Premier groupe : posté dans le site ; les autres ailleurs.
                    int guards = 0;
                    foreach (EnemyStart enemy in layout.EnemyStarts)
                    {
                        if (layout.GetEnemyGroup(enemy.Letter) == 1)
                        {
                            guards++;
                            Assert.IsTrue(site.Contains(new Vector2Int(enemy.X, enemy.Z)), $"{context} : garde '{enemy.Letter}' hors du site");
                        }
                    }
                    Assert.GreaterOrEqual(guards, 2, context + " : site sans garde");
                    Assert.Greater(layout.EnemyStarts.Count, guards, context + " : pas d'autre groupe");
                }
            }
        }

        [Test]
        public void Generate_WithoutSite_HasNoBuildingNorWallNorPath()
        {
            MapLayout layout = MapGenerator.Generate(Settings(SiteKind.None), 2024);
            Assert.AreEqual(SiteKind.None, layout.Site);
            Assert.AreEqual(0, layout.Structures.Count);
            foreach (EdgeKind kind in new[] { EdgeKind.Wall, EdgeKind.LowWall, EdgeKind.Window, EdgeKind.Door })
            {
                Assert.AreEqual(0, layout.CountEdges(kind), kind.ToString());
            }
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    Assert.IsFalse(layout.IsPath(x, z));
                    Assert.IsFalse(MapLayout.IsPropSymbol(layout.GetObject(x, z)));
                }
            }
        }

        [Test]
        public void MissionMapRules_GiveEveryMissionASite_OfEachKindOverTheSeeds()
        {
            var seen = new HashSet<SiteKind>();
            for (int seed = 1; seed <= 60; seed++)
            {
                MapGenerationSettings settings = MissionMapRules.CreateSettings(new MapGenerationSettings(), MissionType.Elimination, seed, 4);
                Assert.AreNotEqual(SiteKind.None, settings.Site, $"graine {seed}");
                Assert.That(settings.IsolatedStructureCount, Is.InRange(3, 6));
                seen.Add(settings.Site);
            }
            CollectionAssert.AreEquivalent(MissionMapRules.SiteKinds, seen, "les 5 sortes de sites ordinaires sortent, et elles seules");
        }

        private static Vector2Int Closest(HashSet<Vector2Int> cells, IReadOnlyList<Vector2Int> targets)
        {
            Vector2Int best = default;
            int bestDistance = int.MaxValue;
            foreach (Vector2Int cell in cells)
            {
                int distance = DistanceTo(cell, targets);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = cell;
                }
            }
            return best;
        }

        private static int DistanceTo(Vector2Int cell, IReadOnlyList<Vector2Int> targets)
        {
            int best = int.MaxValue;
            foreach (Vector2Int target in targets)
            {
                best = Mathf.Min(best, Mathf.Abs(target.x - cell.x) + Mathf.Abs(target.y - cell.y));
            }
            return best;
        }

        private static HashSet<Vector2Int> Flood(HashSet<Vector2Int> cells, Vector2Int start)
        {
            var reached = new HashSet<Vector2Int> { start };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int step in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left })
                {
                    Vector2Int next = cell + step;
                    if (cells.Contains(next) && reached.Add(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }
            return reached;
        }
    }
}
