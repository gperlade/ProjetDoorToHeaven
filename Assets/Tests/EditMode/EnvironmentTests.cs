using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Environnements des cartes (étape 40c) : choix d'après la description de l'adresse, particularités (canyon, végétation dense,
    /// terrain ouvert, mares, mer, lave, brume), moment de la journée et vue réduite la nuit, chances des sites et matériaux des
    /// bâtiments selon l'environnement, eau et lave (cases infranchissables, carte toujours accessible, lecture par le scan), éclairage.
    /// </summary>
    public sealed class EnvironmentTests
    {
        // ------------------------------------------------------------------
        // Choix de l'environnement d'après la description
        // ------------------------------------------------------------------

        [TestCase("Forêt tempérée", EnvironmentChoice.Forest, TerrainVariant.Standard, LiquidKind.None, false)]
        [TestCase("Désert de sable rouge", EnvironmentChoice.Desert, TerrainVariant.Standard, LiquidKind.None, false)]
        [TestCase("Toundra glacée", EnvironmentChoice.Snow, TerrainVariant.Standard, LiquidKind.None, false)]
        [TestCase("Jungle humide", EnvironmentChoice.Forest, TerrainVariant.Dense, LiquidKind.None, false)]
        [TestCase("Plaine herbeuse", EnvironmentChoice.Forest, TerrainVariant.Open, LiquidKind.None, false)]
        [TestCase("Canyon rocheux", EnvironmentChoice.Desert, TerrainVariant.Canyon, LiquidKind.None, false)]
        [TestCase("Marais brumeux", EnvironmentChoice.Forest, TerrainVariant.Standard, LiquidKind.Ponds, true)]
        [TestCase("Plateau volcanique", EnvironmentChoice.Desert, TerrainVariant.Standard, LiquidKind.Lava, false)]
        [TestCase("Littoral battu par les vents", EnvironmentChoice.Forest, TerrainVariant.Standard, LiquidKind.Sea, false)]
        [TestCase("Savane aride", EnvironmentChoice.Desert, TerrainVariant.Open, LiquidKind.None, false)]
        public void Resolve_EachProposedEnvironment_GivesItsMapAndVariant(string environment, string expectedId, TerrainVariant terrain,
            LiquidKind liquid, bool misty)
        {
            // Description d'une adresse découverte : « {environnement}. {détail} » (CampaignDiscovery).
            foreach (string detail in DiscoveryRules.DefaultDetails)
            {
                AssertChoice(EnvironmentResolver.Resolve(environment + ". " + detail), expectedId, terrain, liquid, misty, environment);
            }
        }

        [Test]
        public void Resolve_EveryProposedEnvironment_GoesToOneOfTheThreeMaps_AndEachMapIsUsed()
        {
            var used = new HashSet<string>();
            foreach (string environment in DiscoveryRules.DefaultEnvironments)
            {
                string id = EnvironmentResolver.Resolve(environment).EnvironmentId;
                CollectionAssert.Contains(new[] { EnvironmentChoice.Forest, EnvironmentChoice.Desert, EnvironmentChoice.Snow }, id, environment);
                used.Add(id);
            }
            Assert.AreEqual(3, used.Count, "forêt, désert et neige sont tous proposés");
        }

        [Test]
        public void StartingDestinations_ShowTheThreeEnvironments()
        {
            AssertChoice(ResolveDestination("G3X-219"), EnvironmentChoice.Forest, TerrainVariant.Standard, LiquidKind.None, false, "G3X-219");
            AssertChoice(ResolveDestination("G5C-118"), EnvironmentChoice.Desert, TerrainVariant.Standard, LiquidKind.None, false, "G5C-118");
            AssertChoice(ResolveDestination("G2R-604"), EnvironmentChoice.Snow, TerrainVariant.Standard, LiquidKind.None, true, "G2R-604");
        }

        /// <summary>Environnement tiré de la description d'une vraie destination du projet (Assets/Data/Destinations).</summary>
        private static EnvironmentChoice ResolveDestination(string designation)
        {
            string path = $"Assets/Data/Destinations/Destination_{designation}.asset";
            var destination = UnityEditor.AssetDatabase.LoadAssetAtPath<GateDestination>(path);
            Assert.IsNotNull(destination, path);
            return EnvironmentResolver.Resolve(destination.Description);
        }

        [Test]
        public void Resolve_ReadsOnlyTheFirstSentence_IgnoresCaseAndAccents_AndDefaultsToTheForest()
        {
            AssertChoice(EnvironmentResolver.Resolve("Forêt tempérée. Une dune de sable au nord, un volcan au loin, un marais brumeux."),
                EnvironmentChoice.Forest, TerrainVariant.Standard, LiquidKind.None, false, "détail ignoré");
            AssertChoice(EnvironmentResolver.Resolve("Forêt dense ; un désert plus loin"),
                EnvironmentChoice.Forest, TerrainVariant.Dense, LiquidKind.None, false, "point-virgule");
            AssertChoice(EnvironmentResolver.Resolve("DÉSERT DE SEL"), EnvironmentChoice.Desert, TerrainVariant.Standard, LiquidKind.None, false, "majuscules");
            AssertChoice(EnvironmentResolver.Resolve("Plaines enneigées"), EnvironmentChoice.Snow, TerrainVariant.Open, LiquidKind.None, false, "neige");
            AssertChoice(EnvironmentResolver.Resolve("Collines sous un brouillard épais"),
                EnvironmentChoice.Forest, TerrainVariant.Standard, LiquidKind.None, true, "brouillard");

            foreach (string unknown in new[] { null, "", "   ", "Planète inconnue", ". Désert" })
            {
                AssertChoice(EnvironmentResolver.Resolve(unknown), EnvironmentChoice.Forest, TerrainVariant.Standard, LiquidKind.None, false,
                    $"« {unknown} »");
            }
        }

        [Test]
        public void DescribeVariant_NamesEachParticularity_AndNothingForAPlainMap()
        {
            Assert.AreEqual(string.Empty, EnvironmentResolver.DescribeVariant(TerrainVariant.Standard, LiquidKind.None, false));
            Assert.AreEqual("canyon, lave, brume", EnvironmentResolver.DescribeVariant(TerrainVariant.Canyon, LiquidKind.Lava, true));
            Assert.AreEqual("végétation dense, mares", EnvironmentResolver.DescribeVariant(TerrainVariant.Dense, LiquidKind.Ponds, false));
            Assert.AreEqual("terrain ouvert, mer", EnvironmentResolver.DescribeVariant(TerrainVariant.Open, LiquidKind.Sea, false));
            Assert.AreEqual("brume", EnvironmentResolver.DescribeVariant(TerrainVariant.Standard, LiquidKind.None, true));
        }

        private static void AssertChoice(EnvironmentChoice choice, string id, TerrainVariant terrain, LiquidKind liquid, bool misty, string context)
        {
            Assert.AreEqual(id, choice.EnvironmentId, context + " : environnement");
            Assert.AreEqual(terrain, choice.Terrain, context + " : relief");
            Assert.AreEqual(liquid, choice.Liquid, context + " : eau ou lave");
            Assert.AreEqual(misty, choice.Misty, context + " : brume");
        }

        // ------------------------------------------------------------------
        // Moment de la journée et vue de nuit
        // ------------------------------------------------------------------

        [Test]
        public void TimeOfDay_IsKeptForASeed_AndIsDayHalfTheTime_NightAQuarter_DawnAndDuskAnEighthEach()
        {
            const int seeds = 4000;
            var counts = new int[4];
            for (int seed = 1; seed <= seeds; seed++)
            {
                TimeOfDay time = TimeOfDayRules.Draw(seed);
                Assert.AreEqual(time, TimeOfDayRules.Draw(seed), $"graine {seed} : même moment en recommençant");
                counts[(int)time]++;
            }
            Assert.AreEqual(0.5f, counts[(int)TimeOfDay.Day] / (float)seeds, 0.04f, "jour");
            Assert.AreEqual(0.125f, counts[(int)TimeOfDay.Dawn] / (float)seeds, 0.025f, "aube");
            Assert.AreEqual(0.125f, counts[(int)TimeOfDay.Dusk] / (float)seeds, 0.025f, "crépuscule");
            Assert.AreEqual(0.25f, counts[(int)TimeOfDay.Night] / (float)seeds, 0.03f, "nuit");

            Assert.AreEqual(1f, TimeOfDayRules.VisionFactor(TimeOfDay.Day));
            Assert.AreEqual(1f, TimeOfDayRules.VisionFactor(TimeOfDay.Dawn));
            Assert.AreEqual(1f, TimeOfDayRules.VisionFactor(TimeOfDay.Dusk));
            Assert.AreEqual(0.7f, TimeOfDayRules.VisionFactor(TimeOfDay.Night), 1e-6f);
            Assert.AreEqual("crépuscule", TimeOfDayRules.DisplayName(TimeOfDay.Dusk));
            Assert.AreEqual("nuit", TimeOfDayRules.DisplayName(TimeOfDay.Night));
        }

        [Test]
        public void NightVision_IsFourteenCellsInsteadOfTwenty_ForTheSquadAndTheEnemies()
        {
            var squadObject = new GameObject("Squad");
            var enemiesObject = new GameObject("Enemies");
            try
            {
                var vision = squadObject.AddComponent<SquadVision>();
                var awareness = enemiesObject.AddComponent<EnemyAwareness>();
                Assert.AreEqual(VisionRules.DefaultVisionRangeInCells, vision.VisionRangeInCells, 1e-4f);
                Assert.AreEqual(20f, awareness.VisionRangeInCells, 1e-4f);

                vision.SetVisionFactor(TimeOfDayRules.VisionFactor(TimeOfDay.Night));
                awareness.SetVisionFactor(TimeOfDayRules.VisionFactor(TimeOfDay.Night));
                Assert.AreEqual(14f, vision.VisionRangeInCells, 1e-3f, "escouade : 20 cases → 14 la nuit");
                Assert.AreEqual(14f, awareness.VisionRangeInCells, 1e-3f, "ennemis : 20 cases → 14 la nuit");

                vision.SetVisionFactor(TimeOfDayRules.VisionFactor(TimeOfDay.Dusk));
                Assert.AreEqual(20f, vision.VisionRangeInCells, 1e-4f, "crépuscule : vue normale");
                vision.SetVisionFactor(0f);
                Assert.AreEqual(0.1f, vision.VisionFactor, 1e-6f, "jamais aveugle");
            }
            finally
            {
                Object.DestroyImmediate(squadObject);
                Object.DestroyImmediate(enemiesObject);
            }
        }

        [Test]
        public void ShotRange_NeverExceedsTheSightOfTheShooter()
        {
            // « Pour lui tirer dessus, le tireur doit toujours le voir lui-même » : un fusil porte à 20 cases, on voit à 14 la nuit.
            var shooter = new GameObject("Tireur");
            var rifle = ScriptableObject.CreateInstance<WeaponData>();
            var zat = ScriptableObject.CreateInstance<WeaponData>();
            try
            {
                rifle.Configure("Fusil", 2, 4, 20f);
                zat.Configure("Zat", 1, 1, 12f);
                var combatant = shooter.AddComponent<Combatant>();
                Assert.AreEqual(0f, combatant.ShotRangeInCells, 1e-4f, "sans arme");
                combatant.Configure(rifle, 70);
                Assert.AreEqual(20f, combatant.ShotRangeInCells, 1e-4f, "vue jamais réglée : portée de l'arme");

                combatant.SetSightRange(20f);
                Assert.AreEqual(20f, combatant.ShotRangeInCells, 1e-4f, "de jour : portée de l'arme");
                Assert.IsFalse(combatant.IsShotRangeLimitedBySight);

                combatant.SetSightRange(14f);
                Assert.AreEqual(14f, combatant.ShotRangeInCells, 1e-4f, "la nuit : pas plus loin que la vue");
                Assert.IsTrue(combatant.IsShotRangeLimitedBySight);
                combatant.SetWeapon(zat);
                Assert.AreEqual(12f, combatant.ShotRangeInCells, 1e-4f, "une arme courte garde sa portée");
                Assert.IsFalse(combatant.IsShotRangeLimitedBySight);
            }
            finally
            {
                Object.DestroyImmediate(shooter);
                Object.DestroyImmediate(rifle);
                Object.DestroyImmediate(zat);
            }
        }

        [Test]
        public void MissionPlan_TakesItsMapFromTheDescription_AndItsTimeFromTheSeed_TheTestMapStaysInTheForestByDay()
        {
            MissionPlan volcanic = MissionPlanner.CreatePlanFromDescription("Plateau volcanique. Relevés d'énergie anormaux.", false, 77);
            Assert.AreEqual(77, volcanic.seed);
            Assert.AreEqual(EnvironmentChoice.Desert, volcanic.environmentId);
            Assert.AreEqual(LiquidKind.Lava, volcanic.liquid);
            Assert.AreEqual(TerrainVariant.Standard, volcanic.terrain);
            Assert.IsFalse(volcanic.misty);
            Assert.AreEqual(TimeOfDayRules.Draw(77), volcanic.timeOfDay);

            MissionPlan marsh = MissionPlanner.CreatePlanFromDescription("Marais brumeux. Un signal radio intermittent.", false, 0);
            Assert.AreEqual(1, marsh.seed, "jamais de graine 0 pour une carte générée");
            Assert.AreEqual(LiquidKind.Ponds, marsh.liquid);
            Assert.IsTrue(marsh.misty);
            Assert.AreEqual(TimeOfDayRules.Draw(1), marsh.timeOfDay);

            MissionPlan test = MissionPlanner.CreatePlanFromDescription("Toundra glacée", true, 1234);
            Assert.IsTrue(test.testMap);
            Assert.AreEqual(0, test.seed);
            Assert.AreEqual(EnvironmentChoice.Forest, test.environmentId);
            Assert.AreEqual(LiquidKind.None, test.liquid);
            Assert.IsFalse(test.misty);
            Assert.AreEqual(TimeOfDay.Day, test.timeOfDay);

            MissionPlan unknown = MissionPlanner.CreatePlan(null, false, 5);
            Assert.AreEqual(MissionPlanner.DefaultEnvironment, unknown.environmentId, "sans description : la forêt");

            MissionPlan copy = volcanic.Clone();
            Assert.AreEqual(volcanic.timeOfDay, copy.timeOfDay);
            Assert.AreEqual(volcanic.liquid, copy.liquid);
        }

        // ------------------------------------------------------------------
        // Sites selon l'environnement
        // ------------------------------------------------------------------

        [Test]
        public void ChooseSite_WithEqualChances_DrawsLikeBefore_ForTheSameMaps()
        {
            foreach (int[] weights in new[] { null, new[] { 1, 1, 1, 1, 1 }, new[] { 3, 3, 3, 3, 3 }, new[] { 0, 0, 0, 0, 0 } })
            {
                for (int seed = 1; seed <= 200; seed++)
                {
                    SiteKind before = MissionMapRules.SiteKinds[new MapRandom(seed).Next(0, MissionMapRules.SiteKinds.Length)];
                    Assert.AreEqual(before, MissionMapRules.ChooseSite(new MapRandom(seed), weights), $"graine {seed}");
                }
            }
        }

        [Test]
        public void ChooseSite_FollowsTheChancesOfTheEnvironment()
        {
            // Désert : village 2, temple en ruine 3, temple 3, camp jaffa 3, avant-poste terrien 1 (1 fois sur 12).
            var counts = new Dictionary<SiteKind, int>();
            const int draws = 6000;
            for (int seed = 1; seed <= draws; seed++)
            {
                SiteKind site = MissionMapRules.ChooseSite(new MapRandom(seed), new[] { 2, 3, 3, 3, 1 });
                counts.TryGetValue(site, out int count);
                counts[site] = count + 1;
            }
            Assert.AreEqual(1f / 12f, counts[SiteKind.EarthOutpost] / (float)draws, 0.02f, "avant-poste terrien");
            Assert.AreEqual(3f / 12f, counts[SiteKind.Temple] / (float)draws, 0.03f, "temple goa'uld");
            Assert.AreEqual(2f / 12f, counts[SiteKind.Village] / (float)draws, 0.03f, "village");

            // Une chance nulle : jamais tiré.
            for (int seed = 1; seed <= 500; seed++)
            {
                Assert.AreNotEqual(SiteKind.RuinedTemple, MissionMapRules.ChooseSite(new MapRandom(seed), new[] { 2, 0, 3, 3, 1 }));
            }
        }

        [Test]
        public void EnvironmentData_GivesItsSiteChancesAndVillageShares_ToTheGenerator()
        {
            var environment = ScriptableObject.CreateInstance<MapEnvironmentData>();
            try
            {
                MapGenerationSettings forest = environment.CreateGenerationSettings();
                CollectionAssert.AreEqual(new[] { 1, 1, 1, 1, 1 }, forest.SiteWeights, "par défaut : chances égales");
                Assert.AreEqual(0.45f, forest.VillageStoneShare, 1e-6f);
                Assert.AreEqual(0.40f, forest.VillageAdobeShare, 1e-6f);
                Assert.AreEqual(0.15f, forest.VillageWoodShare, 1e-6f);

                environment.ConfigureSites(new[] { 2, 3, 3, 3, 1 }, 0.25f, 0.75f, 0f, null, null, null);
                MapGenerationSettings desert = environment.CreateGenerationSettings();
                CollectionAssert.AreEqual(new[] { 2, 3, 3, 3, 1 }, desert.SiteWeights);
                Assert.AreEqual(0f, desert.VillageWoodShare);
                MapGenerationSettings copy = desert.Clone();
                copy.SiteWeights[0] = 9;
                Assert.AreEqual(2, desert.SiteWeights[0], "la copie des réglages a ses propres chances");
            }
            finally
            {
                Object.DestroyImmediate(environment);
            }
        }

        [Test]
        public void Village_HousesFollowTheSharesOfTheEnvironment()
        {
            var styles = new HashSet<StructureStyle>();
            for (int seed = 1; seed <= 12; seed++)
            {
                // Désert : terre crue et pierre, jamais de bois.
                MapGenerationSettings settings = SiteSettings(SiteKind.Village, 48, 48);
                settings.IsolatedStructureCount = 0;
                settings.VillageStoneShare = 0.25f;
                settings.VillageAdobeShare = 0.75f;
                settings.VillageWoodShare = 0f;
                MapLayout layout = MapGenerator.Generate(settings, seed * 13);
                foreach (MapStructure structure in layout.Structures)
                {
                    Assert.AreNotEqual(StructureStyle.Wood, structure.Style, $"graine {seed * 13} : maison de bois au désert");
                    styles.Add(structure.Style);
                }
            }
            CollectionAssert.Contains(styles, StructureStyle.Adobe, "maisons de terre crue");

            // Neige : bois et pierre, jamais de terre crue.
            for (int seed = 1; seed <= 12; seed++)
            {
                MapGenerationSettings settings = SiteSettings(SiteKind.Village, 48, 48);
                settings.IsolatedStructureCount = 0;
                settings.VillageStoneShare = 0.3f;
                settings.VillageAdobeShare = 0f;
                settings.VillageWoodShare = 0.7f;
                foreach (MapStructure structure in MapGenerator.Generate(settings, seed * 17).Structures)
                {
                    Assert.AreNotEqual(StructureStyle.Adobe, structure.Style, $"graine {seed * 17} : maison de terre crue dans la neige");
                }
            }
        }

        [Test]
        public void ResolveStyle_EnvironmentMaterials_ReplaceThoseOfTheKit_FieldByField()
        {
            var created = new List<Object>();
            Material NewMaterial(string name)
            {
                var material = new Material(Shader.Find("Hidden/InternalErrorShader")) { name = name };
                created.Add(material);
                return material;
            }
            var kit = ScriptableObject.CreateInstance<StructureKitData>();
            var environment = ScriptableObject.CreateInstance<MapEnvironmentData>();
            created.Add(kit);
            created.Add(environment);
            try
            {
                Material woodWall = NewMaterial("woodWall"), woodRoof = NewMaterial("woodRoof"), woodTrim = NewMaterial("woodTrim");
                Material stoneWall = NewMaterial("stoneWall"), snowyRoof = NewMaterial("snowyRoof"), tent = NewMaterial("tent");
                Material kitPath = NewMaterial("kitPath"), sandPath = NewMaterial("sandPath");
                kit.Configure(new[]
                {
                    new StructureKitData.StyleMaterials { style = StructureStyle.Wood, wall = woodWall, roof = woodRoof, trim = woodTrim },
                    new StructureKitData.StyleMaterials { style = StructureStyle.Stone, wall = stoneWall }
                }, null, null, null, null, null, kitPath);

                Assert.AreSame(woodRoof, MapEnvironmentData.ResolveStyle(null, kit, StructureStyle.Wood).roof, "sans environnement : le kit");
                Assert.AreSame(kitPath, environment.GetPathTop(kit), "sans chemin propre : celui du kit");

                environment.ConfigureSites(null, 0.45f, 0.4f, 0.15f, new[]
                {
                    new StructureKitData.StyleMaterials { style = StructureStyle.Wood, roof = snowyRoof },
                    new StructureKitData.StyleMaterials { style = StructureStyle.Canvas, wall = tent, roof = tent }
                }, null, sandPath);

                StructureKitData.StyleMaterials wood = MapEnvironmentData.ResolveStyle(environment, kit, StructureStyle.Wood);
                Assert.AreSame(snowyRoof, wood.roof, "toit remplacé par l'environnement");
                Assert.AreSame(woodWall, wood.wall, "murs gardés du kit");
                Assert.AreSame(woodTrim, wood.trim);
                Assert.AreSame(woodRoof, kit.GetStyle(StructureStyle.Wood).roof, "le kit lui-même n'est pas modifié");
                Assert.AreSame(stoneWall, MapEnvironmentData.ResolveStyle(environment, kit, StructureStyle.Stone).wall, "style non remplacé");
                Assert.AreSame(tent, MapEnvironmentData.ResolveStyle(environment, kit, StructureStyle.Canvas).wall, "style absent du kit");
                Assert.AreSame(sandPath, environment.GetPathTop(kit));
            }
            finally
            {
                foreach (Object item in created)
                {
                    Object.DestroyImmediate(item);
                }
            }
        }

        // ------------------------------------------------------------------
        // Particularités du relief et de la végétation
        // ------------------------------------------------------------------

        [Test]
        public void ApplyVariant_ChangesTheReliefAndTheTrees_AndAddsTheLiquid()
        {
            var plain = new MapGenerationSettings();

            MapGenerationSettings standard = plain.Clone();
            MissionMapRules.ApplyVariant(standard, TerrainVariant.Standard, LiquidKind.None);
            Assert.AreEqual(plain.HillCoverage, standard.HillCoverage);
            Assert.AreEqual(plain.TreeDensity, standard.TreeDensity);
            Assert.AreEqual(LiquidKind.None, standard.Liquid);
            Assert.IsFalse(standard.ConnectIsolatedHighGround, "cartes d'avant inchangées");

            // Le désert n'a qu'un niveau de hauteur : un canyon en a deux, et bien plus de falaises.
            MapGenerationSettings canyon = plain.Clone();
            canyon.MaxLevel = 1;
            MissionMapRules.ApplyVariant(canyon, TerrainVariant.Canyon, LiquidKind.None);
            Assert.AreEqual(2, canyon.MaxLevel);
            Assert.GreaterOrEqual(canyon.HillCoverage, 0.36f);
            Assert.LessOrEqual(canyon.HillCoverage, 0.45f);
            Assert.GreaterOrEqual(canyon.HighGroundShare, 0.5f);
            Assert.IsTrue(canyon.ConnectIsolatedHighGround, "les hauteurs isolées sont reliées par une rampe");

            MapGenerationSettings dense = plain.Clone();
            MissionMapRules.ApplyVariant(dense, TerrainVariant.Dense, LiquidKind.None);
            Assert.AreEqual(plain.TreeDensity * 1.8f, dense.TreeDensity, 1e-5f);

            MapGenerationSettings open = plain.Clone();
            MissionMapRules.ApplyVariant(open, TerrainVariant.Open, LiquidKind.Sea);
            Assert.AreEqual(plain.TreeDensity * 0.35f, open.TreeDensity, 1e-5f);
            Assert.AreEqual(plain.RockDensity, open.RockDensity, "autant de rochers : il reste des couvertures");
            Assert.AreEqual(LiquidKind.Sea, open.Liquid);
            Assert.AreEqual(MissionMapRules.SeaCoverage, open.LiquidCoverage);

            MapGenerationSettings lava = plain.Clone();
            MissionMapRules.ApplyVariant(lava, TerrainVariant.Standard, LiquidKind.Lava);
            Assert.AreEqual(MissionMapRules.LavaCoverage, lava.LiquidCoverage);
        }

        [Test]
        public void Generate_Variants_ChangeTheMap_CanyonHigher_JungleDenser_PlainMoreOpen()
        {
            int high = 0, highCanyon = 0, trees = 0, treesDense = 0, treesOpen = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                MapLayout standard = MapGenerator.Generate(VariantSettings(TerrainVariant.Standard), seed);
                MapLayout canyon = MapGenerator.Generate(VariantSettings(TerrainVariant.Canyon), seed);
                MapLayout dense = MapGenerator.Generate(VariantSettings(TerrainVariant.Dense), seed);
                MapLayout open = MapGenerator.Generate(VariantSettings(TerrainVariant.Open), seed);
                high += CountRaised(standard);
                highCanyon += CountRaised(canyon);
                trees += CountObjects(standard, MapLayout.TreeSymbol);
                treesDense += CountObjects(dense, MapLayout.TreeSymbol);
                treesOpen += CountObjects(open, MapLayout.TreeSymbol);
                Assert.IsEmpty(canyon.Validate(), $"canyon, graine {seed}");
                AssertEveryWalkableCellIsReachable(canyon, $"canyon, graine {seed}");
            }
            Assert.Greater(highCanyon, high * 1.3f, "canyon : plus de hauteurs");
            Assert.Greater(treesDense, trees * 1.3f, "jungle : plus d'arbres");
            Assert.Less(treesOpen, trees * 0.6f, "plaine : moins d'arbres");
        }

        private static MapGenerationSettings VariantSettings(TerrainVariant terrain)
        {
            MapGenerationSettings settings = SiteSettings(SiteKind.None, 48, 48);
            MissionMapRules.ApplyVariant(settings, terrain, LiquidKind.None);
            return settings;
        }

        /// <summary>Toutes les cases praticables du plan sont accessibles à pied depuis la zone d'arrivée (vraies règles de déplacement).</summary>
        private static void AssertEveryWalkableCellIsReachable(MapLayout layout, string context)
        {
            TacticalGrid grid = StructureTests.BuildGrid(layout);
            var start = new GridPosition(layout.SoldierStarts[0].X, layout.SoldierStarts[0].Z);
            ReachableArea area = new GridPathfinder().ComputeReachableArea(grid, start, grid.CellIndexCount, 1);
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
            Assert.IsEmpty(unreachable, $"{context} : cases inaccessibles {string.Join(" ", unreachable)}\n{layout.ToText()}");
        }

        private static int CountRaised(MapLayout layout)
        {
            int count = 0;
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    count += layout.GetLevel(x, z) > 0 ? 1 : 0;
                }
            }
            return count;
        }

        private static int CountObjects(MapLayout layout, char symbol)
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

        // ------------------------------------------------------------------
        // Eau et lave
        // ------------------------------------------------------------------

        private static MapGenerationSettings SiteSettings(SiteKind site, int width, int depth)
        {
            var settings = new MapGenerationSettings { Width = width, Depth = depth, SquadSize = 4, Site = site, IsolatedStructureCount = 5 };
            settings.EnemyGroups.Add(new[] { "officier", "jaffa", "jaffa" });
            settings.EnemyGroups.Add(new[] { "jaffa", "zat" });
            settings.EnemyGroups.Add(new[] { "jaffa", "jaffa" });
            return settings;
        }

        [TestCase(LiquidKind.Ponds)]
        [TestCase(LiquidKind.Sea)]
        [TestCase(LiquidKind.Lava)]
        public void Generate_WithLiquid_PutsItOnFreeFlatGround_AwayFromTheGateAndTheSite_AndEveryCellStaysReachable(LiquidKind liquid)
        {
            char symbol = liquid == LiquidKind.Lava ? MapLayout.LavaSymbol : MapLayout.WaterSymbol;
            char otherSymbol = liquid == LiquidKind.Lava ? MapLayout.WaterSymbol : MapLayout.LavaSymbol;
            const int maps = 15;
            int mapsWithLiquid = 0;
            float share = 0f;
            for (int i = 0; i < maps; i++)
            {
                SiteKind site = MissionMapRules.SiteKinds[i % MissionMapRules.SiteKinds.Length];
                int width = i % 2 == 0 ? 48 : 56;
                int depth = i % 3 == 0 ? 56 : 48;
                int seed = 300 + i * 37 + (int)liquid;
                MapGenerationSettings settings = SiteSettings(site, width, depth);
                MissionMapRules.ApplyVariant(settings, TerrainVariant.Standard, liquid);
                MapLayout layout = MapGenerator.Generate(settings, seed);
                string context = $"{liquid}, {site}, graine {seed}";

                List<string> errors = layout.Validate();
                Assert.IsEmpty(errors, context + " : " + string.Join("\n", errors));
                int count = 0;
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        char cell = layout.GetObject(x, z);
                        Assert.AreNotEqual(otherSymbol, cell, context + " : mauvaise sorte de liquide");
                        if (cell != symbol)
                        {
                            continue;
                        }
                        count++;
                        string where = $"{context}, case ({x}, {z})";
                        Assert.AreEqual(0, layout.GetLevel(x, z), where + " : liquide en hauteur");
                        Assert.AreEqual(RampDirection.None, layout.GetRamp(x, z), where + " : sur une rampe");
                        Assert.IsFalse(layout.IsDeploymentCell(x, z), where + " : dans la zone d'arrivée");
                        Assert.IsFalse(layout.IsGateFootprint(x, z), where + " : sous la porte");
                        Assert.IsFalse(layout.IsPath(x, z), where + " : sur un chemin");
                        Assert.Less(layout.GetStructureAt(x, z), 0, where + " : dans un bâtiment");
                        Assert.IsFalse(layout.SiteArea.Contains(new Vector2Int(x, z)), where + " : dans le site");
                        AssertNoPropAround(layout, x, z, where);
                    }
                }
                mapsWithLiquid += count > 0 ? 1 : 0;
                share += count / (float)(width * depth);

                // Toutes les cases praticables restent accessibles depuis la zone d'arrivée (gués, îlots noyés).
                AssertEveryWalkableCellIsReachable(layout, context);
                foreach (EnemyStart enemy in layout.EnemyStarts)
                {
                    Assert.IsFalse(MapLayout.IsLiquidSymbol(layout.GetObject(enemy.X, enemy.Z)), $"{context} : ennemi '{enemy.Letter}' dans le liquide");
                }
            }
            Assert.GreaterOrEqual(mapsWithLiquid, maps - 1, $"{liquid} : cartes sans liquide");
            float average = share / maps;
            float wanted = liquid == LiquidKind.Sea ? MissionMapRules.SeaCoverage
                : liquid == LiquidKind.Lava ? MissionMapRules.LavaCoverage : MissionMapRules.PondCoverage;
            Assert.Greater(average, wanted * 0.25f, $"{liquid} : trop peu de liquide ({average:P1})");
            Assert.Less(average, wanted * 1.6f, $"{liquid} : trop de liquide ({average:P1})");
        }

        /// <summary>Caisses, tonneaux, colonnes et autres objets posés avec les bâtiments (avant l'eau et la lave).</summary>
        private static readonly char[] PropSymbols =
        {
            MapLayout.CrateSymbol, MapLayout.BarrelSymbol, MapLayout.ColumnSymbol,
            MapLayout.StatueSymbol, MapLayout.BrazierSymbol, MapLayout.FirePitSymbol,
        };

        /// <summary>
        /// Une case de sol au moins entre le liquide et ces objets, diagonales comprises : une caisse ne flotte jamais au milieu
        /// d'une mare et reste accessible.
        /// </summary>
        private static void AssertNoPropAround(MapLayout layout, int x, int z, string where)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx != 0 || dz != 0) && layout.IsInside(x + dx, z + dz))
                    {
                        char neighbor = layout.GetObject(x + dx, z + dz);
                        Assert.AreEqual(-1, System.Array.IndexOf(PropSymbols, neighbor),
                            $"{where} : touche l'objet '{neighbor}' de la case ({x + dx}, {z + dz})");
                    }
                }
            }
        }

        [Test]
        public void Generate_EachProposedEnvironment_LikeTheMissionDoes_GivesAValidMapForEverySeed()
        {
            // Mêmes étapes que MissionMapBuilder.ChooseLayout, avec les vrais fichiers d'environnement du projet :
            // une carte invalide ferait jouer la carte de test à la place.
            var environments = new Dictionary<string, MapEnvironmentData>();
            foreach ((string id, string file) in new[]
                { (EnvironmentChoice.Forest, "Forest"), (EnvironmentChoice.Desert, "Desert"), (EnvironmentChoice.Snow, "Snow") })
            {
                var data = UnityEditor.AssetDatabase.LoadAssetAtPath<MapEnvironmentData>($"Assets/Data/Maps/Environment_{file}.asset");
                if (data == null)
                {
                    Assert.Ignore($"Environment_{file}.asset absent : reconstruire la scène CombatTest.");
                }
                Assert.AreEqual(id, data.Id, file);
                environments[id] = data;
            }

            var failures = new List<string>();
            foreach (string description in DiscoveryRules.DefaultEnvironments)
            {
                for (int i = 1; i <= 12; i++)
                {
                    MissionPlan plan = MissionPlanner.CreatePlanFromDescription(description, false, i * 7919 + description.Length);
                    MapGenerationSettings settings = MissionMapRules.CreateSettings(environments[plan.environmentId].CreateGenerationSettings(),
                        plan.type, plan.seed, 4);
                    MissionMapRules.ApplyVariant(settings, plan.terrain, plan.liquid);
                    MapLayout layout;
                    try
                    {
                        layout = MapGenerator.Generate(settings, plan.seed);
                    }
                    catch (System.InvalidOperationException exception)
                    {
                        failures.Add($"{description}, graine {plan.seed} : {exception.Message}");
                        continue;
                    }
                    AssertEveryWalkableCellIsReachable(layout, $"{description}, graine {plan.seed}");
                    for (int z = 0; z < layout.Depth; z++)
                    {
                        for (int x = 0; x < layout.Width; x++)
                        {
                            if (MapLayout.IsLiquidSymbol(layout.GetObject(x, z)))
                            {
                                AssertNoPropAround(layout, x, z, $"{description}, graine {plan.seed}, case ({x}, {z})");
                            }
                        }
                    }
                }
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void Generate_WithoutLiquid_GivesTheSameMapAsBefore_AndHasNoLiquid()
        {
            // Sans liquide demandé, aucun tirage n'est fait : la carte est celle qu'on obtient sans aucun réglage de liquide.
            MapGenerationSettings settings = SiteSettings(SiteKind.Village, 48, 48);
            MapGenerationSettings withCoverage = settings.Clone();
            withCoverage.LiquidCoverage = 0.3f;
            MapLayout layout = MapGenerator.Generate(settings, 4242);
            Assert.AreEqual(layout.ToText(), MapGenerator.Generate(withCoverage, 4242).ToText());
            Assert.AreEqual(0, CountObjects(layout, MapLayout.WaterSymbol) + CountObjects(layout, MapLayout.LavaSymbol));
        }

        [Test]
        public void MapLayout_Liquids_AreReadBackFromText_AndOnlyAllowedOnTheGround()
        {
            MapLayout layout = MapLayout.CreateEmpty(8, 8);
            layout.SetObject(2, 2, MapLayout.WaterSymbol);
            layout.SetObject(5, 5, MapLayout.LavaSymbol);
            Assert.IsEmpty(layout.Validate());
            Assert.IsTrue(MapLayout.IsLiquidSymbol(MapLayout.WaterSymbol) && MapLayout.IsLiquidSymbol(MapLayout.LavaSymbol));
            Assert.IsFalse(MapLayout.IsLiquidSymbol(MapLayout.TreeSymbol));

            MapLayout parsed = MapLayout.Parse(layout.ToText(), "texte");
            Assert.AreEqual(MapLayout.WaterSymbol, parsed.GetObject(2, 2));
            Assert.AreEqual(MapLayout.LavaSymbol, parsed.GetObject(5, 5));

            layout.SetLevel(5, 5, 1);
            List<string> errors = layout.Validate();
            Assert.AreEqual(1, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("(5, 5)", errors[0]);
        }

        [Test]
        public void LiquidMesh_CoversTheCentersOfTheLiquidCells_NeverThoseOfTheDryCells_FacesUp_AndStaysInsideTheMap()
        {
            MapLayout layout = MapLayout.CreateEmpty(8, 8);
            // Mare en L contre le bord ouest, une case seule et deux cases en diagonale (le cas difficile des « carrés qui marchent »).
            foreach ((int x, int z) in new[] { (0, 2), (1, 2), (1, 3), (2, 3), (5, 5), (6, 0), (7, 1) })
            {
                layout.SetObject(x, z, MapLayout.WaterSymbol);
            }
            Assert.IsNull(MapWorldBuilder.BuildLiquidMesh(layout, MapLayout.LavaSymbol, 0.03f), "pas de lave : pas de maillage");

            Mesh mesh = MapWorldBuilder.BuildLiquidMesh(layout, MapLayout.WaterSymbol, 0.03f);
            try
            {
                Assert.IsNotNull(mesh);
                Vector3[] vertices = mesh.vertices;
                int[] triangles = mesh.triangles;
                foreach (Vector3 vertex in vertices)
                {
                    Assert.AreEqual(0.03f, vertex.y, 1e-5f);
                    Assert.That(vertex.x, Is.InRange(0f, 8f));
                    Assert.That(vertex.z, Is.InRange(0f, 8f));
                }
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                    Assert.Greater(Vector3.Cross(b - a, c - a).y, 0f, $"triangle {t / 3} tourné vers le bas");
                }
                for (int z = 0; z < 8; z++)
                {
                    for (int x = 0; x < 8; x++)
                    {
                        bool liquid = layout.GetObject(x, z) == MapLayout.WaterSymbol;
                        Assert.AreEqual(liquid, IsCovered(vertices, triangles, new Vector2(x + 0.5f, z + 0.5f)), $"centre de la case ({x}, {z})");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        private static bool IsCovered(Vector3[] vertices, int[] triangles, Vector2 point)
        {
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                float d1 = Cross(new Vector2(b.x - a.x, b.z - a.z), new Vector2(point.x - a.x, point.y - a.z));
                float d2 = Cross(new Vector2(c.x - b.x, c.z - b.z), new Vector2(point.x - b.x, point.y - b.z));
                float d3 = Cross(new Vector2(a.x - c.x, a.z - c.z), new Vector2(point.x - c.x, point.y - c.z));
                bool negative = d1 < -1e-5f || d2 < -1e-5f || d3 < -1e-5f;
                bool positive = d1 > 1e-5f || d2 > 1e-5f || d3 > 1e-5f;
                if (!(negative && positive))
                {
                    return true; // dans le triangle ou sur son bord
                }
            }
            return false;
        }

        private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        [Test]
        public void Scan_WaterAndLava_MakeTheirCellsUncrossable_KeepTheirGround_AndLetTheSightThrough()
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            int obstacleLayer = LayerMask.NameToLayer("Obstacle");
            int waterLayer = LayerMask.NameToLayer("Water");
            if (groundLayer < 0 || obstacleLayer < 0 || waterLayer < 0)
            {
                Assert.Ignore("Calques « Ground », « Obstacle » et « Water » absents du projet.");
            }

            // Mare de 2 × 2 cases (x et z de 3 à 4) et une case de lave (7, 1), sur un sol plat de 10 × 6 cases.
            MapLayout layout = MapLayout.CreateEmpty(10, 6);
            layout.SetObject(3, 3, MapLayout.WaterSymbol);
            layout.SetObject(4, 3, MapLayout.WaterSymbol);
            layout.SetObject(3, 4, MapLayout.WaterSymbol);
            layout.SetObject(4, 4, MapLayout.WaterSymbol);
            layout.SetObject(7, 1, MapLayout.LavaSymbol);

            var before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            var environment = ScriptableObject.CreateInstance<MapEnvironmentData>();
            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            try
            {
                environment.ConfigureLiquids(material, material, new Color(1f, 0.45f, 0.12f));
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.layer = groundLayer;
                ground.transform.position = new Vector3(5f, -0.5f, 3f);
                ground.transform.localScale = new Vector3(10f, 1f, 6f);
                Transform liquids = MapWorldBuilder.BuildLiquids(layout, environment, waterLayer);
                Assert.AreEqual(1, liquids.GetComponentsInChildren<Light>().Length, "une lumière au-dessus de la lave");
                foreach (MeshCollider surface in liquids.GetComponentsInChildren<MeshCollider>())
                {
                    Assert.AreEqual(waterLayer, surface.gameObject.layer, surface.name);
                }

                var manager = new GameObject("Grid").AddComponent<GridManager>();
                manager.Configure(10, 6, 1f, Vector3.zero, 1 << groundLayer, 1 << obstacleLayer, 1 << waterLayer);
                manager.Scan();
                TacticalGrid grid = manager.Grid;

                for (int z = 0; z < 6; z++)
                {
                    for (int x = 0; x < 10; x++)
                    {
                        GridCell cell = grid.GetCell(new GridPosition(x, z));
                        bool liquid = MapLayout.IsLiquidSymbol(layout.GetObject(x, z));
                        string where = $"case ({x}, {z})";
                        Assert.AreEqual(liquid, cell.IsLiquid, where);
                        Assert.AreEqual(!liquid, cell.IsWalkable, where);
                        Assert.IsTrue(cell.HasGround, where + " : le sol reste sous l'eau (brouillard de guerre, vue)");
                        Assert.IsFalse(cell.HasObstacle, where + " : l'eau n'est pas un obstacle, elle ne protège pas");
                        Assert.AreEqual(0f, cell.SurfaceHeight, 0.01f, where);
                    }
                }

                // On contourne la mare ; la vue et les tirs passent au-dessus.
                ReachableArea area = new GridPathfinder().ComputeReachableArea(grid, new GridPosition(2, 3), 40, 1);
                Assert.IsFalse(area.IsReachable(new GridPosition(3, 3)));
                Assert.IsTrue(area.IsReachable(new GridPosition(5, 3)), "la mare se contourne");
                LayerMask sightBlockers = (1 << groundLayer) | (1 << obstacleLayer);
                Assert.IsTrue(TargetFinder.CanSeeFrom(grid, new GridPosition(1, 3), new GridPosition(6, 4), 20f, sightBlockers), "vue au-dessus de l'eau");
            }
            finally
            {
                foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (before.Contains(root))
                    {
                        continue;
                    }
                    // Maillages de l'eau et de la lave créés par le test (pas ceux de Unity, comme celui du cube).
                    foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
                    {
                        if (filter.sharedMesh != null && filter.sharedMesh.name.StartsWith("Liquid_"))
                        {
                            Object.DestroyImmediate(filter.sharedMesh);
                        }
                    }
                    Object.DestroyImmediate(root);
                }
                Object.DestroyImmediate(environment);
                Object.DestroyImmediate(material);
            }
        }

        // ------------------------------------------------------------------
        // Éclairage
        // ------------------------------------------------------------------

        [Test]
        public void LightingPresets_NightIsDarkerThanDusk_DuskDarkerThanDay_InEveryEnvironment()
        {
            foreach (string id in new[] { EnvironmentChoice.Forest, EnvironmentChoice.Desert, EnvironmentChoice.Snow })
            {
                MapLightingPreset day = MapLightingPreset.CreateDefault(id, TimeOfDay.Day);
                MapLightingPreset dusk = MapLightingPreset.CreateDefault(id, TimeOfDay.Dusk);
                MapLightingPreset night = MapLightingPreset.CreateDefault(id, TimeOfDay.Night);
                Assert.Less(night.sunIntensity, dusk.sunIntensity, id);
                Assert.LessOrEqual(dusk.sunIntensity, day.sunIntensity, id);
                Assert.Less(night.skyAmbient.grayscale, day.skyAmbient.grayscale, id + " : lumière ambiante");
                Assert.Less(night.skyExposure, day.skyExposure, id + " : ciel");
                Assert.Less(dusk.sunPitch, day.sunPitch, id + " : soleil bas au crépuscule");
            }

            // Les réglages copiés dans les données de l'environnement sont indépendants.
            MapLightingPreset original = MapLightingPreset.CreateDefault(EnvironmentChoice.Forest, TimeOfDay.Day);
            MapLightingPreset copy = original.Clone();
            copy.sunIntensity = 0f;
            Assert.AreNotEqual(0f, original.sunIntensity);
        }

        [Test]
        public void LightingController_AppliesTheSunTheAmbientLightTheMistAndTheSky()
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader == null)
            {
                Assert.Ignore("Shader « Skybox/Procedural » introuvable.");
            }

            // Réglages de la scène, remis à la fin.
            AmbientMode ambientMode = RenderSettings.ambientMode;
            Color skyColor = RenderSettings.ambientSkyColor, equatorColor = RenderSettings.ambientEquatorColor, groundColor = RenderSettings.ambientGroundColor;
            float ambientIntensity = RenderSettings.ambientIntensity, reflectionIntensity = RenderSettings.reflectionIntensity;
            bool fog = RenderSettings.fog;
            FogMode fogMode = RenderSettings.fogMode;
            Color fogColor = RenderSettings.fogColor;
            float fogDensity = RenderSettings.fogDensity;
            Material skybox = RenderSettings.skybox;
            Light sceneSun = RenderSettings.sun;

            var sunObject = new GameObject("Sun");
            var controllerObject = new GameObject("Lighting");
            var sky = new Material(skyShader) { name = "Sky" };
            Material copiedSky = null;
            try
            {
                var sun = sunObject.AddComponent<Light>();
                sun.type = LightType.Directional;
                var controller = controllerObject.AddComponent<MapLightingController>();
                controller.Configure(sun, sky);

                MapLightingPreset night = MapLightingPreset.CreateDefault(EnvironmentChoice.Snow, TimeOfDay.Night);
                controller.Apply(night, TimeOfDay.Night, false);
                Assert.AreEqual(TimeOfDay.Night, controller.AppliedTime);
                Assert.IsFalse(controller.AppliedMist);
                Assert.AreEqual(night.sunIntensity, sun.intensity, 1e-4f);
                AssertColor(night.sunColor, sun.color, "couleur de la lune");
                Assert.Less(Quaternion.Angle(Quaternion.Euler(night.sunPitch, MapLightingController.SunYaw(TimeOfDay.Night), 0f), sun.transform.rotation), 0.1f);
                Assert.IsTrue(RenderSettings.sun == sun, "la lumière de la carte est le soleil de la scène");
                Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);
                AssertColor(night.skyAmbient, RenderSettings.ambientSkyColor, "lumière du ciel");
                AssertColor(night.groundAmbient, RenderSettings.ambientGroundColor, "lumière du sol");
                Assert.IsTrue(RenderSettings.fog);
                Assert.AreEqual(FogMode.ExponentialSquared, RenderSettings.fogMode);
                Assert.AreEqual(night.fogDensity, RenderSettings.fogDensity, 1e-6f);
                copiedSky = RenderSettings.skybox;
                Assert.IsNotNull(copiedSky);
                Assert.IsTrue(copiedSky != sky, "le ciel est une copie : le modèle reste intact");
                Assert.AreEqual(night.skyExposure, copiedSky.GetFloat("_Exposure"), 1e-4f);

                // Carte brumeuse : brume plus épaisse, même copie du ciel.
                MapLightingPreset day = MapLightingPreset.CreateDefault(EnvironmentChoice.Forest, TimeOfDay.Day);
                controller.Apply(day, TimeOfDay.Day, true);
                Assert.IsTrue(controller.AppliedMist);
                Assert.Greater(RenderSettings.fogDensity, day.fogDensity * 1.5f, "brume épaisse");
                Assert.LessOrEqual(RenderSettings.fogDensity, 0.0201f, "mais la carte reste visible");

                // Nuit brumeuse : la brume, déjà plus dense la nuit, ne dépasse pas le plafond.
                controller.Apply(night, TimeOfDay.Night, true);
                Assert.AreEqual(0.02f, RenderSettings.fogDensity, 1e-5f);
                controller.Apply(day, TimeOfDay.Day, true);
                Assert.IsTrue(RenderSettings.skybox == copiedSky, "la même copie du ciel est réutilisée");
                Assert.AreEqual(day.sunIntensity, sun.intensity, 1e-4f);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(day.sunPitch, MapLightingController.SunYaw(TimeOfDay.Day), 0f), sun.transform.rotation), 0.1f);
            }
            finally
            {
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientSkyColor = skyColor;
                RenderSettings.ambientEquatorColor = equatorColor;
                RenderSettings.ambientGroundColor = groundColor;
                RenderSettings.ambientIntensity = ambientIntensity;
                RenderSettings.reflectionIntensity = reflectionIntensity;
                RenderSettings.fog = fog;
                RenderSettings.fogMode = fogMode;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogDensity = fogDensity;
                RenderSettings.skybox = skybox;
                RenderSettings.sun = sceneSun;
                Object.DestroyImmediate(controllerObject);
                Object.DestroyImmediate(sunObject);
                Object.DestroyImmediate(sky);
                if (copiedSky != null && copiedSky != skybox)
                {
                    Object.DestroyImmediate(copiedSky);
                }
            }
        }

        private static void AssertColor(Color expected, Color actual, string message)
        {
            Assert.AreEqual(expected.r, actual.r, 0.002f, message + " (rouge)");
            Assert.AreEqual(expected.g, actual.g, 0.002f, message + " (vert)");
            Assert.AreEqual(expected.b, actual.b, 0.002f, message + " (bleu)");
        }
    }
}
