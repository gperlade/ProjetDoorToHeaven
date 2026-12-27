using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Appui aérien d'un F-302 en mission (étape 140) : missions possibles, bande, révision de l'appareil.</summary>
    public sealed class AirSupportTests
    {
        private static StoryRules CreateStory(AirspaceRules rules) => new StoryRules(null, 8, 12, 20, 1) { Airspace = rules };

        private static CampaignState NewState(int fighters)
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat") });
            state.storyInitialized = true;
            for (int i = 0; i < fighters; i++)
            {
                CampaignAirspace.AddFighter(state);
            }
            return state;
        }

        [Test]
        public void ItFlies_OnlyInTheOpen_AndInQuietWeather()
        {
            Assert.IsTrue(AirSupportRules.CanFly(new MissionPlan { environmentId = EnvironmentChoice.Forest }));
            Assert.IsTrue(AirSupportRules.CanFly(new MissionPlan { condition = MissionCondition.Rain }));
            Assert.IsFalse(AirSupportRules.CanFly(new MissionPlan { condition = MissionCondition.Blizzard }));
            Assert.IsFalse(AirSupportRules.CanFly(new MissionPlan { condition = MissionCondition.Sandstorm }));
            Assert.IsFalse(AirSupportRules.CanFly(new MissionPlan { condition = MissionCondition.SolarFlare }), "la radio ne passe plus");
            Assert.IsFalse(AirSupportRules.CanFly(new MissionPlan { environmentId = EnvironmentChoice.Ship }));
            Assert.IsFalse(AirSupportRules.CanFly(new MissionPlan { environmentId = EnvironmentChoice.Base }));
            Assert.IsFalse(AirSupportRules.CanFly(null));
        }

        [Test]
        public void TheStrip_FollowsTheCell_AndStaysOnTheMap()
        {
            Assert.AreEqual(new RectInt(14, 19, 12, 3), AirSupportRules.GetStrip(new GridPosition(20, 20), true, 40, 40));
            Assert.AreEqual(new RectInt(19, 14, 3, 12), AirSupportRules.GetStrip(new GridPosition(20, 20), false, 40, 40));
            Assert.AreEqual(new RectInt(0, 0, 12, 3), AirSupportRules.GetStrip(new GridPosition(0, 0), true, 40, 40));
            Assert.AreEqual(new RectInt(37, 28, 3, 12), AirSupportRules.GetStrip(new GridPosition(39, 39), false, 40, 40));
        }

        [Test]
        public void AReadyFighter_IsOffered_ThenGoesIntoOverhaul()
        {
            var rules = new AirspaceRules();
            CampaignState state = NewState(1);
            var plan = new MissionPlan();
            CampaignAirspace.PrepareSupport(state, CreateStory(rules), plan);
            Assert.AreEqual(rules.SupportDamage, plan.airSupport);

            var report = new MissionReport { destination = "P3X-888", airSupportUsed = true };
            CampaignAirspace.ApplyMission(state, report, CreateStory(rules));
            Assert.AreEqual(rules.SupportRestDays * BaseConstruction.HoursPerDay, state.airspace.fighters[0].repairHours);
            StringAssert.Contains("n°\u00A01 est en révision pour 6 jours", CampaignAirspace.FormatSupport(report));

            CampaignAirspace.PrepareSupport(state, CreateStory(rules), plan);
            Assert.AreEqual(0, plan.airSupport, "l'appareil est en révision");
        }

        [Test]
        public void NotCalled_ItStaysReady()
        {
            CampaignState state = NewState(1);
            var report = new MissionReport { destination = "P3X-888" };
            CampaignAirspace.ApplyMission(state, report, CreateStory(new AirspaceRules()));
            Assert.AreEqual(1, CampaignAirspace.CountReady(state));
            Assert.IsEmpty(CampaignAirspace.FormatSupport(report));
        }

        [Test]
        public void WithoutAFighter_NoSupport()
        {
            var plan = new MissionPlan();
            CampaignAirspace.PrepareSupport(NewState(0), CreateStory(new AirspaceRules()), plan);
            Assert.AreEqual(0, plan.airSupport);
        }

        [Test]
        public void Victims_AreCounted_OursInRed()
        {
            Assert.AreEqual("personne en vue", AirSupportRules.FormatVictims(0, 0));
            Assert.AreEqual("1 ennemi", AirSupportRules.FormatVictims(1, 0));
            StringAssert.Contains("3 ennemis, ", AirSupportRules.FormatVictims(3, 1));
            StringAssert.Contains("1 des nôtres", AirSupportRules.FormatVictims(3, 1));
        }
    }
}
