using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DoorToHeaven.Tests
{
    /// <summary>Maisons à étage (étape 146) : lesquelles, où sont la trappe et les fenêtres, ce que la grille en lit, et la vue choisie.</summary>
    public sealed class UpperFloorTests
    {
        private static readonly CardinalDirection[] AllSides =
            { CardinalDirection.North, CardinalDirection.East, CardinalDirection.South, CardinalDirection.West };

        private static MapLayout Generate(SiteKind site, int seed)
        {
            return MapGenerator.Generate(new MapGenerationSettings { Site = site }, seed);
        }

        [Test]
        public void EveryUpperFloor_HasAHatchWindowsAndCrates_ThatCutNothing()
        {
            int houses = 0, crates = 0;
            foreach (SiteKind site in new[] { SiteKind.Village, SiteKind.Temple, SiteKind.Fortress })
            {
                for (int seed = 1; seed <= 25; seed++)
                {
                    MapLayout layout = Generate(site, seed * 41);
                    string before = layout.ToText();
                    int count = UpperFloorRules.Apply(layout, seed * 41, 100);
                    Assert.AreEqual(before, layout.ToText(), "le terrain et le rez-de-chaussée ne changent pas");
                    Assert.LessOrEqual(count, UpperFloorRules.MaxPerMap);
                    Assert.AreEqual(count, layout.Structures.Count(structure => structure.HasUpperFloor));
                    houses += count;
                    foreach (MapStructure house in layout.Structures.Where(structure => structure.HasUpperFloor))
                    {
                        string context = $"{site}, graine {seed * 41}, {house.Area}";
                        Assert.AreEqual(RoofKind.Flat, house.Roof, context);
                        Assert.IsFalse(house.HasParapet, context);
                        Assert.IsTrue(house.Contains(house.HatchCell.x, house.HatchCell.y), context);
                        Assert.IsTrue(house.HasUpperCell(house.HatchTop.x, house.HatchTop.y), context);
                        Assert.IsTrue(house.HasUpperCell(house.LadderTop.x, house.LadderTop.y), context);
                        Assert.AreNotEqual(house.HatchTop, house.LadderTop, context);
                        Assert.AreEqual(MapLayout.EmptySymbol, layout.GetObject(house.HatchCell.x, house.HatchCell.y), context);
                        Assert.IsFalse(layout.EnemyStarts.Any(start => start.X == house.HatchCell.x && start.Z == house.HatchCell.y), context);
                        foreach (CardinalDirection side in AllSides)
                        {
                            Assert.AreNotEqual(EdgeKind.Door, layout.GetEdge(house.HatchCell.x, house.HatchCell.y, side).Kind, context);
                            Assert.IsTrue(house.UpperWindows.Any(window => window.side == side) || UpperFloorRules.GetSideCells(house.Area, side).Count < 5,
                                context + " : aucune fenêtre au " + side);
                        }
                        Assert.IsTrue(UpperFloorRules.IsConnected(house), context);
                        crates += house.UpperCrates.Count;
                    }
                }
            }
            Assert.Greater(houses, 60);
            Assert.Greater(crates, 40);
        }

        [Test]
        public void TheShare_DecidesHowMany_AndTheSameSeedGivesTheSameHouses()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                Assert.AreEqual(0, UpperFloorRules.Apply(Generate(SiteKind.Village, seed), seed, 0));
                MapLayout half = Generate(SiteKind.Village, seed), all = Generate(SiteKind.Village, seed), again = Generate(SiteKind.Village, seed);
                int some = UpperFloorRules.Apply(half, seed, 50), every = UpperFloorRules.Apply(all, seed, 100);
                Assert.GreaterOrEqual(some, 1, "un village a toujours une maison qui convient");
                Assert.LessOrEqual(some, every);
                UpperFloorRules.Apply(again, seed, 100);
                CollectionAssert.AreEqual(all.Structures.Select(house => house.HasUpperFloor ? house.HatchCell : Vector2Int.zero),
                    again.Structures.Select(house => house.HasUpperFloor ? house.HatchCell : Vector2Int.zero));
            }
            Assert.AreEqual(0, UpperFloorRules.Apply(Generate(SiteKind.JaffaCamp, 3), 3, 100), "pas sur une tente");
            Assert.AreEqual(0, UpperFloorRules.Apply(Generate(SiteKind.EarthOutpost, 3), 3, 100), "pas sur un préfabriqué");
        }

        [Test]
        public void ALookout_UpstairsStandsAtAWindow()
        {
            int upstairs = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                MapGenerationSettings settings = MissionMapRules.CreateSettings(null, DoorToHeaven.Maps.MissionType.Elimination, seed * 7, 4);
                settings.Site = SiteKind.Village;
                settings.EnemyGroups = new List<string[]> { new[] { "officier", "jaffa", "zat" }, new[] { "jaffa", "jaffa" } };
                MapLayout layout = MapGenerator.Generate(settings, seed * 7);
                UpperFloorRules.Apply(layout, seed * 7, 100);
                if (!LookoutRules.TryPlace(layout, seed * 7))
                {
                    continue;
                }
                EnemyStart lookout = layout.EnemyStarts.Single(start => start.Level > 0);
                MapStructure house = layout.Structures[layout.GetStructureAt(lookout.X, lookout.Z)];
                if (house.HasUpperFloor)
                {
                    upstairs++;
                    var cell = new Vector2Int(lookout.X, lookout.Z);
                    Assert.IsTrue(UpperFloorRules.HasWindow(house, cell));
                    Assert.IsTrue(house.HasUpperCell(cell.x, cell.y));
                    CollectionAssert.DoesNotContain(house.UpperCrates, cell);
                }
            }
            Assert.Greater(upstairs, 5);
        }

        [Test]
        public void TheView_FollowsTheSelectedSoldier_ThenThoseInside()
        {
            Assert.AreEqual(FloorView.Upper, FloorViewRules.GetView(FloorPlace.OnRoof, true, false, true));
            Assert.AreEqual(FloorView.Ground, FloorViewRules.GetView(FloorPlace.Inside, true, true, false));
            Assert.AreEqual(FloorView.Ground, FloorViewRules.GetView(FloorPlace.Outside, true, true, false));
            Assert.AreEqual(FloorView.Upper, FloorViewRules.GetView(FloorPlace.Outside, false, true, true));
            Assert.AreEqual(FloorView.Ground, FloorViewRules.GetView(FloorPlace.Outside, false, false, true));
            Assert.AreEqual(FloorView.Closed, FloorViewRules.GetView(FloorPlace.Outside, false, false, false));
        }

        /// <summary>Maison 5 × 4 (x de 3 à 7, z de 3 à 6), porte au sud, échelle à l'ouest depuis (2, 4), trappe en (6, 5) vers (6, 4), fenêtre en (4, 6) au nord.</summary>
        private static MapLayout CreateHouse(out MapStructure house)
        {
            MapLayout layout = MapLayout.CreateEmpty(16, 16);
            house = new MapStructure
            {
                Area = new RectInt(3, 3, 5, 4), Style = StructureStyle.Stone, Roof = RoofKind.Flat, WallHeight = 3f,
                HasLadder = true, LadderCell = new Vector2Int(2, 4), LadderSide = CardinalDirection.East,
                HasUpperFloor = true, HatchCell = new Vector2Int(6, 5), HatchSide = CardinalDirection.South
            };
            house.UpperWindows.Add((new Vector2Int(4, 6), CardinalDirection.North));
            int index = layout.AddStructure(house);
            foreach (CardinalDirection side in AllSides)
            {
                foreach (Vector2Int cell in UpperFloorRules.GetSideCells(house.Area, side))
                {
                    layout.SetEdge(cell.x, cell.y, side, side == CardinalDirection.South && cell.x == 4 ? EdgeKind.Door : EdgeKind.Wall, StructureStyle.Stone, index);
                }
            }
            return layout;
        }

        private static EdgeKind GetKind(TacticalGrid grid, GridPosition from, GridPosition to)
        {
            Assert.IsTrue(grid.TryGetEdgeBetween(from, to, out CellEdge edge), $"pas de côté entre {from} et {to}");
            return edge.Kind;
        }

        [Test]
        public void ABuiltHouse_HasTwoFloorsOnTheGrid_AndARoofNobodyWalksOn()
        {
            int groundLayer = LayerMask.NameToLayer("Ground"), obstacleLayer = LayerMask.NameToLayer("Obstacle");
            MapLayout layout = CreateHouse(out MapStructure house);
            var before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            var kit = ScriptableObject.CreateInstance<StructureKitData>();
            try
            {
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.layer = groundLayer;
                ground.transform.position = new Vector3(8f, -0.5f, 8f);
                ground.transform.localScale = new Vector3(16f, 1f, 16f);
                StructureBuilder.Build(layout, kit, groundLayer, obstacleLayer, 7);
                var manager = new GameObject("Grid").AddComponent<GridManager>();
                manager.Configure(16, 16, 1f, Vector3.zero, 1 << groundLayer, 1 << obstacleLayer);
                manager.Scan();
                TacticalGrid grid = manager.Grid;

                for (int x = 0; x < 16; x++)
                {
                    for (int z = 0; z < 16; z++)
                    {
                        Assert.IsTrue(grid.GetCell(new GridPosition(x, z)).IsWalkable, $"rez-de-chaussée ({x}, {z})");
                        Assert.AreEqual(house.HasUpperCell(x, z), grid.HasUpperLevel(x, z), $"étage ({x}, {z})");
                        if (house.HasUpperCell(x, z))
                        {
                            Assert.IsTrue(grid.GetCell(new GridPosition(x, z, 1)).IsWalkable);
                            Assert.AreEqual(3f, grid.GetCell(new GridPosition(x, z, 1)).SurfaceHeight, 0.01f);
                        }
                    }
                }
                Assert.AreEqual(EdgeKind.Window, GetKind(grid, new GridPosition(4, 6, 1), new GridPosition(4, 7, 1)));
                Assert.AreEqual(EdgeKind.Wall, GetKind(grid, new GridPosition(5, 6, 1), new GridPosition(5, 7, 1)));
                Assert.AreEqual(EdgeKind.None, GetKind(grid, new GridPosition(3, 4, 1), new GridPosition(2, 4, 1)), "l'échelle du dehors arrive par une ouverture");
                Assert.IsTrue(grid.AreLinked(new GridPosition(2, 4), new GridPosition(3, 4, 1)), "échelle du dehors");
                Assert.IsTrue(grid.AreLinked(new GridPosition(6, 5), new GridPosition(6, 4, 1)), "échelle de la trappe");
                Assert.AreEqual(CoverLevel.Partial, CoverEvaluator.GetCover(grid, new GridPosition(4, 6, 1), new GridPosition(4, 12)), "à la fenêtre");

                // De la fenêtre on voit le terrain ; à travers le mur d'à côté, non. Le plancher sépare les deux étages.
                LayerMask blocking = (1 << groundLayer) | (1 << obstacleLayer);
                Assert.IsTrue(LineOfSight.HasLineOfSight(grid.GridToWorld(new GridPosition(4, 6, 1)), grid.GridToWorld(new GridPosition(4, 12)), blocking));
                Assert.IsFalse(LineOfSight.HasLineOfSight(grid.GridToWorld(new GridPosition(7, 4, 1)), grid.GridToWorld(new GridPosition(12, 4)), blocking));
                Assert.IsFalse(LineOfSight.HasLineOfSight(grid.GridToWorld(new GridPosition(4, 5, 1)), grid.GridToWorld(new GridPosition(5, 5)), blocking));
                Assert.IsFalse(LineOfSight.HasLineOfSight(grid.GridToWorld(new GridPosition(4, 5, 1)), grid.GridToWorld(new GridPosition(4, 5)), blocking), "juste au-dessous");
                Assert.IsFalse(LineOfSight.HasLineOfSight(grid.GridToWorld(new GridPosition(4, 5)), grid.GridToWorld(new GridPosition(4, 5, 1)), blocking), "juste au-dessus");
                Assert.IsTrue(LineOfSight.HasLineOfSight(grid.GridToWorld(new GridPosition(4, 5)), grid.GridToWorld(new GridPosition(4, 5)), blocking));

                // Deux toits pour un bâtiment : le plancher, et le toit posé dessus.
                RoofSection[] roofs = Object.FindObjectsByType<RoofSection>();
                WallSection[] walls = Object.FindObjectsByType<WallSection>().Where(section => section.IsUpper && section.Neighbours == null).ToArray();
                RoofSection floor = roofs.Single(roof => roof.Level == 1), top = roofs.Single(roof => roof.Level == 2);
                Assert.AreSame(top, floor.Above);
                Assert.AreSame(floor, top.Below);
                Assert.AreEqual(18, walls.Length, "tout le pourtour");
                Assert.IsTrue(floor.TryGetVolume(out Bounds volume));
                Assert.Greater(volume.max.y, 5.5f, "la maison entière");
                WallSection wall = walls[0], cut = walls[walls.Length - 1];
                cut.SetCut(true);
                floor.SetHidden(true);
                Assert.IsTrue(wall.IsFloorHidden);
                Assert.IsFalse(top.IsHidden, "le toit se règle à part");
                floor.SetHidden(false);
                Assert.IsFalse(wall.IsFloorHidden);
                Assert.IsTrue(cut.IsCut, "un mur abaissé le reste quand l'étage revient");
                Assert.IsTrue(cut.GetComponentsInChildren<Renderer>().Where(part => part.name != "Stub")
                    .All(part => part.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly));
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
        public void TheFloor_CoversTheHouse_ExceptTheHatch()
        {
            CreateHouse(out MapStructure house);
            float area = StructureBuilder.GetSlabParts(house).Sum(part => part.width * part.height);
            Assert.AreEqual(5.3f * 4.3f - 1f, area, 0.02f);
            Assert.IsFalse(StructureBuilder.GetSlabParts(house).Any(part => part.Contains(new Vector2(6.5f, 5.5f))));
        }
    }
}
