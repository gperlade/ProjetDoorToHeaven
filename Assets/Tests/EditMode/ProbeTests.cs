using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Sonde envoyée par la porte avant une mission (étape 51) : prix, refus, durée, mission gardée, rapport.</summary>
    public sealed class ProbeTests
    {
        private const string Name = "G4K-731";

        private static readonly ProbeRules Rules = new ProbeRules(20000, 2, null, key => key.ToUpperInvariant());

        private static readonly DiscoveredAddress Address = new DiscoveredAddress
        {
            designation = Name, description = "Désert de sable rouge.", address = new[] { 2, 3, 4, 5, 6, 7 }
        };

        private static CampaignState NewState(long budget = 100000) => new CampaignState { budget = budget };

        private static MissionPlan Plan(int seed = 1234, int threat = 3)
        {
            MissionPlan plan = MissionPlanner.CreatePlan(Address, false, seed, MissionType.Sabotage);
            plan.threatLevel = threat;
            return plan;
        }

        [Test]
        public void Probe_IsPaid_AndKeepsTheMissionForTheSquad()
        {
            CampaignState state = NewState();
            Assert.AreEqual(ProbeCheck.Ok, CampaignProbe.TrySend(state, Address, Plan(), Rules));
            Assert.AreEqual(80000, state.budget);
            Assert.AreEqual(ProbeCheck.AlreadySent, CampaignProbe.TrySend(state, Address, Plan(), Rules));
            Assert.AreEqual(80000, state.budget);
            Assert.IsNull(CampaignProbe.Get(state, "G1A-111"));

            // La partie est sauvegardée puis rechargée : la sonde y est encore.
            state = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            MissionPlan plan = CampaignProbe.TakePlan(state, Name);
            Assert.AreEqual(1234, plan.seed);
            Assert.AreEqual(3, plan.threatLevel);
            Assert.IsTrue(plan.probed);
            Assert.IsNull(CampaignProbe.TakePlan(state, Name), "une seule mission par sonde");
            Assert.IsNull(CampaignProbe.Get(NewState(), Name), "aucune sonde dans une nouvelle partie");
        }

        [Test]
        public void Probe_GetsOldAfterTwoDays()
        {
            CampaignState state = NewState();
            CampaignProbe.TrySend(state, Address, Plan(), Rules);
            CampaignRules.AdvanceHours(state, 47, null);
            Assert.IsNotNull(CampaignProbe.Get(state, Name));
            CampaignRules.AdvanceHours(state, 1, null);
            Assert.IsNull(CampaignProbe.Get(state, Name));
            Assert.AreEqual(ProbeCheck.Ok, CampaignProbe.Check(state, Address, Rules));
        }

        [Test]
        public void Probe_IsRefusedWhenItIsUselessOrTooExpensive()
        {
            Assert.AreEqual(ProbeCheck.NotEnoughBudget, CampaignProbe.TrySend(NewState(19999), Address, Plan(), Rules));
            Assert.AreEqual(ProbeCheck.NoDestination, CampaignProbe.Check(NewState(), null, Rules));

            CampaignState attacked = NewState();
            attacked.distress = new DistressCall { address = Address, hoursLeft = 40 };
            Assert.AreEqual(ProbeCheck.NoEnemyYet, CampaignProbe.Check(attacked, Address, Rules));

            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.AreEqual(ProbeCheck.TestMap, CampaignProbe.Check(NewState(), settings.TestDestination, Rules));
        }

        [Test]
        public void Report_GivesTheEnemies_TheSizeAndTheTime()
        {
            CampaignState state = NewState();
            Assert.AreEqual(string.Empty, CampaignProbe.FormatReport(state, Name, Rules));
            CampaignProbe.TrySend(state, Address, Plan(threat: 1), Rules);
            List<string> enemies = CampaignProbe.GetEnemies(state.probe.plan, null, out int width, out int depth);
            Assert.GreaterOrEqual(enemies.Count, 6);

            string text = CampaignProbe.FormatReport(state, Name, Rules);
            StringAssert.Contains($"{enemies.Count} ennemis (", text);
            foreach (string key in enemies.Distinct())
            {
                StringAssert.Contains(key.ToUpperInvariant(), text);
            }
            StringAssert.Contains($"Carte de {width} × {depth} m", text);
            StringAssert.Contains("Valable encore 2 j", text);
            StringAssert.Contains(TimeOfDayRules.DisplayName(state.probe.plan.timeOfDay), text);
        }

        [Test]
        public void StoryMission_AnnouncesItsGuards_WithTheirNames()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.IsNotNull(settings.EnemyForces, "le fichier des groupes d'ennemis est branché");
            CampaignState state = NewState();
            CampaignStory.EnsureStory(state, settings.StoryRules);
            state.storyChapter = settings.StoryChapters.Length - 1;
            GateDestination last = CampaignStory.GetDestination(state, settings.StoryRules);
            MissionPlan plan = MissionPlanner.CreateCampaignPlan(state, settings, last, new System.Random(5));
            Assert.AreEqual(ProbeCheck.Ok, CampaignProbe.TrySend(state, last, plan, settings.ProbeRules));
            string text = CampaignProbe.FormatReport(state, last.Designation, settings.ProbeRules);
            StringAssert.Contains("Montu", text);
            StringAssert.Contains("Garde", text);
        }
    }
}
