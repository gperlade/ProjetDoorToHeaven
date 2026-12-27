using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Histoire de la campagne (étape 48) : chapitres, invasion, victoire et défaite, puis les vrais fichiers du projet.</summary>
    public sealed class StoryTests
    {
        private const int Day = BaseConstruction.HoursPerDay;
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in created)
            {
                Object.DestroyImmediate(item);
            }
            created.Clear();
        }

        private T Create<T>(string name) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            created.Add(asset);
            return asset;
        }

        private StoryChapterData Mission(string title, string designation, MissionType type, int threat, int reduction, params string[] guards)
        {
            GateDestination destination = Create<GateDestination>("Destination_" + designation);
            destination.Configure(designation, "Toundra glacée. Essai.", new[] { 2, 3, 4, 5, 6, 7 }, string.Empty);
            destination.SetStoryMission(type);
            StoryChapterData chapter = Create<StoryChapterData>(title);
            chapter.Configure(title, "Texte de " + title, "but de " + title, reduction);
            chapter.ConfigureMission(destination, threat, SiteKind.Temple, "Class_Jaffa", guards);
            return chapter;
        }

        /// <summary>Trois chapitres : une mission, une recherche, une mission finale. 12 crans de 8 jours, départ en 20 jours.</summary>
        private StoryRules CreateRules(out ResearchData research)
        {
            research = Create<ResearchData>("Research_Test");
            StoryChapterData study = Create<StoryChapterData>("Étude");
            study.Configure("Étude", "Texte de Étude", "but de Étude", 0);
            study.ConfigureResearch(research);
            return new StoryRules(new[]
            {
                Mission("Début", "G1A-100", MissionType.Rescue, 2, 1),
                study,
                Mission("Fin", "G1A-300", MissionType.Elimination, 8, 12, "montu", "kull")
            }, 8, 12, 20, 1, "La Terre est sauvée.");
        }

        private static CampaignState CreateState(StoryRules rules)
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1 };
            state.soldiers.Add(new SoldierRecord { id = 1, name = "Essai", kills = 4 });
            CampaignStory.EnsureStory(state, rules);
            return state;
        }

        private static MissionReport Report(string destination, bool victory, MissionType type = MissionType.Elimination)
        {
            var report = new MissionReport { victory = victory, destination = destination, missionType = type };
            report.sentSoldierIds.Add(1);
            return report;
        }

        [Test]
        public void Story_StartsOnce_WithTheFirstBriefing()
        {
            StoryRules rules = CreateRules(out _);
            CampaignState state = CreateState(rules);
            Assert.AreEqual(1, state.storyNews.Count);
            Assert.IsTrue(BaseClock.IsBlocked(state), "le temps attend la lecture");
            StringAssert.Contains("CHAPITRE 1 — DÉBUT", StoryText.FormatNewsTitle(state.storyNews[0], rules));
            StringAssert.Contains("but de Début", StoryText.FormatNewsBody(state.storyNews[0], state, rules));

            state.storyNews.Clear();
            CampaignStory.EnsureStory(state, rules);
            Assert.AreEqual(0, state.storyNews.Count, "une seule fois");
            Assert.IsFalse(BaseClock.IsBlocked(state));
            Assert.AreEqual("Objectif : but de Début", StoryText.FormatGoal(state, rules));
        }

        [Test]
        public void Story_WithoutChapters_DoesNothing()
        {
            var rules = new StoryRules(null, 8, 12, 20, 1);
            var state = new CampaignState();
            CampaignStory.EnsureStory(state, rules);
            CampaignStory.Progress(state, 5000, rules);
            CampaignStory.Progress(state, 5000, null);
            Assert.IsFalse(state.storyInitialized);
            Assert.IsNull(CampaignStory.GetCurrent(state, rules));
            Assert.AreEqual(0, state.invasionPoints);
            Assert.IsFalse(state.IsCampaignOver);
        }

        [Test]
        public void Chapters_FollowEachOther_UntilTheVictory()
        {
            StoryRules rules = CreateRules(out ResearchData research);
            CampaignState state = CreateState(rules);
            state.storyNews.Clear();

            CampaignStory.ApplyMission(state, Report("G1A-100", false, MissionType.Rescue), rules);
            Assert.AreEqual(0, state.storyChapter, "une défaite ne termine pas le chapitre");
            CampaignStory.ApplyMission(state, Report("G1A-300", true), rules);
            Assert.AreEqual(0, state.storyChapter, "l'adresse d'un chapitre futur ne compte pas");

            MissionReport won = Report("G1A-100", true, MissionType.Rescue);
            CampaignStory.ApplyMission(state, won, rules);
            Assert.AreEqual(1, state.storyChapter);
            Assert.AreEqual("Début", won.storyChapter);
            StringAssert.Contains("« Début »", StoryText.FormatReport(won));
            Assert.AreEqual(1, state.storyNews.Count);
            Assert.IsNull(CampaignStory.GetDestination(state, rules), "le but est une recherche");

            state.research.Add(new ResearchProgress { id = research.Id });
            CampaignStory.Progress(state, 1, rules);
            Assert.AreEqual(1, state.storyChapter, "recherche pas terminée");
            state.research[0].completed = true;
            CampaignStory.Progress(state, 1, rules);
            Assert.AreEqual(2, state.storyChapter);
            Assert.AreEqual("G1A-300", CampaignStory.GetDestination(state, rules).Designation);
            Assert.IsFalse(state.campaignWon);

            CampaignStory.ApplyMission(state, Report("G1A-300", true), rules);
            Assert.IsTrue(state.campaignWon);
            Assert.IsTrue(state.IsCampaignOver);
            Assert.IsNull(CampaignStory.GetCurrent(state, rules));
            string victory = StoryText.FormatVictory(state, rules);
            StringAssert.StartsWith("La Terre est sauvée.", victory);
            StringAssert.Contains("Ennemis éliminés : 4", victory);
            StringAssert.Contains("Aucun mort au combat", victory);
            Assert.IsFalse(SavePolicy.CanSaveManually(state));

            int points = state.invasionPoints;
            CampaignStory.Progress(state, 10000, rules);
            Assert.AreEqual(points, state.invasionPoints, "le temps n'a plus d'effet");
            Assert.IsFalse(state.campaignLost);
        }

        [Test]
        public void ResearchDoneBefore_CompletesItsChapter_AsSoonAsItStarts()
        {
            StoryRules rules = CreateRules(out ResearchData research);
            CampaignState state = CreateState(rules);
            state.research.Add(new ResearchProgress { id = research.Id, completed = true });
            CampaignStory.ApplyMission(state, Report("G1A-100", true, MissionType.Rescue), rules);
            Assert.AreEqual(2, state.storyChapter);
            Assert.AreEqual(4, state.storyNews.Count, "chaque chapitre est raconté, et le dernier assaut (étape 165)");
        }

        [Test]
        public void Invasion_FillsUp_ThenTheFleetLeaves()
        {
            StoryRules rules = CreateRules(out _);
            CampaignState state = CreateState(rules);
            state.storyNews.Clear();
            CampaignStory.Progress(state, 8 * Day - 1, rules);
            Assert.AreEqual(0, CampaignStory.GetSegments(state, rules));
            CampaignStory.Progress(state, 1, rules);
            Assert.AreEqual(1, CampaignStory.GetSegments(state, rules));
            Assert.AreEqual("Préparatifs de l'invasion : 1 / 12", StoryText.FormatInvasion(state, rules));

            CampaignStory.Progress(state, 11 * 8 * Day, rules);
            Assert.AreEqual(12, CampaignStory.GetSegments(state, rules));
            Assert.AreEqual(20 * Day, state.invasionCountdown);
            Assert.AreEqual(StoryNewsType.FleetReady, state.storyNews[0].type);
            StringAssert.Contains("20 j", StoryText.FormatNewsBody(state.storyNews[0], state, rules));

            CampaignStory.Progress(state, 20 * Day - 1, rules);
            Assert.IsFalse(state.campaignLost);
            CampaignStory.Progress(state, 1, rules);
            Assert.IsTrue(state.campaignLost);
            Assert.AreEqual(CampaignLossReason.Invasion, state.lossReason);
            StringAssert.Contains("La flotte est partie", StoryText.FormatInvasionDefeat(state));
        }

        [Test]
        public void Sabotage_DelaysTheInvasion_EvenAtTheLastMoment()
        {
            StoryRules rules = CreateRules(out _);
            CampaignState state = CreateState(rules);
            CampaignStory.Progress(state, 12 * 8 * Day, rules);
            CampaignStory.Progress(state, 19 * Day + 10, rules);
            Assert.AreEqual(14, state.invasionCountdown);

            CampaignStory.ApplyMission(state, Report("G9X-111", true, MissionType.Recovery), rules);
            Assert.AreEqual(14, state.invasionCountdown, "seul un sabotage compte");
            MissionReport report = Report("G9X-111", true, MissionType.Sabotage);
            // Le bilan de la mission passe avant la journée de mission : la flotte ne part pas pendant celle-ci.
            CampaignRules.ApplyMissionResult(state, report, 1, story: rules);
            Assert.IsFalse(state.campaignLost);
            Assert.AreEqual(0, state.invasionCountdown);
            Assert.AreEqual(11, CampaignStory.GetSegments(state, rules));
            Assert.AreEqual(1, report.invasionReduced);
            Assert.IsTrue(report.fleetDelayed);
            StringAssert.Contains("la flotte ne part plus", StoryText.FormatReport(report));

            CampaignStory.ReduceInvasion(state, rules, 50);
            Assert.AreEqual(0, state.invasionPoints);
        }

        [Test]
        public void StoryMission_KeepsItsType_AndImposesItsEnemies()
        {
            StoryRules rules = CreateRules(out _);
            CampaignState state = CreateState(rules);
            state.storyChapter = 2;
            GateDestination destination = CampaignStory.GetDestination(state, rules);
            MissionAssignment.RecordVisit(state, destination.Designation);
            MissionAssignment.RecordVisit(state, destination.Designation);
            Assert.AreEqual(MissionType.Elimination, MissionAssignment.GetType(state, destination), "même après des échecs");

            MissionPlan plan = MissionPlanner.CreatePlan(destination, false, 42);
            plan.threatLevel = 3;
            CampaignStory.PreparePlan(state, rules, destination, plan);
            Assert.AreEqual(8, plan.threatLevel);
            CollectionAssert.AreEqual(new[] { "montu", "kull" }, plan.siteGuards);
            MissionPlan loaded = JsonUtility.FromJson<MissionPlan>(JsonUtility.ToJson(plan));
            CollectionAssert.AreEqual(plan.siteGuards, loaded.siteGuards);
            Assert.AreEqual(SiteKind.Temple, loaded.site);

            MapGenerationSettings settings = MissionMapRules.CreateSettings(null, plan.type, plan.seed, 4, plan.threatLevel);
            int groups = settings.EnemyGroups.Count;
            MissionMapRules.ApplyStory(settings, plan.site, plan.siteGuards);
            Assert.AreEqual(SiteKind.Temple, settings.Site);
            Assert.AreEqual(groups, settings.EnemyGroups.Count);
            CollectionAssert.AreEqual(new[] { "montu", "kull" }, settings.EnemyGroups[0]);

            var other = new DiscoveredAddress { designation = "G4K-731", description = "Désert." };
            MissionPlan ordinary = MissionPlanner.CreatePlan(other, false, 42);
            CampaignStory.PreparePlan(state, rules, other, ordinary);
            Assert.AreEqual(0, ordinary.siteGuards.Length, "les autres missions ne changent pas");
        }

        [Test]
        public void CaptiveClass_CanBeImposed()
        {
            SoldierClassData soldier = Create<SoldierClassData>("Class_Soldat");
            SoldierClassData jaffa = Create<SoldierClassData>("Class_Jaffa");
            jaffa.SetOrigin(SoldierOrigin.Jaffa);
            var classes = new[] { soldier, jaffa };
            for (int seed = 1; seed < 20; seed++)
            {
                Assert.AreSame(jaffa, CaptivePlanner.ChooseClass(classes, seed, "Class_Jaffa"));
            }
            Assert.IsNotNull(CaptivePlanner.ChooseClass(classes, 3, "Class_Inconnue"));
        }

        [Test]
        public void OldSave_StartsTheStory_AndKeepsItAfterReload()
        {
            StoryRules rules = CreateRules(out _);
            CampaignState old = JsonUtility.FromJson<CampaignState>("{\"day\":45,\"budget\":1000}");
            CampaignStory.EnsureStory(old, rules);
            Assert.AreEqual(1, old.storyNews.Count);
            Assert.AreEqual(0, old.invasionPoints, "l'invasion commence maintenant, pas il y a 45 jours");

            CampaignStory.Progress(old, 100, rules);
            CampaignState loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(old));
            Assert.IsTrue(loaded.storyInitialized);
            Assert.AreEqual(1, loaded.storyNews.Count);
            Assert.AreEqual(100, loaded.invasionPoints);
        }

        [Test]
        public void ProjectStory_IsComplete()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            StoryRules rules = settings.StoryRules;
            Assert.AreEqual(7, rules.Chapters.Count);
            Assert.IsNotEmpty(rules.Epilogue);
            var designations = new HashSet<string>();
            foreach (GateDestination destination in settings.Destinations)
            {
                designations.Add(destination.Designation);
            }
            for (int i = 0; i < rules.Chapters.Count; i++)
            {
                StoryChapterData chapter = rules.Chapters[i];
                Assert.IsNotEmpty(chapter.Title);
                Assert.Greater(chapter.Briefing.Length, 100, chapter.name);
                Assert.LessOrEqual(chapter.Goal.Length, 75, "le but tient sur une ligne : " + chapter.name);
                if (chapter.IsMission)
                {
                    Assert.IsTrue(chapter.Destination.IsStoryMission, chapter.name);
                    Assert.IsTrue(designations.Add(chapter.Destination.Designation), "désignation en double : " + chapter.name);
                    Assert.AreEqual(GateAddressCheck.Ok, GateGlyphs.CheckAddress(chapter.Destination.Address), chapter.name);
                    StringAssert.Contains(chapter.Destination.Designation, chapter.Goal, chapter.name);
                    foreach (string key in chapter.SiteGuards)
                    {
                        Assert.IsTrue(System.Array.Exists(AssetDatabase.FindAssets("t:EnemyTypeData"),
                            guid => AssetDatabase.LoadAssetAtPath<EnemyTypeData>(AssetDatabase.GUIDToAssetPath(guid)).Key == key), key);
                    }
                }
                else
                {
                    Assert.IsNotNull(settings.TechnologyRules.Find(chapter.Research.Id), "recherche absente du laboratoire : " + chapter.name);
                    Assert.LessOrEqual(chapter.Research.RequiredChapters, i, "recherche cachée au moment où elle est demandée : " + chapter.name);
                }
            }
            Assert.IsTrue(rules.Chapters[rules.Chapters.Count - 1].IsMission, "la fin se joue sur le terrain");

            // La recherche du cristal reste invisible avant son chapitre.
            ResearchData crystal = rules.Chapters[4].Research;
            CampaignState state = CampaignRules.CreateNew(settings, new System.Random(3));
            Assert.AreEqual(ResearchCheck.Hidden, CampaignResearch.Check(state, crystal, settings.TechnologyRules));
            state.storyChapter = 4;
            Assert.AreEqual(ResearchCheck.NoRoom, CampaignResearch.Check(state, crystal, settings.TechnologyRules));

            // La porte propose la mission de l'histoire en premier.
            state.storyChapter = 0;
            var available = new List<IGateDestination>();
            settings.GetGateDestinations(state, available);
            Assert.AreEqual("G6S-204", available[0].Designation);
            state.storyChapter = 1;
            settings.GetGateDestinations(state, available);
            Assert.AreNotEqual("G6S-204", available[0].Designation, "un chapitre de recherche n'ajoute pas d'adresse");
        }

        [Test]
        public void Montu_IsUnique_AndNeverDrawnAtRandom()
        {
            var montu = AssetDatabase.LoadAssetAtPath<EnemyTypeData>("Assets/Data/Enemies/EnemyType_Montu.asset");
            Assert.IsTrue(montu.IsUnique);
            Assert.Greater(montu.EnergyShield, 0);
            Assert.IsNotNull(montu.Weapon);
            Assert.Greater(montu.Skills.Count, 0);
            var forces = AssetDatabase.LoadAssetAtPath<EnemyForceData>("Assets/Data/Enemies/EnemyForces.asset");
            foreach (EnemyForceGroup group in forces.CreateTable().Groups)
            {
                CollectionAssert.DoesNotContain(group.Members, "montu");
            }
        }
    }
}
