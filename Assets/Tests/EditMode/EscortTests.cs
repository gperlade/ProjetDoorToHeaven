using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Mission d'escorte (étape 154) : place des anneaux, choix de l'émissaire, fréquence et récompenses.</summary>
    public sealed class EscortTests
    {
        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");

        private static CampaignState State() => new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, confidence = 50 };

        [Test]
        public void TheRings_AreFlat_Open_AndAtTheOtherEndOfTheMap([Values("forest", "desert", "snow")] string environment)
        {
            var data = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>("Assets/Data/Maps/Environment_" + char.ToUpperInvariant(environment[0]) + environment.Substring(1) + ".asset");
            Assert.IsNotNull(data, environment);
            int shortest = int.MaxValue;
            for (int seed = 1; seed <= 25; seed++)
            {
                MapGenerationSettings settings = MissionMapRules.CreateSettings(data.CreateGenerationSettings(), MissionType.Escort, seed, 4, 1 + seed % 8, null);
                MapLayout layout = MapGenerator.Generate(settings, seed);
                Assert.IsTrue(layout.HasObjective);
                Vector2Int cell = layout.ObjectiveCell;
                shortest = Mathf.Min(shortest, layout.ObjectiveDistance);
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        Assert.AreEqual(MapLayout.EmptySymbol, layout.GetObject(cell.x + dx, cell.y + dz), $"graine {seed}");
                        Assert.AreEqual(RampDirection.None, layout.GetRamp(cell.x + dx, cell.y + dz));
                    }
                }
                Assert.AreEqual(cell, MapGenerator.Generate(MissionMapRules.CreateSettings(data.CreateGenerationSettings(), MissionType.Escort, seed, 4, 1 + seed % 8, null), seed).ObjectiveCell);
                int turns = MissionTypeRules.GetTurnLimit(MissionType.Escort, layout.ObjectiveDistance);
                Assert.That(turns, Is.InRange(MissionTypeRules.MinTurns, MissionTypeRules.MaxTurns + MissionTypeRules.EscortExtraTurns));
            }
            Assert.GreaterOrEqual(shortest, EscortRules.MinDistance, "il faut traverser la carte");
        }

        [Test]
        public void OneOrdinaryAddressInTen_AsksForAnEscort()
        {
            CampaignState state = State();
            int escorts = 0;
            for (int i = 0; i < 2000; i++)
            {
                var address = new DiscoveredAddress { designation = $"T{i / 100}X-{i:000}", description = "Forêt." };
                escorts += MissionAssignment.GetType(state, address) == MissionType.Escort ? 1 : 0;
            }
            Assert.That(escorts, Is.InRange(150, 260));
            CollectionAssert.Contains(MissionTypeRules.All, MissionType.Escort);
            Assert.IsFalse(RingPadRules.IsPossible(new MissionPlan { seed = 3, type = MissionType.Escort }), "pas d'autres anneaux sur la carte");
        }

        [Test]
        public void TheEnvoy_IsTheSameWhenTheMissionStartsAgain_AndSignsOnlyIfHisWorldCan()
        {
            var kinds = new HashSet<EnvoyKind>();
            for (int seed = 1; seed < 40; seed++)
            {
                EnvoyKind kind = EscortRules.Draw(seed, true);
                kinds.Add(kind);
                Assert.AreEqual(kind, EscortRules.Draw(seed, true));
                Assert.AreEqual(EscortRules.CreateName(kind, seed), EscortRules.CreateName(kind, seed));
                Assert.AreNotEqual(EnvoyKind.World, EscortRules.Draw(seed, false));
            }
            Assert.AreEqual(3, kinds.Count);
            StringAssert.StartsWith("Agent ", EscortRules.CreateName(EnvoyKind.Tokra, 5));
            StringAssert.StartsWith("Chef ", EscortRules.CreateName(EnvoyKind.FreeJaffa, 5));

            Assert.AreEqual("le chef Tal'ok", EscortRules.WithArticle(EnvoyKind.FreeJaffa, "Chef Tal'ok"));
            Assert.AreEqual("l'émissaire Brina", EscortRules.WithArticle(EnvoyKind.World, "Émissaire Brina"));

            CampaignState state = State();
            var world = new DiscoveredAddress { designation = "P3X-101", description = "Forêt.", address = new[] { 1, 2, 3, 4, 5, 6 } };
            TreatyRules rules = Settings.StoryRules.Treaties;
            Assert.IsTrue(CampaignTreaties.CanSign(state, world, rules));
            CampaignTreaties.Sign(state, world, false, rules);
            Assert.IsFalse(CampaignTreaties.CanSign(state, world, rules), "déjà signé");
        }

        [Test]
        public void AnEscort_IsPaid_AndBringsAnAllianceOrATreaty()
        {
            CampaignSettings settings = Settings;
            CampaignState state = State();
            var report = new MissionReport { victory = true, missionType = MissionType.Escort, envoy = EnvoyKind.Tokra, envoyName = "Agent Orsan", destination = "P3X-101" };
            long budget = state.budget;
            MissionRewards.Apply(state, report, settings.RewardRules, null);
            Assert.AreEqual(budget + settings.RewardRules.EscortMoney, state.budget);
            StringAssert.StartsWith("Agent Orsan en sûreté : prime de", MissionRewards.Format(report));
            CampaignAlliances.ApplyMission(state, report, settings.StoryRules);
            Assert.AreEqual(settings.StoryRules.Alliances.escort, CampaignAlliances.GetPoints(state, AllyFaction.Tokra));

            state.discoveredAddresses.Add(new DiscoveredAddress { designation = "P3X-101", description = "Forêt.", address = new[] { 1, 2, 3, 4, 5, 6 } });
            report.envoy = EnvoyKind.World;
            CampaignTreaties.ApplyMission(state, report, settings.StoryRules, null);
            Assert.AreEqual(1, CampaignTreaties.Count(state));
            Assert.IsNotEmpty(report.treatyNews);

            report.victory = false;
            Assert.IsEmpty(MissionRewards.Format(report));
            StringAssert.Contains("émissaire", MissionEndText.GetSentence(MissionType.Escort, MissionEndReason.ObjectiveFailed));
        }
    }
}
