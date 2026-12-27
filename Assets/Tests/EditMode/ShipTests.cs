using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Abordage d'un vaisseau goa'uld (étape 84) : le plan des salles, l'environnement, la mission.</summary>
    public sealed class ShipTests
    {
        private const string Description = "Vaisseau goa'uld en orbite. Un ha'tak de la flotte de Montu.";

        private static MapLayout Generate(int seed, MissionType type = MissionType.Elimination, int squad = 6, int threat = 5)
        {
            MapGenerationSettings settings = MissionMapRules.CreateSettings(null, type, seed, squad, threat);
            MissionMapRules.ApplyStory(settings, SiteKind.GoauldShip, null);
            return MapGenerator.Generate(settings, seed);
        }

        [Test]
        public void EveryPlan_IsValid_AndEveryRoomCanBeReached()
        {
            MissionType[] types = MissionTypeRules.All;
            for (int seed = 1; seed <= 120; seed++)
            {
                MissionType type = types[seed % types.Length];
                int squad = 1 + seed % 6;
                string context = $"graine {seed}, {type}";
                MapLayout layout = Generate(seed, type, squad, 1 + seed % 8);
                Assert.IsEmpty(layout.Validate(), context);
                Assert.AreEqual(ShipPlanner.Width, layout.Width, context);
                Assert.AreEqual(ShipPlanner.Depth, layout.Depth, context);
                Assert.AreEqual(squad, layout.SoldierStarts.Count, context);
                Assert.IsTrue(layout.HasDialDevice, context + " : il faut pouvoir rentrer");

                // Toute case libre à l'intérieur est atteinte depuis l'arrivée, aucune à l'extérieur.
                var start = new Vector2Int(layout.SoldierStarts[0].X, layout.SoldierStarts[0].Z);
                HashSet<Vector2Int> reached = Reach(layout, start);
                for (int z = 0; z < layout.Depth; z++)
                {
                    for (int x = 0; x < layout.Width; x++)
                    {
                        bool inside = x > 0 && z > 0 && x < layout.Width - 1 && z < layout.Depth - 1;
                        bool free = layout.GetObject(x, z) == MapLayout.EmptySymbol && !layout.IsGateFootprint(x, z);
                        Assert.AreEqual(inside && free, reached.Contains(new Vector2Int(x, z)), $"{context}, case ({x}, {z})");
                    }
                }

                Assert.AreEqual(SiteKind.GoauldShip, layout.Site, context);
                if (MissionTypeRules.GetObjectiveSymbol(type) != MapLayout.EmptySymbol)
                {
                    Assert.IsTrue(layout.SiteArea.Contains(layout.ObjectiveCell), context + " : l'objectif est dans la salle du trône");
                }
            }
        }

        [Test]
        public void Enemies_GuardTheThroneRoom_AndNobodyWaitsInFrontOfTheGate()
        {
            for (int seed = 1; seed <= 60; seed++)
            {
                MapLayout layout = Generate(seed, MissionType.Elimination, 6, 1 + seed % 8);
                Assert.Greater(layout.EnemyStarts.Count, 0);
                bool sawGuard = false, sawOther = false;
                foreach (EnemyStart enemy in layout.EnemyStarts)
                {
                    var cell = new Vector2Int(enemy.X, enemy.Z);
                    bool inThroneRoom = layout.SiteArea.Contains(cell);
                    sawGuard |= inThroneRoom;
                    sawOther |= !inThroneRoom;
                    Assert.IsFalse(ShipPlanner.LowerDeck.Contains(cell), $"graine {seed} : ennemi sur le pont d'arrivée en {cell}");
                }
                Assert.IsTrue(sawGuard && sawOther, $"graine {seed} : des gardes dans la salle du trône et d'autres ailleurs");
            }
        }

        [Test]
        public void ThePlanChanges_FromOneShipToAnother()
        {
            Assert.AreEqual(Describe(Generate(7)), Describe(Generate(7)));
            var walls = new HashSet<int>();
            var decks = new HashSet<ShipPlanner.MiddleDeck>();
            for (int seed = 1; seed <= 40; seed++)
            {
                walls.Add(Generate(seed).CountEdges(EdgeKind.Wall) * 1000 + Generate(seed).CountEdges(EdgeKind.Door));
                decks.Add(new ShipPlanner(MapLayout.CreateEmpty(ShipPlanner.Width, ShipPlanner.Depth), new MapRandom(seed)).Deck);
            }
            Assert.AreEqual(3, decks.Count, "les trois ponts centraux sortent");
            Assert.Greater(walls.Count, 12, "les portes changent aussi");
        }

        [Test]
        public void TheDescription_LeadsAboard_WithoutNightNorWeather()
        {
            Assert.AreEqual(EnvironmentChoice.Ship, EnvironmentResolver.Resolve(Description).EnvironmentId);
            StringAssert.Contains("vaisseau", EnvironmentResolver.Describe(Description));
            Assert.AreEqual(EnvironmentChoice.Forest, EnvironmentResolver.Resolve("Forêt tempérée. Un vaisseau écrasé.").EnvironmentId, "seule la première phrase compte");
            for (int seed = 1; seed <= 20; seed++)
            {
                MissionPlan plan = MissionPlanner.CreatePlanFromDescription(Description, false, seed, MissionType.Sabotage);
                Assert.IsTrue(plan.IsInsideShip);
                Assert.AreEqual(TimeOfDay.Day, plan.timeOfDay);
                Assert.AreEqual(SiteKind.GoauldShip, plan.ImposedSite);
            }
            Assert.AreEqual(SiteKind.Temple, new MissionPlan { seed = 1, environmentId = EnvironmentChoice.Forest, site = SiteKind.Temple }.ImposedSite, "ailleurs, le site de l'histoire");
        }

        [Test]
        public void TheEnvironment_IsFoundThroughTheBase()
        {
            var insideBase = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>("Assets/Data/Maps/Environment_Base.asset");
            Assert.AreEqual(1, insideBase.LinkedEnvironments.Count);
            MapEnvironmentData ship = insideBase.LinkedEnvironments[0];
            Assert.AreEqual(EnvironmentChoice.Ship, ship.Id);
            Assert.IsNotNull(ship.GroundLayer);
            Assert.IsNotNull(ship.RampMesh);
            Assert.AreEqual(0f, ship.GetLighting(TimeOfDay.Day).fogDensity);
        }

        // ------------------------------------------------------------------
        // Campagne
        // ------------------------------------------------------------------

        private const int Day = 24;

        private static StoryRules CreateStory(ShipRules ships) => new StoryRules(null, 8, 12, 20, 1, ships: ships);

        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat") });
            state.storyInitialized = true;
            state.confidence = 50;
            return state;
        }

        [Test]
        public void AShip_StaysAFewDays_ThenLeavesWithoutAnyLoss()
        {
            CampaignState state = NewState();
            var rules = new ShipRules();
            StoryRules story = CreateStory(rules);
            var discovery = new DiscoveryRules(240, null);
            var random = new Random(3);
            CampaignShips.Progress(state, rules.FirstMinDays * Day - 1, story, discovery, random);
            Assert.IsFalse(CampaignShips.IsActive(state), "trop tôt");
            int hours = 0;
            while (!CampaignShips.IsActive(state) && hours < 60 * Day)
            {
                CampaignShips.Progress(state, 1, story, discovery, random);
                hours++;
            }
            Assert.LessOrEqual(hours, (rules.FirstMaxDays - rules.FirstMinDays) * Day + 1);
            Assert.AreEqual(1, state.storyNews.Count);
            string designation = state.ship.address.designation;
            StringAssert.Contains(designation, StoryText.FormatNewsBody(state.storyNews[0], state, story));
            Assert.AreEqual("HA'TAK À ABORDER", StoryText.FormatNewsTitle(state.storyNews[0], story));
            Assert.IsTrue(CampaignShips.IsShip(state, designation));
            var destinations = new List<IGateDestination>();
            CampaignShips.AddDestinations(state, destinations);
            Assert.AreEqual(designation, destinations[0].Designation);
            Assert.IsTrue(MissionPlanner.CreatePlan(destinations[0], false, 5).IsInsideShip);
            StringAssert.Contains("8 j", CampaignShips.FormatProgressLine(state));

            // La partie est sauvegardée et rechargée : le vaisseau est toujours là.
            CampaignState loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.IsTrue(CampaignShips.IsShip(loaded, designation));

            CampaignShips.Progress(state, rules.StayDays * Day, story, discovery, random);
            Assert.IsFalse(CampaignShips.IsActive(state));
            Assert.AreEqual(50, state.confidence);
            Assert.AreEqual(1, state.storyNews.Count, "rien à lire à son départ");
            Assert.AreEqual(string.Empty, CampaignShips.FormatProgressLine(state));
            Assert.GreaterOrEqual(state.ship.hoursToNext, rules.MinDays * Day);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Boarding_BringsMaterials_OnlyIfItSucceeds(bool victory)
        {
            CampaignState state = NewState();
            var rules = new ShipRules();
            StoryRules story = CreateStory(rules);
            state.invasionPoints = 3 * story.HoursPerSegment;
            CampaignShips.Sight(state, rules, new DiscoveryRules(240, null), new Random(5));
            var report = new MissionReport { victory = victory, missionType = MissionType.Elimination, destination = state.ship.address.designation, turns = 9 };
            CampaignShips.ApplyMission(state, report, story, new Random(1));
            CampaignStory.ApplyMission(state, report, story);
            Assert.AreEqual(victory ? rules.Naquadah : 0, state.naquadah);
            Assert.AreEqual(victory ? rules.Trinium : 0, state.trinium);
            Assert.AreEqual(victory ? 2 : 3, CampaignStory.GetSegments(state, story));
            Assert.AreEqual(victory, CampaignShips.FormatReport(report).Contains("soutes"));
            Assert.IsFalse(CampaignShips.IsActive(state), "il ne reste pas là");
            Assert.AreEqual(string.Empty, CampaignDistress.FormatReport(report), "ce n'est pas un appel à l'aide");
        }

        [Test]
        public void NoShip_WithoutItsRules_AndAnOldSaveWaitsAFewDays()
        {
            CampaignState state = NewState();
            var discovery = new DiscoveryRules(240, null);
            CampaignShips.Progress(state, 100 * Day, CreateStory(null), discovery, new Random(1));
            Assert.IsFalse(CampaignShips.IsActive(state));
            state.day = 90;
            state.ship = null; // sauvegarde d'avant l'étape 84
            CampaignShips.Progress(state, 4 * Day, CreateStory(new ShipRules()), discovery, new Random(1));
            Assert.IsFalse(CampaignShips.IsActive(state));
            CampaignShips.Progress(state, 2 * Day, CreateStory(new ShipRules()), discovery, new Random(1));
            Assert.IsTrue(CampaignShips.IsActive(state));
        }

        [Test]
        public void TheLastChapter_HappensAboardTheFlagship()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            StoryChapterData last = settings.StoryChapters[settings.StoryChapters.Length - 1];
            Assert.AreEqual(EnvironmentChoice.Ship, EnvironmentResolver.Resolve(last.Destination.Description).EnvironmentId);
            Assert.AreEqual(SiteKind.GoauldShip, last.Site);
            for (int seed = 1; seed <= 25; seed++)
            {
                MapGenerationSettings map = MissionMapRules.CreateSettings(null, MissionType.Elimination, seed, 6, last.MinThreatLevel);
                MissionMapRules.ApplyStory(map, last.Site, last.SiteGuards);
                MapLayout layout = MapGenerator.Generate(map, seed);
                bool sawMontu = false;
                foreach (EnemyStart enemy in layout.EnemyStarts)
                {
                    sawMontu |= layout.GetEnemyTypeKey(enemy.Letter) == "montu" && layout.SiteArea.Contains(new Vector2Int(enemy.X, enemy.Z));
                }
                Assert.IsTrue(sawMontu, $"graine {seed} : Montu attend dans la salle du trône");
            }
        }

        private static string Describe(MapLayout layout)
        {
            var text = new StringBuilder(layout.ToText());
            text.Append(layout.CountEdges(EdgeKind.Door)).Append(' ').Append(layout.CountEdges(EdgeKind.Wall));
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
                    if (layout.IsInside(next.x, next.y) && !layout.IsEdgeBlocking(current.x, current.y, dx, dz)
                        && layout.GetObject(next.x, next.y) == MapLayout.EmptySymbol && !layout.IsGateFootprint(next.x, next.y) && seen.Add(next))
                    {
                        frontier.Enqueue(next);
                    }
                }
            }
            return seen;
        }
    }
}
