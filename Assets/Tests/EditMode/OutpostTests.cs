using System;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>L'avant-poste des Anciens (étape 147) : les dalles, l'adresse, la mission, et les deux usages de l'E2PZ.</summary>
    public sealed class OutpostTests
    {
        private const int Day = BaseConstruction.HoursPerDay;

        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
        private static StoryRules Story => Settings.StoryRules;
        private static OutpostRules Rules => Story.Outpost;

        private static CampaignState NewState()
        {
            return new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, budget = 500000, confidence = 50, storyInitialized = true };
        }

        private static MissionReport Read(CampaignState state, int slabs, MissionEndReason reason = MissionEndReason.Withdrawn)
        {
            var report = new MissionReport { destination = "P3X-111", missionType = MissionType.Study, slabsRead = slabs, endReason = reason };
            CampaignOutpost.ApplyMission(state, report, Story, Settings.DiscoveryRules, new Random(4));
            return report;
        }

        private static CampaignState Recovered(int use)
        {
            CampaignState state = NewState();
            CampaignOutpost.Recover(state, Rules);
            Assert.IsTrue(CampaignOutpost.IsDecision(state));
            Assert.IsTrue(CampaignOutpost.Decide(state, use, Story, Settings.TechnologyRules));
            Assert.IsFalse(CampaignOutpost.IsDecision(state));
            return state;
        }

        [Test]
        public void EverySlabCounts_AndTheLastOneGivesTheAddress()
        {
            CampaignState state = NewState();
            MissionReport first = Read(state, 3);
            Assert.AreEqual("Dalles des Anciens déjà lues : 3 sur 4", CampaignOutpost.FormatReport(first));
            Assert.AreEqual("Dalles des Anciens : 3 sur 4", CampaignOutpost.FormatProgressLine(state, Rules));
            Read(state, 2, MissionEndReason.SquadLost);
            Assert.AreEqual(3, state.outpost.slabs, "personne n'est rentré pour les raconter");
            Assert.IsFalse(CampaignOutpost.IsFound(state));

            MissionReport second = Read(state, 1);
            StringAssert.Contains("donnent une adresse", CampaignOutpost.FormatReport(second));
            Assert.IsTrue(CampaignOutpost.IsFound(state));
            Assert.AreEqual(Rules.StayDays * Day, state.outpost.hoursLeft);
            Assert.AreEqual(StoryNewsType.OutpostFound, state.storyNews.Single().type);
            var destinations = new List<IGateDestination>();
            Settings.GetGateDestinations(state, destinations);
            Assert.IsTrue(destinations.Any(destination => CampaignOutpost.IsTarget(state, destination.Designation)));

            Read(state, 3);
            Assert.AreEqual(1, state.storyNews.Count, "une seule adresse à la fois");
        }

        [Test]
        public void TheMission_IsHeldByAGoauld_InTheIce()
        {
            CampaignState state = NewState();
            CampaignOutpost.Find(state, Rules, Settings.DiscoveryRules, new Random(2));
            DiscoveredAddress address = state.outpost.address;
            Assert.AreEqual(MissionType.Recovery, MissionAssignment.GetType(state, address));
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, Settings, address);
            Assert.AreEqual(MissionType.Recovery, plan.type);
            Assert.AreEqual(SiteKind.RuinedTemple, plan.site);
            Assert.AreEqual("goauld", plan.siteGuards[0]);
            Assert.AreEqual(EnvironmentChoice.Snow, plan.environmentId);
            CollectionAssert.AreEqual(new[] { "goauld", "officier", "jaffa", "jaffa" }, plan.siteGuards);
            plan.threatLevel = Rules.EliteLevel;
            CampaignOutpost.PreparePlan(state, address, Story, plan);
            CollectionAssert.AreEqual(new[] { "goauld", "officier", "elite", "elite" }, plan.siteGuards);

            var other = new MissionPlan { type = MissionType.Recovery };
            CampaignOutpost.PreparePlan(state, new DiscoveredAddress { designation = "P3X-111" }, Story, other);
            Assert.AreEqual(SiteKind.None, other.site);
        }

        [Test]
        public void LostOrIgnored_OtherSlabsGiveAnotherAddress()
        {
            CampaignState state = NewState();
            Read(state, 4);
            CampaignOutpost.Progress(state, Rules.StayDays * Day, Story, Settings.DiscoveryRules);
            Assert.IsFalse(CampaignOutpost.IsFound(state));
            Assert.AreEqual(4 + Rules.SlabsAfterFailure, CampaignOutpost.GetSlabsNeeded(state, Rules));
            Read(state, 1);
            Assert.IsFalse(CampaignOutpost.IsFound(state));
            Read(state, 1);
            Assert.IsTrue(CampaignOutpost.IsFound(state));

            var defeat = new MissionReport { destination = state.outpost.address.designation, missionType = MissionType.Recovery };
            CampaignOutpost.ApplyMission(state, defeat, Story, Settings.DiscoveryRules);
            Assert.IsFalse(CampaignOutpost.IsFound(state));
            StringAssert.Contains("d'autres dalles", CampaignOutpost.FormatReport(defeat));
            Assert.AreEqual(6 + Rules.SlabsAfterFailure, state.outpost.needed);
        }

        [Test]
        public void Victory_BringsTheZpm_AndASingleChoice()
        {
            CampaignState state = NewState();
            Read(state, 4);
            state.storyNews.Clear();
            var victory = new MissionReport { destination = state.outpost.address.designation, missionType = MissionType.Recovery, victory = true };
            CampaignOutpost.ApplyMission(state, victory, Story, Settings.DiscoveryRules);
            Assert.AreEqual("E2PZ rapporté à la base", CampaignOutpost.FormatReport(victory));
            Assert.AreEqual(50 + Rules.Confidence, state.confidence);
            Assert.IsTrue(CampaignOutpost.IsDecision(state));
            Assert.IsFalse(CampaignOutpost.PowersBase(state) || CampaignOutpost.HasChair(state), "rien avant le choix");
            Assert.IsFalse(CampaignOutpost.Decide(state, 2, Story));
            Assert.IsTrue(CampaignOutpost.Decide(state, 0, Story));
            Assert.IsFalse(CampaignOutpost.Decide(state, 1, Story), "définitif");
            Read(state, 9);
            Assert.IsFalse(CampaignOutpost.IsFound(state), "il n'y a qu'un E2PZ");
        }

        [Test]
        public void TheBase_GetsEnergyOnce_AndFasterRooms()
        {
            CampaignState state = Recovered(0);
            CampaignRules.EnsureBaseLayout(state);
            state.facility.rooms.Add(new BaseRoomRecord { type = RoomType.Generator, floor = 3, x = 0 });
            state.facility.rooms.Add(new BaseRoomRecord { type = RoomType.Generator, floor = 3, x = 3 });
            CampaignResearch.RefreshGenerators(state, Settings.TechnologyRules);
            int powered = state.facility.rooms.Where(room => room.type == RoomType.Generator).Sum(room => room.extraEnergy);
            int percent = CampaignStaff.GetExtraPercent(state, RoomType.Laboratory, Settings.StaffRules, Settings.FindRoom);
            state.outpost.use = OutpostUse.Chair;
            CampaignResearch.RefreshGenerators(state, Settings.TechnologyRules);
            int ordinary = state.facility.rooms.Where(room => room.type == RoomType.Generator).Sum(room => room.extraEnergy);
            Assert.AreEqual(Rules.Energy, powered - ordinary, "une seule fois, quel que soit le nombre de générateurs");
            int laboratories = CampaignResearch.CountActiveRooms(state, RoomType.Laboratory, Settings.TechnologyRules);
            Assert.AreEqual(laboratories * Rules.SpeedPercent,
                percent - CampaignStaff.GetExtraPercent(state, RoomType.Laboratory, Settings.StaffRules, Settings.FindRoom));
        }

        [Test]
        public void TheChair_HoldsTheInvasionBack_AndShootsScoutsDown()
        {
            CampaignState state = NewState();
            state.invasionPoints = 5 * Story.HoursPerSegment;
            CampaignOutpost.Recover(state, Rules);
            CampaignOutpost.Decide(state, 1, Story);
            Assert.AreEqual(5 - Rules.InvasionDrop, CampaignStory.GetSegments(state, Story));

            CampaignState ordinary = NewState();
            state.invasionPoints = 0;
            CampaignStory.Progress(state, 100, Story);
            CampaignStory.Progress(ordinary, 100, Story);
            Assert.AreEqual(100 - Rules.InvasionPercent, state.invasionPoints * 100 / ordinary.invasionPoints);

            CampaignAirspace.Sight(state, Story.Airspace, new Random(1));
            state.storyNews.RemoveAll(news => news.type != StoryNewsType.ScoutSighted);
            int confidence = state.confidence;
            CampaignOutpost.Progress(state, 1, Story, Settings.DiscoveryRules, new Random(1));
            Assert.IsFalse(state.airspace.scoutPending);
            Assert.AreEqual(1, state.airspace.scoutsShotDown);
            Assert.AreEqual(confidence + Story.Airspace.ShotDownConfidence, state.confidence);
            Assert.IsTrue(CampaignAirspace.HasWreck(state));
            Assert.AreEqual(StoryNewsType.DronesFired, state.storyNews.Single().type, "plus de question à poser");

            CampaignState other = Recovered(0);
            other.storyNews.Clear();
            CampaignAirspace.Sight(other, Story.Airspace, new Random(1));
            CampaignOutpost.Progress(other, 1, Story, Settings.DiscoveryRules, new Random(1));
            Assert.IsTrue(other.airspace.scoutPending, "sans le fauteuil, c'est au commandant de répondre");
        }

        [Test]
        public void AnOldSave_HasNothingToRepair()
        {
            CampaignState state = NewState();
            state.outpost = null;
            Assert.IsFalse(CampaignOutpost.IsFound(state) || CampaignOutpost.PowersBase(state) || CampaignOutpost.HasChair(state) || CampaignOutpost.IsDecision(state));
            Assert.IsEmpty(CampaignOutpost.FormatProgressLine(state, Rules));
            CampaignOutpost.Progress(state, Day, Story, Settings.DiscoveryRules);
            Assert.IsNotNull(state.outpost);
        }
    }
}
