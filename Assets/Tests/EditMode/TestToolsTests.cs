using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Campaign;
using DoorToHeaven.Campaign.Testing;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Outils de test de la base (étape 117) : à retirer avec les dossiers Testing.</summary>
    public sealed class TestToolsTests
    {
        private CampaignSettings settings;
        private CampaignState state;
        private IGateDestination ordinary;

        [SetUp]
        public void CreateCampaign()
        {
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            state = CampaignRules.CreateNew(settings);
            state.storyNews.Clear();
            var destinations = new List<IGateDestination>();
            settings.GetGateDestinations(state, destinations);
            ordinary = destinations.Find(destination => TestMission.IsOrdinary(state, settings, destination,
                MissionPlanner.CreateCampaignPlan(state, settings, destination)));
        }

        [TearDown]
        public void ForgetMission()
        {
            TestMission.Next = null;
        }

        [Test]
        public void EveryTool_Works_AndTheCampaignCanStillBeSaved()
        {
            foreach (TestTool[] tools in new[] { CampaignTestTools.Resources, CampaignTestTools.Soldiers, CampaignTestTools.Events })
            {
                Assert.LessOrEqual(tools.Length, 13, "place dans la fenêtre");
                foreach (TestTool tool in tools)
                {
                    Assert.LessOrEqual(tool.Label.Length, 29, tool.Label);
                    Assert.IsNotEmpty(tool.Run(state, settings), tool.Label);
                    Assert.IsNotEmpty(tool.Run(state, settings), tool.Label + " une seconde fois");
                    for (int hour = 0; hour < tool.Hours; hour++)
                    {
                        CampaignRules.AdvanceHours(state, 1, null, settings.FundingRules, null, settings.MedicalRules, null, settings.DiscoveryRules, null,
                            settings.TechnologyRules, null, settings.StoryRules);
                    }
                    Assert.IsNotNull(JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state)), tool.Label);
                }
            }
            Assert.IsTrue(state.distress.IsActive);
            Assert.IsTrue(state.ship.IsActive);
            Assert.IsTrue(state.replicators.IsActive);
            Assert.IsTrue(state.ashrak.active);
            Assert.IsTrue(state.operation.Exists);
            Assert.IsTrue(state.trail.Exists);
            Assert.IsTrue(state.trade.open);
            Assert.IsTrue(state.sarcophagus.owned);
            Assert.AreEqual(100, CampaignAshrak.GetChance(state, settings.StoryRules.Ashrak));
            state.campaignLost = true;
            StringAssert.Contains("terminée", CampaignTestTools.Resources[0].Run(state, settings));
        }

        [Test]
        public void Mission_IsChanged_ThenForgotten()
        {
            Assert.IsNotNull(ordinary, "une adresse ordinaire dès le début");
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, settings, ordinary);
            Assert.AreSame(plan, TestMission.Apply(state, settings, ordinary, null, plan), "sans choix, rien ne change");
            var squad = new List<int> { state.soldiers[1].id };
            TestMission.Next = new TestMission
            {
                Type = MissionType.Recovery, Threat = 5, Setting = MissionSetting.Desert, Time = TimeOfDay.Night, Condition = MissionCondition.Sandstorm,
                Cannon = true, Rings = true, Lookout = true, Glider = true, Ashrak = true
            };
            StringAssert.Contains("désert", TestMission.Next.Format());
            MissionPlan changed = TestMission.Apply(state, settings, ordinary, squad, plan);
            Assert.IsNull(TestMission.Next, "une seule mission");
            Assert.AreEqual(MissionType.Recovery, changed.type);
            Assert.AreEqual(5, changed.threatLevel);
            Assert.AreEqual(EnvironmentChoice.Desert, changed.environmentId);
            Assert.AreEqual(TimeOfDay.Night, changed.timeOfDay);
            Assert.AreEqual(MissionCondition.Sandstorm, changed.condition);
            Assert.Greater(changed.cannons, 0);
            Assert.IsTrue(changed.rings);
            Assert.IsTrue(changed.lookout);
            Assert.IsTrue(changed.ashrak);
            Assert.AreEqual(squad[0], changed.ashrakTargetId);
            Assert.Greater(DoorToHeaven.AI.GliderRules.GetPassCount(settings.EnemyForces.Glider, changed.type, changed.threatLevel, changed.seed), 0);
            Assert.AreNotSame(plan, changed);
        }

        [Test]
        public void ImpossibleOptions_AreLeftOut()
        {
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, settings, ordinary);
            TestMission.Next = new TestMission { Setting = MissionSetting.Ship, Cannon = true, Ashrak = true, Time = TimeOfDay.Night, Condition = MissionCondition.Blizzard };
            MissionPlan ship = TestMission.Apply(state, settings, ordinary, null, plan);
            Assert.IsTrue(ship.IsInsideShip);
            Assert.AreEqual(0, ship.cannons);
            Assert.IsFalse(ship.ashrak);
            Assert.AreEqual(TimeOfDay.Day, ship.timeOfDay);
            Assert.AreNotEqual(MissionCondition.Blizzard, ship.condition);

            TestMission.Next = new TestMission { Setting = MissionSetting.Replicators, Type = MissionType.Rescue };
            MissionPlan swarm = TestMission.Apply(state, settings, ordinary, null, plan);
            Assert.IsTrue(swarm.infested);
            Assert.AreNotEqual(MissionType.Rescue, swarm.type, "pas de prisonnier chez les Réplicateurs");

            TestMission.Next = new TestMission { Type = MissionType.Evacuation, Infiltrator = true };
            Assert.Greater(TestMission.Apply(state, settings, ordinary, null, plan).infiltrators, 0, "la menace monte au niveau qu'il faut");

            TestMission.Next = new TestMission { Priest = true, Type = MissionType.Sabotage };
            Assert.AreEqual("sabotage, prêtre", TestMission.Next.Format());
            MissionPlan nishta = TestMission.Apply(state, settings, ordinary, null, plan);
            Assert.IsTrue(nishta.priest);
            Assert.GreaterOrEqual(nishta.threatLevel, PriestRules.MinLevel);

            TestMission.Next = new TestMission { Sniper = true, Type = MissionType.Sabotage };
            Assert.AreEqual("sabotage, tireur d'élite", TestMission.Next.Format());
            Assert.IsTrue(TestMission.Apply(state, settings, ordinary, null, plan).sniper);
        }

        [Test]
        public void StoryMission_AndCalls_KeepTheirPlan()
        {
            StoryChapterData chapter = CampaignStory.GetCurrent(state, settings.StoryRules);
            Assert.IsTrue(chapter.IsMission);
            TestMission.Next = new TestMission { Type = MissionType.Sabotage };
            MissionPlan story = MissionPlanner.CreateCampaignPlan(state, settings, chapter.Destination);
            Assert.AreSame(story, TestMission.Apply(state, settings, chapter.Destination, null, story));
            Assert.IsNotNull(TestMission.Next, "le choix attend une mission ordinaire");

            CampaignDistress.StartCall(state, settings.StoryRules.Distress, settings.DiscoveryRules);
            var destinations = new List<IGateDestination>();
            settings.GetGateDestinations(state, destinations);
            IGateDestination village = destinations.Find(destination => destination.Designation == state.distress.address.designation);
            MissionPlan call = MissionPlanner.CreateCampaignPlan(state, settings, village);
            Assert.AreSame(call, TestMission.Apply(state, settings, village, null, call));
        }
    }
}
