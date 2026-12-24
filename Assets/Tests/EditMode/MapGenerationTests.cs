using System;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Cartes générées (étape 40) : plan de carte (lecture, écriture, vérification, porte), générateur (graine,
    /// accès à toute la carte avec les vraies règles de déplacement, zone d'arrivée, ennemis hors de vue) et règles de mission.
    /// </summary>
    public sealed class MapGenerationTests
    {
        private static MapGenerationSettings Settings(int width = 48, int depth = 48, int squad = 4)
        {
            var settings = new MapGenerationSettings { Width = width, Depth = depth, SquadSize = squad };
            settings.EnemyGroups.Add(new[] { "officier", "jaffa" });
            settings.EnemyGroups.Add(new[] { "jaffa", "zat" });
            settings.EnemyGroups.Add(new[] { "jaffa", "jaffa" });
            return settings;
        }

        /// <summary>Grille tactique construite d'après le plan, avec les hauteurs de la scène (rampe : 0,5 m au-dessus de sa base).</summary>
        private static TacticalGrid BuildGrid(MapLayout layout)
        {
            var grid = new TacticalGrid(layout.Width, layout.Depth, 1f, Vector3.zero, MapGenerator.MaxStepHeight);
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    float height = layout.GetLevel(x, z) + (layout.GetRamp(x, z) != RampDirection.None ? 0.5f : 0f);
                    bool obstacle = layout.GetObject(x, z) != MapLayout.EmptySymbol || layout.IsGateFootprint(x, z);
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, height, obstacle));
                }
            }
            return grid;
        }

        [Test]
        public void Generate_SameSeed_GivesTheSameMap_AndAnotherSeedAnotherMap()
        {
            string first = MapGenerator.Generate(Settings(), 12345).ToText();
            string again = MapGenerator.Generate(Settings(), 12345).ToText();
            string other = MapGenerator.Generate(Settings(), 54321).ToText();

            Assert.AreEqual(first, again, "même graine, même carte");
            Assert.AreNotEqual(first, other, "autre graine, autre carte");
        }

        [Test]
        public void Generate_ManySeeds_EveryWalkableCellCanBeReachedFromTheArrivalZone()
        {
            var pathfinder = new GridPathfinder();
            for (int seed = 1; seed <= 40; seed++)
            {
                int width = seed % 2 == 0 ? 48 : 56;
                int depth = seed % 3 == 0 ? 56 : 48;
                MapLayout layout = MapGenerator.Generate(Settings(width, depth), seed);
                TacticalGrid grid = BuildGrid(layout);
                Vector2Int start = layout.SoldierStarts.Count > 0 ? new Vector2Int(layout.SoldierStarts[0].X, layout.SoldierStarts[0].Z) : Vector2Int.zero;
                ReachableArea area = pathfinder.ComputeReachableArea(grid, new GridPosition(start.x, start.y), width * depth, 1);

                int unreachable = 0;
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        var position = new GridPosition(x, z);
                        if (grid.GetCell(position).IsWalkable && position != area.Origin && !area.IsReachable(position))
                        {
                            unreachable++;
                        }
                    }
                }
                Assert.AreEqual(0, unreachable, $"graine {seed} ({width} × {depth}) : cases praticables inaccessibles\n{layout.ToText()}");
            }
        }

        [Test]
        public void Generate_ArrivalZone_IsFlatAndFree_InFrontOfTheGate_WithTheSquadInside()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                MapLayout layout = MapGenerator.Generate(Settings(squad: 6), seed);

                Assert.IsTrue(layout.HasGate, $"graine {seed} : porte");
                Assert.IsTrue(layout.HasDialDevice, $"graine {seed} : DHD");
                Assert.AreEqual(28, layout.DeploymentCells.Count, $"graine {seed} : zone de 7 × 4 cases");
                Assert.AreEqual(6, layout.SoldierStarts.Count, $"graine {seed} : un départ par soldat envoyé");
                foreach (Vector2Int cell in layout.DeploymentCells)
                {
                    Assert.AreEqual(0, layout.GetLevel(cell.x, cell.y), $"graine {seed} : zone plate");
                    Assert.AreEqual(RampDirection.None, layout.GetRamp(cell.x, cell.y));
                    Assert.AreEqual(MapLayout.EmptySymbol, layout.GetObject(cell.x, cell.y), $"graine {seed} : zone libre");
                    Assert.IsFalse(layout.IsGateFootprint(cell.x, cell.y));
                }
                foreach (SoldierStart start in layout.SoldierStarts)
                {
                    Assert.IsTrue(layout.IsDeploymentCell(start.X, start.Z), $"graine {seed} : soldat n° {start.Number} dans la zone");
                }

                // La zone est devant la porte (du côté où elle est tournée).
                (int dx, int dz) = MapLayout.GetOffset(layout.GateFacing);
                Vector2Int gate = layout.GateCell;
                foreach (Vector2Int cell in layout.DeploymentCells)
                {
                    int ahead = (cell.x - gate.x) * dx + (cell.y - gate.y) * dz;
                    Assert.IsTrue(ahead >= 2 && ahead <= 5, $"graine {seed} : la zone commence 2 cases devant l'anneau");
                }
            }
        }

        [Test]
        public void Generate_Enemies_AreInTheirGroups_FarFromTheArrivalZone()
        {
            // La plus petite et la plus grande carte d'élimination.
            for (int seed = 1; seed <= 40; seed++)
            {
                int side = seed <= 20 ? 48 : 56;
                MapGenerationSettings settings = Settings(side, side);
                MapLayout layout = MapGenerator.Generate(settings, seed);

                Assert.AreEqual(6, layout.EnemyStarts.Count, $"graine {seed} : 3 groupes de 2");
                var perGroup = new Dictionary<int, int>();
                foreach (EnemyStart enemy in layout.EnemyStarts)
                {
                    int group = layout.GetEnemyGroup(enemy.Letter);
                    perGroup.TryGetValue(group, out int count);
                    perGroup[group] = count + 1;

                    float nearest = float.MaxValue;
                    foreach (Vector2Int cell in layout.DeploymentCells)
                    {
                        nearest = Mathf.Min(nearest, Vector2.Distance(cell, new Vector2(enemy.X, enemy.Z)));
                    }
                    Assert.Greater(nearest, 20f, $"graine {seed} : l'ennemi '{enemy.Letter}' serait vu dès l'arrivée (vue : 20 cases)");
                }
                CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, perGroup.Keys, $"graine {seed} : groupes 1 à 3");
                foreach (int count in perGroup.Values)
                {
                    Assert.AreEqual(2, count);
                }
                Assert.AreEqual("officier", layout.GetEnemyTypeKey('a'), "le premier groupe est mené par l'officier");
                Assert.AreEqual("zat", layout.GetEnemyTypeKey('d'));
            }
        }

        [Test]
        public void MapLayout_WrittenAsText_IsReadBackIdentically()
        {
            MapLayout layout = MapGenerator.Generate(Settings(), 777);
            string text = layout.ToText("Carte générée, graine 777");
            MapLayout parsed = MapLayout.Parse(text, "texte");

            Assert.AreEqual(text, parsed.ToText("Carte générée, graine 777"));
            Assert.AreEqual(layout.GateCell, parsed.GateCell);
            Assert.AreEqual(layout.GateFacing, parsed.GateFacing, "l'orientation de la porte est retrouvée d'après la zone");
            Assert.AreEqual(layout.DialDeviceCell, parsed.DialDeviceCell);
            Assert.AreEqual(layout.EnemyStarts.Count, parsed.EnemyStarts.Count);
        }

        [Test]
        public void MapLayout_HandWrittenGate_FacesItsDeploymentZone()
        {
            var lines = new List<string> { "[HEIGHTS]" };
            for (int i = 0; i < 12; i++)
            {
                lines.Add("000000000000");
            }
            lines.Add("[OBJECTS]");
            lines.AddRange(new[]
            {
                "............",
                "............",
                "............",
                "............",
                "............",
                "............",
                ".....G......",
                "............",
                "...DD1DD....",
                "...DDDDD..H.",
                "............",
                "............"
            });

            MapLayout layout = MapLayout.Parse(lines.ToArray(), "test");

            Assert.IsTrue(layout.HasGate);
            Assert.AreEqual(new Vector2Int(5, 5), layout.GateCell);
            Assert.AreEqual(CardinalDirection.South, layout.GateFacing, "zone au sud de la porte");
            Assert.IsTrue(layout.IsGateFootprint(2, 5) && layout.IsGateFootprint(8, 5) && !layout.IsGateFootprint(9, 5));
            Assert.AreEqual(new Vector2Int(10, 2), layout.DialDeviceCell);
            Assert.AreEqual(MapLayout.DialDeviceSymbol, layout.GetObject(10, 2));
        }

        [Test]
        public void MapLayout_Validate_ReportsBadRampsAndBlockedStarts()
        {
            MapLayout layout = MapLayout.CreateEmpty(10, 10);
            layout.SetRamp(4, 4, RampDirection.North); // le haut de la rampe n'est pas au niveau 1
            layout.SetObject(6, 6, MapLayout.TreeSymbol);
            layout.AddSoldierStart(1, 6, 6); // sur l'arbre

            List<string> errors = layout.Validate();

            Assert.AreEqual(2, errors.Count, string.Join("\n", errors));
            layout.SetLevel(4, 5, 1);
            layout.SetObject(6, 6, MapLayout.EmptySymbol);
            Assert.IsEmpty(layout.Validate());
        }

        [Test]
        public void MissionMapRules_EliminationMaps_AreXcomSized_WithTheFirstLevelEnemies()
        {
            var sizes = new HashSet<(int, int)>();
            for (int seed = 1; seed <= 60; seed++)
            {
                MapGenerationSettings settings = MissionMapRules.CreateSettings(new MapGenerationSettings(), MissionType.Elimination, seed, 4);
                sizes.Add((settings.Width, settings.Depth));
                CollectionAssert.Contains(MissionMapRules.EliminationSides, settings.Width);
                CollectionAssert.Contains(MissionMapRules.EliminationSides, settings.Depth);
                Assert.AreEqual(4, settings.SquadSize);
                Assert.AreEqual(3, settings.EnemyGroups.Count); // étape 40e : niveau de menace 1 par défaut
                Assert.AreEqual("officier", settings.EnemyGroups[0][0], "un officier garde le site");

                MapGenerationSettings again = MissionMapRules.CreateSettings(new MapGenerationSettings(), MissionType.Elimination, seed, 4);
                Assert.AreEqual((settings.Width, settings.Depth), (again.Width, again.Depth), "même graine, même taille");
            }
            Assert.Greater(sizes.Count, 2, "la taille varie d'une mission à l'autre");
        }

        [Test]
        public void MapGenerationSettings_Clone_CopiesTheGroups()
        {
            MapGenerationSettings settings = Settings();
            MapGenerationSettings copy = settings.Clone();
            copy.EnemyGroups[0][0] = "kull";
            copy.TreeDensity = 0.3f;

            Assert.AreEqual("officier", settings.EnemyGroups[0][0]);
            Assert.AreNotEqual(copy.TreeDensity, settings.TreeDensity);
        }
    }
}
