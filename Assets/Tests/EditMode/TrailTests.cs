using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Pistes (étape 74) : premier indice, étapes, récompense, attente avant la suivante, textes et sauvegarde.</summary>
    public sealed class TrailTests
    {
        private static readonly DiscoveryRules Discovery = new DiscoveryRules(240, _ => null);

        private readonly List<Object> created = new List<Object>();
        private TrailRules rules;
        private StoryRules story;

        [SetUp]
        public void SetUp()
        {
            TrailData first = NewTrail("Trail_One", "La première piste", 0, new DecisionEffects { naquadah = 5, budget = 1000 },
                new TrailStep { mission = MissionType.Recovery, place = "Désert de sable rouge. Un temple.", clue = "Indice un." },
                new TrailStep { mission = MissionType.Sabotage, place = "Toundra glacée. Une antenne.", clue = "Indice deux.", extraThreat = 1 });
            TrailData second = NewTrail("Trail_Two", "La seconde piste", 60, new DecisionEffects { trinium = 3 },
                new TrailStep { mission = MissionType.Rescue, place = "Jungle humide. Un camp.", clue = "Indice trois." });
            rules = new TrailRules { Trails = new[] { first, second }, Chance = 100, FirstDay = 8, DelayDays = 12, TestDesignation = "TEST" };
            story = new StoryRules(null, 8, 12, 20, 1, trails: rules);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in created)
            {
                Object.DestroyImmediate(item);
            }
            created.Clear();
        }

        private TrailData NewTrail(string file, string title, int minDay, DecisionEffects reward, params TrailStep[] steps)
        {
            var trail = ScriptableObject.CreateInstance<TrailData>();
            trail.name = file;
            trail.Configure(title, minDay, reward, "La fin.", steps);
            created.Add(trail);
            return trail;
        }

        private static CampaignState NewState(int day = 10)
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat"), ("Bravo", "Class_Jaffa") });
            state.storyInitialized = true;
            state.day = day;
            return state;
        }

        private static MissionReport Report(string destination, MissionType type = MissionType.Elimination, bool victory = true)
        {
            return new MissionReport { destination = destination, missionType = type, victory = victory };
        }

        private MissionReport Play(CampaignState state, MissionReport report)
        {
            CampaignTrails.ApplyMission(state, report, story, Discovery, new Random(5));
            return report;
        }

        [Test]
        public void OrdinaryVictory_OpensATrail_FollowedStepByStep_ToTheReward()
        {
            CampaignState state = NewState();
            MissionReport start = Play(state, Report("G1A-111"));
            Assert.IsTrue(state.trail.Exists);
            Assert.AreEqual("Trail_One", state.trail.id, "la seconde n'est pas encore possible (jour 60)");
            StringAssert.Contains("La première piste", start.trailNews);
            Assert.AreEqual(StoryNewsType.TrailStep, state.storyNews.Last().type);
            string first = state.trail.address.designation;
            Assert.IsTrue(CampaignTrails.IsTarget(state, first));
            Assert.AreEqual(MissionType.Recovery, MissionAssignment.GetType(state, state.trail.address));
            Assert.AreEqual(EnvironmentChoice.Desert, EnvironmentResolver.Resolve(state.trail.address.description).EnvironmentId);

            // Un échec laisse la piste ouverte ; une autre mission réussie n'en ouvre pas une deuxième.
            Play(state, Report(first, MissionType.Recovery, victory: false));
            Play(state, Report("G1A-112"));
            Assert.AreEqual(first, state.trail.address.designation);
            Assert.AreEqual(1, state.storyNews.Count(news => news.type == StoryNewsType.TrailStep));

            MissionReport middle = Play(state, Report(first, MissionType.Recovery));
            string second = state.trail.address.designation;
            Assert.AreNotEqual(first, second);
            StringAssert.Contains(second, middle.trailNews);
            Assert.AreEqual(1, state.trail.step);
            Assert.AreEqual(MissionType.Sabotage, MissionAssignment.GetType(state, state.trail.address));
            Assert.IsFalse(CampaignTrails.IsTarget(state, first));
            var plan = new MissionPlan { threatLevel = 3 };
            CampaignTrails.PreparePlan(state, state.trail.address, plan);
            Assert.AreEqual(4, plan.threatLevel, "la fin est mieux gardée");
            CampaignTrails.PreparePlan(state, new DiscoveredAddress { designation = "G9Z-999" }, plan);
            Assert.AreEqual(4, plan.threatLevel);

            long budget = state.budget;
            int naquadah = state.naquadah;
            MissionReport end = Play(state, Report(second, MissionType.Sabotage));
            Assert.IsFalse(state.trail.Exists);
            Assert.AreEqual(naquadah + 5, state.naquadah);
            Assert.AreEqual(budget + 1000, state.budget);
            StringAssert.Contains("bout", end.trailNews);
            StoryNews news = state.storyNews.Last();
            Assert.AreEqual(StoryNewsType.TrailEnd, news.type);
            string body = StoryText.FormatNewsBody(news, state, story);
            StringAssert.Contains("La première piste", body);
            StringAssert.Contains("La fin.", body);
            StringAssert.Contains("aquadah +5", body);

            // Attente, puis une autre piste : jamais deux fois de suite la même ; toutes suivies, on recommence.
            Assert.AreEqual(22, state.trail.nextDay);
            state.day = 22;
            Play(state, Report("G1A-113"));
            Assert.IsFalse(state.trail.Exists, "la seule piste possible vient d'être suivie");
            state.day = 60;
            state.trail.nextDay = 61;
            Play(state, Report("G1A-113"));
            Assert.IsFalse(state.trail.Exists, "trop tôt après la précédente");
            state.day = 61;
            Play(state, Report("G1A-113"));
            Assert.AreEqual("Trail_Two", state.trail.id);
            Play(state, Report(state.trail.address.designation, MissionType.Rescue));
            Assert.IsFalse(state.trail.Exists);
            state.day = 80;
            Play(state, Report("G1A-113"));
            Assert.AreEqual("Trail_One", state.trail.id);
        }

        [Test]
        public void MissionReturn_AndDeparture_UseTheTrail()
        {
            CampaignState state = NewState();
            var report = Report("G1A-111");
            report.sentSoldierIds.Add(1);
            CampaignRules.ApplyMissionResult(state, report, 1, story: story, discovery: Discovery);
            Assert.IsTrue(state.trail.Exists);
            StringAssert.Contains(report.trailNews, MissionReportText.FormatBody(state, report, null, null, null));

            CampaignRules.ApplyMissionResult(state, Report(state.trail.address.designation, MissionType.Recovery), 1, story: story, discovery: Discovery);
            Assert.AreEqual(1, state.trail.step);
            var elsewhere = new DiscoveredAddress { designation = "G9Z-111", description = "Forêt." };
            MissionPlan normal = MissionPlanner.CreateCampaignPlan(state, null, elsewhere, new Random(1));
            MissionPlan last = MissionPlanner.CreateCampaignPlan(state, null, state.trail.address, new Random(1));
            Assert.AreEqual(normal.threatLevel + 1, last.threatLevel);
            Assert.AreEqual(MissionType.Sabotage, last.type);
            Assert.AreEqual(EnvironmentChoice.Snow, last.environmentId);
        }

        [Test]
        public void SpecialMissions_AndDefeats_NeverOpenATrail()
        {
            CampaignState state = NewState();
            Play(state, Report("G1A-111", victory: false));
            Play(state, Report("TEST"));
            Play(state, Report("G1A-111", MissionType.Defense));
            Play(state, Report("G1A-111", MissionType.BaseDefense));
            Play(state, new MissionReport { destination = "G1A-111", victory = true, storyChapter = "Chapitre" });
            Play(state, new MissionReport { destination = "G1A-111", victory = true, operationStopped = "Opération" });
            Play(state, new MissionReport { destination = "G1A-111", victory = true, missionType = MissionType.Rescue, captiveSoldierId = 2 });
            Assert.IsFalse(state.trail.Exists);
            state.day = 7;
            Play(state, Report("G1A-111"));
            Assert.IsFalse(state.trail.Exists, "trop tôt");
            state.day = 8;
            rules.Chance = 0;
            Play(state, Report("G1A-111"));
            Assert.IsFalse(state.trail.Exists, "pas de chance");
            rules.Chance = 100;
            CampaignTrails.ApplyMission(state, Report("G1A-111"), new StoryRules(null, 8, 12, 20, 1), Discovery);
            Assert.IsFalse(state.trail.Exists, "pistes désactivées");
        }

        [Test]
        public void Texts_NameTheStep_TheAddress_AndTheReward()
        {
            CampaignState state = NewState();
            Assert.AreEqual(string.Empty, CampaignTrails.FormatProgressLine(state));
            CampaignTrails.Begin(state, rules.Trails[0], Discovery, new Random(5));
            string address = state.trail.address.designation;
            StoryNews news = state.storyNews.Last();
            Assert.AreEqual("UN INDICE", StoryText.FormatNewsTitle(news, story));
            string body = StoryText.FormatNewsBody(news, state, story);
            StringAssert.Contains("étape 1 sur 2", body);
            StringAssert.Contains("Indice un.", body);
            StringAssert.Contains(address, body);
            StringAssert.Contains("naquadah +5", body);
            StringAssert.Contains("récupération", body);
            StringAssert.Contains(address, CampaignTrails.FormatProgressLine(state));
            StringAssert.Contains("étape 1 sur 2", CampaignTrails.FormatDestination(state, address, story));
            Assert.AreEqual(string.Empty, CampaignTrails.FormatDestination(state, "G9Z-999", story));

            // Nouvelle lue après coup, ou fichier retiré du jeu : pas d'adresse périmée, pas d'erreur.
            state.trail = new TrailState();
            StringAssert.DoesNotContain("Prochaine adresse", StoryText.FormatNewsBody(news, state, story));
            news.detail = "Trail_Missing";
            Assert.IsNotEmpty(StoryText.FormatNewsBody(news, state, story));
        }

        [Test]
        public void Trail_IsSaved_AndAMissingFileClosesIt()
        {
            CampaignState state = NewState();
            CampaignTrails.Begin(state, rules.Trails[0], Discovery, new Random(5));
            var loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.IsTrue(loaded.trail.Exists);
            Assert.AreEqual(state.trail.address.designation, loaded.trail.address.designation);
            Assert.AreEqual(MissionType.Recovery, loaded.trail.mission);
            CollectionAssert.AreEqual(new[] { "Trail_One" }, loaded.trail.seen);
            Assert.IsFalse(JsonUtility.FromJson<CampaignState>("{}").trail.Exists, "partie plus ancienne");

            loaded.trail.id = "Trail_Missing";
            MissionReport report = Play(loaded, Report(loaded.trail.address.designation, MissionType.Recovery));
            Assert.IsFalse(loaded.trail.Exists);
            Assert.IsNotEmpty(report.trailNews);
        }

        [Test]
        public void ProjectTrails_AreComplete_AndWorthIt()
        {
            string[] files = AssetDatabase.FindAssets("t:CampaignSettings");
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>(AssetDatabase.GUIDToAssetPath(files[0]));
            Assert.GreaterOrEqual(settings.Trails.Length, 10);
            Assert.IsNotNull(settings.StoryRules.Trails);
            Assert.AreEqual(settings.TestDestination.Designation, settings.StoryRules.Trails.TestDesignation);
            foreach (TrailData trail in settings.Trails)
            {
                Assert.IsNotNull(trail);
                Assert.IsNotEmpty(trail.Title);
                Assert.IsNotEmpty(trail.Ending);
                Assert.That(trail.Steps.Length, Is.InRange(2, 3), trail.name);
                Assert.AreNotEqual("rien ne change", CampaignDecisions.FormatEffects(trail.Reward), trail.name);
                Assert.IsTrue(trail.Reward.weaponCount == 0 || trail.Reward.weapon != null, trail.name);
                foreach (TrailStep step in trail.Steps)
                {
                    Assert.IsNotEmpty(step.clue, trail.name);
                    Assert.IsNotEmpty(step.place, trail.name);
                    Assert.IsTrue(step.mission == MissionType.Elimination || step.mission == MissionType.Recovery
                        || step.mission == MissionType.Rescue || step.mission == MissionType.Sabotage
                        || step.mission == MissionType.Study || step.mission == MissionType.Capture || step.mission == MissionType.Escort, trail.name);
                    Assert.That(step.clue.Length, Is.LessThan(330), trail.name);
                    // Étape 171 : les Anciens n'ont rien gravé à bord d'un vaisseau goa'uld, et un émissaire n'y trouverait pas d'anneaux.
                    bool ship = EnvironmentResolver.Resolve(step.place).EnvironmentId == EnvironmentChoice.Ship;
                    Assert.IsFalse(ship && (step.mission == MissionType.Study || step.mission == MissionType.Escort), trail.name);
                }

                // Suivie du début à la fin avec les vrais réglages.
                CampaignState state = NewState(30);
                CampaignTrails.Begin(state, trail, settings.DiscoveryRules, new Random(2));
                for (int i = 0; i < trail.Steps.Length; i++)
                {
                    Assert.AreEqual(trail.Steps[i].mission, MissionAssignment.GetType(state, state.trail.address));
                    StringAssert.Contains(i + 1 < trail.Steps.Length ? "la suite de la piste" : "la récompense de la piste",
                        MissionOffer.Format(state, state.trail.address, settings.RewardRules, settings.StoryRules));
                    for (int seed = 1; seed < 6; seed++)
                    {
                        MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, settings, state.trail.address, new Random(seed));
                        Assert.AreNotEqual(EnvoyKind.World, plan.envoy, "une adresse provisoire ne signe pas de traité");
                        Assert.AreEqual(trail.Steps[i].mission, plan.type, trail.name);
                    }
                    CampaignTrails.ApplyMission(state, Report(state.trail.address.designation, trail.Steps[i].mission), settings.StoryRules,
                        settings.DiscoveryRules, new Random(2));
                }
                Assert.IsFalse(state.trail.Exists, trail.name);
                Assert.AreEqual(StoryNewsType.TrailEnd, state.storyNews.Last().type);
            }
        }
    }
}
