using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Alliances (étape 83) : points selon les missions, paliers acquis, bonus, aides en mission, guerrier au repos, textes, sauvegarde.</summary>
    public sealed class AllianceTests
    {
        private const int Day = 24;

        private AllianceRules rules;
        private StoryRules story;

        [SetUp]
        public void SetUp()
        {
            rules = new AllianceRules();
            story = new StoryRules(null, 8, 12, 20, 1, interrogation: new InterrogationRules(), alliances: rules);
        }

        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat") });
            state.storyInitialized = true;
            state.confidence = 50;
            return state;
        }

        private MissionReport Finish(CampaignState state, MissionType type, bool victory = true, System.Action<MissionReport> configure = null)
        {
            var report = new MissionReport { victory = victory, missionType = type, destination = "G2R-604", turns = 6 };
            configure?.Invoke(report);
            CampaignAlliances.ApplyMission(state, report, story);
            return report;
        }

        private static int Points(CampaignState state, AllyFaction faction) => CampaignAlliances.GetPoints(state, faction);

        [Test]
        public void EachMissionType_PleasesOneAlly()
        {
            CampaignState state = NewState();
            Assert.AreEqual("Alliances : Tok'ra +2", Finish(state, MissionType.Sabotage).allianceNews);
            Finish(state, MissionType.Capture, configure: report => report.leaderCaptured = true);
            Assert.AreEqual(rules.sabotage + rules.leaderCaptured, Points(state, AllyFaction.Tokra));
            Finish(state, MissionType.Rescue);
            Finish(state, MissionType.Defense);
            Assert.AreEqual(rules.rescue + rules.villageSaved, Points(state, AllyFaction.FreeJaffa));
            Assert.AreEqual("Alliances : Jaffas libres −2", Finish(state, MissionType.Defense, false).allianceNews);
            Assert.AreEqual(rules.rescue + rules.villageSaved + rules.villageLost, Points(state, AllyFaction.FreeJaffa));
            Finish(state, MissionType.Recovery);
            // Super-soldats : deux au plus comptent, même pour une élimination.
            Finish(state, MissionType.Elimination, configure: report => report.defeatedEnemies.Add(new DefeatedEnemy { typeKey = "kull", count = 5 }));
            Assert.AreEqual(rules.recovery + 2 * rules.superSoldier, Points(state, AllyFaction.Asgard));
            Assert.IsEmpty(Finish(state, MissionType.Elimination).allianceNews);
            Assert.IsEmpty(Finish(state, MissionType.Sabotage, false).allianceNews);
        }

        [Test]
        public void ALevel_GivesItsGiftOnce_AndIsNeverLost()
        {
            CampaignState state = NewState();
            AllianceLevel first = rules.Find(AllyFaction.FreeJaffa).levels[0];
            CampaignAlliances.AddPoints(state, AllyFaction.FreeJaffa, first.points - 1, story, new Random(1));
            Assert.AreEqual(0, CampaignAlliances.GetLevel(state, AllyFaction.FreeJaffa));
            Assert.IsEmpty(state.storyNews);
            CampaignAlliances.AddPoints(state, AllyFaction.FreeJaffa, 1, story, new Random(1));
            Assert.AreEqual(1, CampaignAlliances.GetLevel(state, AllyFaction.FreeJaffa));
            StoryNews news = state.storyNews.Single();
            Assert.AreEqual("ALLIANCE : JAFFAS LIBRES", StoryText.FormatNewsTitle(news, story));
            StringAssert.Contains(first.title, StoryText.FormatNewsBody(news, state, story));
            StringAssert.Contains(first.benefit, StoryText.FormatNewsBody(news, state, story));

            // Des points perdus : le palier reste, et il n'est pas annoncé (ni offert) une seconde fois.
            CampaignAlliances.AddPoints(state, AllyFaction.FreeJaffa, -20, story);
            Assert.AreEqual(0, Points(state, AllyFaction.FreeJaffa));
            CampaignAlliances.AddPoints(state, AllyFaction.FreeJaffa, first.points, story);
            Assert.AreEqual(1, CampaignAlliances.GetLevel(state, AllyFaction.FreeJaffa));
            Assert.AreEqual(1, state.storyNews.Count);

            // Beaucoup de points d'un coup : tous les paliers, chacun avec son annonce.
            CampaignAlliances.AddPoints(state, AllyFaction.FreeJaffa, 50, story);
            Assert.AreEqual(3, CampaignAlliances.GetLevel(state, AllyFaction.FreeJaffa));
            Assert.AreEqual(3, state.storyNews.Count);
        }

        [Test]
        public void PermanentBonuses_AreAppliedAtOnce_AndKeptAfterLoading()
        {
            CampaignState state = NewState();
            var technology = new TechnologyRules(null, _ => null) { Alliances = rules };
            CampaignAlliances.AddPoints(state, AllyFaction.Asgard, 10, story);
            Assert.AreEqual(25, state.bonuses.healingSpeed);
            Assert.AreEqual(25, state.bonuses.discoverySpeed);
            Assert.AreEqual(25, state.bonuses.recoveredMaterials);
            CampaignState copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            copy.bonuses = new CampaignBonuses();
            CampaignResearch.RefreshBonuses(copy, technology);
            Assert.AreEqual(25, copy.bonuses.healingSpeed);
            Assert.AreEqual(10, Points(copy, AllyFaction.Asgard));
            Assert.AreEqual(2, CampaignAlliances.GetLevel(copy, AllyFaction.Asgard));
        }

        [Test]
        public void Allies_HelpInMission_AndTheWarriorRests()
        {
            CampaignState state = NewState();
            var plan = new MissionPlan { seed = 77 };
            CampaignAlliances.PreparePlan(state, story, plan);
            Assert.IsFalse(plan.guardsReported || plan.emergencyBeam);
            Assert.IsEmpty(plan.allyName);

            CampaignAlliances.AddPoints(state, AllyFaction.Tokra, 10, story);
            CampaignAlliances.AddPoints(state, AllyFaction.FreeJaffa, 10, story);
            CampaignAlliances.AddPoints(state, AllyFaction.Asgard, 18, story);
            CampaignAlliances.PreparePlan(state, story, plan);
            Assert.IsTrue(plan.guardsReported && plan.emergencyBeam);
            string warrior = plan.allyName;
            Assert.IsNotEmpty(warrior);
            CampaignAlliances.PreparePlan(state, story, plan);
            Assert.AreEqual(warrior, plan.allyName, "même mission, même guerrier");

            // Dans la base, seulement le rayon : ses gardes sont déjà là.
            var defense = new MissionPlan { seed = 77, type = MissionType.BaseDefense };
            CampaignAlliances.PreparePlan(state, story, defense);
            Assert.IsTrue(defense.emergencyBeam);
            Assert.IsFalse(defense.guardsReported);
            Assert.IsEmpty(defense.allyName);

            // De retour, il se repose 12 jours.
            Finish(state, MissionType.Elimination, configure: report => report.allyName = warrior);
            Assert.IsFalse(CampaignAlliances.IsWarriorReady(state, rules));
            StringAssert.Contains("se repose encore 12 j", CampaignAlliances.FormatProfile(state, rules.Find(AllyFaction.FreeJaffa)));
            CampaignAlliances.PreparePlan(state, story, plan);
            Assert.IsEmpty(plan.allyName);
            CampaignAlliances.Progress(state, 12 * Day, story);
            Assert.IsTrue(CampaignAlliances.IsWarriorReady(state, rules));

            // Mort : les siens nous en veulent.
            int before = Points(state, AllyFaction.FreeJaffa);
            MissionReport lost = Finish(state, MissionType.Elimination, configure: report => { report.allyName = warrior; report.allyLost = true; });
            Assert.AreEqual(before + rules.warriorLost, Points(state, AllyFaction.FreeJaffa));
            StringAssert.Contains(warrior + ", guerrier des Jaffas libres, est mort", lost.allianceNews);
        }

        [Test]
        public void Tokra_ShortenInterrogations_AndSlowTheFleet()
        {
            RoomData post = ScriptableObject.CreateInstance<RoomData>();
            var technology = new TechnologyRules(null, _ => post);
            CampaignState state = NewState();
            state.facility = new BaseFacility();
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.SecurityPost, 0, 0, 0));
            CampaignAlliances.AddPoints(state, AllyFaction.Tokra, 4, story);
            state.storyNews.Clear();
            var report = new MissionReport { victory = true };
            report.capturedEnemies.Add(new EnemyPrisoner { typeKey = "unas", typeName = "Unas" });
            CampaignInterrogation.ApplyMission(state, report, story, technology);
            Assert.AreEqual(2 * Day, state.enemyPrisoners[0].hoursLeft, "quatre jours, moitié moins");
            CampaignInterrogation.Progress(state, 2 * Day, story, technology, new Random(1));
            Assert.AreEqual(4 + rules.interrogation, Points(state, AllyFaction.Tokra));
            StringAssert.Contains("Alliances : Tok'ra +1", state.storyNews[0].detail);

            CampaignAlliances.AddPoints(state, AllyFaction.Tokra, 14, story);
            state.storyNews.Clear();
            CampaignStory.AdvanceInvasion(state, story, 3);
            int segments = CampaignStory.GetSegments(state, story);
            CampaignAlliances.Progress(state, 29 * Day, story);
            Assert.AreEqual(segments, CampaignStory.GetSegments(state, story));
            CampaignAlliances.Progress(state, Day, story);
            Assert.AreEqual(segments - 1, CampaignStory.GetSegments(state, story));
            Assert.AreEqual("LES TOK'RA ONT FRAPPÉ", StoryText.FormatNewsTitle(state.storyNews.Last(), story));
            Object.DestroyImmediate(post);
        }

        [Test]
        public void Decisions_ChangeAlliances()
        {
            CampaignState state = NewState();
            var effects = new DecisionEffects { tokra = 3, freeJaffa = -1, confidence = 2 };
            StringAssert.EndsWith("Tok'ra +3, Jaffas libres −1", CampaignDecisions.FormatEffects(effects));
            string changes = CampaignDecisions.Apply(state, effects, story, new DecisionRules(), new Random(1));
            StringAssert.Contains("Alliances : Tok'ra +3, Jaffas libres −1", changes);
            Assert.AreEqual(3, Points(state, AllyFaction.Tokra));
            Assert.AreEqual(0, Points(state, AllyFaction.FreeJaffa));
        }

        [Test]
        public void ATrailEnd_IsToldBeforeTheAllianceItBrings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            StoryRules real = settings.StoryRules;
            TrailData trail = real.Trails.Trails.Single(data => data.name == "Trail_Exiles");
            CampaignState state = NewState();
            CampaignAlliances.AddPoints(state, AllyFaction.FreeJaffa, 3, real);
            CampaignTrails.Begin(state, trail, settings.DiscoveryRules, new Random(4));
            foreach (TrailStep step in trail.Steps)
            {
                state.storyNews.Clear();
                CampaignTrails.ApplyMission(state, new MissionReport { destination = state.trail.address.designation, missionType = step.mission, victory = true },
                    real, settings.DiscoveryRules, new Random(4));
            }
            Assert.AreEqual(2, state.storyNews.Count);
            Assert.AreEqual(StoryNewsType.TrailEnd, state.storyNews[0].type);
            StringAssert.Contains("Jaffas libres +3", state.storyNews[0].detail);
            Assert.AreEqual(StoryNewsType.Alliance, state.storyNews[1].type);
        }

        [Test]
        public void ProjectSettings_AreComplete()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            AllianceRules used = settings.StoryRules.Alliances;
            Assert.AreSame(used, settings.TechnologyRules.Alliances);
            Assert.AreEqual(CampaignAlliances.FactionCount, used.profiles.Length);
            foreach (AllianceProfile profile in used.profiles)
            {
                int last = 0;
                foreach (AllianceLevel level in profile.levels)
                {
                    Assert.Greater(level.points, last, profile.faction + " : les paliers montent");
                    last = level.points;
                    Assert.IsNotEmpty(level.title);
                    Assert.IsNotEmpty(level.benefit);
                    Assert.IsNotEmpty(level.news);
                    Assert.IsTrue(level.effects.Length > 0 || level.ability != AllianceAbility.None || CampaignDecisions.FormatEffects(level.gift) != "rien ne change",
                        profile.faction + " : un palier sans aide");
                }
                // Chaque peuple a au moins une décision ou une piste qui parle de lui.
                Assert.IsTrue(settings.Decisions.SelectMany(decision => decision.Options).Any(option => Gets(option.success, profile.faction))
                    && settings.Trails.Any(trail => Gets(trail.Reward, profile.faction)), profile.faction.ToString());
            }
            Assert.IsNotNull(settings.StoryRules.Decisions.Find("Decision_Observer"));
            Assert.IsNotNull(settings.StoryRules.Decisions.Find("Decision_Agent"));
        }

        private static bool Gets(DecisionEffects effects, AllyFaction faction)
        {
            return (faction == AllyFaction.Tokra ? effects.tokra : faction == AllyFaction.FreeJaffa ? effects.freeJaffa : effects.asgard) > 0;
        }
    }
}
