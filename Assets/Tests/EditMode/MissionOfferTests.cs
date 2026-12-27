using System;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Ce que la porte annonce avant le départ (étape 168) : les mêmes nombres que les récompenses données au retour.</summary>
    public sealed class MissionOfferTests
    {
        private const string World = "G9T-168";

        private static string Offer(CampaignState state, MissionType type, StoryRules story = null)
        {
            var destination = ScriptableObject.CreateInstance<GateDestination>();
            destination.Configure(World, "Désert.", Array.Empty<int>(), string.Empty);
            destination.SetFirstMission(type);
            string text = MissionOffer.Format(state, destination, MissionRewardRules.Default, story);
            UnityEngine.Object.DestroyImmediate(destination);
            return text;
        }

        private static CampaignState CreateState() => new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, day = 20, confidence = 50 };

        private static DiscoveredAddress Address() => new DiscoveredAddress { designation = World, description = "Désert." };

        [TestCase(MissionType.Recovery)]
        [TestCase(MissionType.Sabotage)]
        [TestCase(MissionType.Capture)]
        [TestCase(MissionType.Escort)]
        public void TheMoneyAnnounced_IsTheMoneyGiven(MissionType type)
        {
            CampaignState state = CreateState();
            string offer = Offer(state, type);
            var report = new MissionReport { destination = World, missionType = type, victory = true, leaderCaptured = true };
            MissionRewards.Apply(state, report, MissionRewardRules.Default, null);
            Assert.Greater(report.rewardMoney, 0);
            StringAssert.Contains(CampaignRules.FormatBudget(report.rewardMoney), offer);
            int confidence = state.confidence - 50;
            Assert.AreEqual(confidence > 0, offer.Contains("confiance"), "la confiance n'est annoncée que si elle est donnée");
            if (confidence > 0)
            {
                StringAssert.Contains($"confiance +{confidence}", offer);
            }
        }

        [Test]
        public void EveryMissionOfTheGate_AnnouncesSomething()
        {
            foreach (MissionType type in new[] { MissionType.Elimination, MissionType.Recovery, MissionType.Rescue, MissionType.Sabotage, MissionType.Capture,
                MissionType.Study, MissionType.Escort })
            {
                string offer = Offer(CreateState(), type);
                Assert.That(offer.Length, Is.InRange(10, 140), $"{type} : {offer}");
            }
            StringAssert.Contains("15 000 $ et 2 j de laboratoire par dalle", Offer(CreateState(), MissionType.Study).Replace('\u00A0', ' ').Replace('\u202F', ' '));
            Assert.IsEmpty(MissionOffer.Format(CreateState(), null, null, null));
        }

        [Test]
        public void ASpecialDestination_AddsItsOwnReward()
        {
            CampaignState state = CreateState();
            state.distress = new DistressCall { address = Address(), hoursLeft = 48 };
            string call = Offer(state, MissionType.Elimination);
            var distress = new DistressRules();
            StringAssert.Contains(CampaignMaterials.Format(distress.GiftNaquadah, distress.GiftTrinium), call);
            StringAssert.Contains("un traité", call);
            StringAssert.DoesNotContain("armes", call, "la mission est devenue une défense");

            state = CreateState();
            state.ship = new ShipSighting { address = Address(), hoursLeft = 48 };
            var ships = new ShipRules();
            string ship = Offer(state, MissionType.Elimination, new StoryRules(null, 10, 10, 10, 1) { Prometheus = new PrometheusRules() });
            StringAssert.Contains(CampaignMaterials.Format(ships.Naquadah, ships.Trinium), ship);
            StringAssert.Contains("hyperpropulseur", ship);
            CampaignPrometheus.TakeEngine(state);
            StringAssert.DoesNotContain("hyperpropulseur", Offer(state, MissionType.Elimination, new StoryRules(null, 10, 10, 10, 1) { Prometheus = new PrometheusRules() }),
                "un seul suffit");

            state = CreateState();
            state.trust = new TrustState { address = Address(), hoursLeft = 48, stolenMoney = 30000 };
            string trust = Offer(state, MissionType.Elimination);
            StringAssert.Contains(CampaignRules.FormatBudget(new TrustRules().CellMoney), trust);
            StringAssert.Contains("l'argent volé (" + CampaignRules.FormatBudget(30000), trust);
        }

        [Test]
        public void TheShortNameOfAWorld_IsOneWord()
        {
            Assert.AreEqual("Désert", EnvironmentResolver.GetShortName("Désert de dunes."));
            Assert.AreEqual("Neige", EnvironmentResolver.GetShortName("Toundra gelée, neige épaisse."));
            Assert.AreEqual("Vaisseau", EnvironmentResolver.GetShortName("Vaisseau goa'uld en orbite."));
            Assert.AreEqual("Forêt", EnvironmentResolver.GetShortName("Forêt dense."));
        }
    }
}
