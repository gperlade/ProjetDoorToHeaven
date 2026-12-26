using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Évacuation d'un village (étape 105) : règles, habitants sur la carte, appel à l'aide et bilan.</summary>
    public sealed class EvacuationTests
    {
        [Test]
        public void FiveVillagers_AreEnough_AndTheEnemyTakesOnePerTurn()
        {
            Assert.IsFalse(EvacuationRules.IsDone(12, 4));
            Assert.IsTrue(EvacuationRules.IsDone(12, 5));
            Assert.IsFalse(EvacuationRules.IsFailed(12, 7), "il en reste 5 à sauver");
            Assert.IsTrue(EvacuationRules.IsFailed(12, 8));
            Assert.AreEqual(0, EvacuationRules.GetTaken(8, 2), "deux tours de répit");
            Assert.AreEqual(1, EvacuationRules.GetTaken(1, 4));
            Assert.AreEqual(0, EvacuationRules.GetTaken(4, 5), "un tour de repos sur trois");
            Assert.AreEqual(1, EvacuationRules.GetTaken(4, 6));
            Assert.AreEqual(1, EvacuationRules.GetTaken(5, 5), "aucun repos à partir du niveau 5");
            Assert.AreEqual(0, EvacuationRules.GetExtraGift(5));
            Assert.AreEqual(4, EvacuationRules.GetExtraGift(9));
            Assert.AreEqual(0, EvacuationRules.GetExtraConfidence(9));
            Assert.Greater(EvacuationRules.GetExtraConfidence(10), 0);
        }

        [Test]
        public void Villagers_AreInTheVillageAndOnTheWay_FarFromEnemies()
        {
            foreach (string environment in new[] { "Forest", "Desert", "Snow" })
            {
                var data = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>($"Assets/Data/Maps/Environment_{environment}.asset");
                for (int seed = 1; seed <= 12; seed++)
                {
                    string context = $"{environment}, graine {seed}";
                    MapGenerationSettings settings = MissionMapRules.CreateSettings(data.CreateGenerationSettings(), MissionType.Evacuation, seed, 4, 3);
                    Assert.AreEqual(SiteKind.Village, settings.Site, context);
                    CollectionAssert.DoesNotContain(settings.GroupBehaviors, EnemyGroupBehavior.Patrol, context);
                    MapLayout layout = MapGenerator.Generate(settings, seed);
                    Assert.AreEqual(EvacuationRules.VillagerCount, layout.VillagerCells.Count, context);
                    Assert.Greater(layout.EnemyStarts.Count, 0, context);
                    int inVillage = 0;
                    var cells = new HashSet<Vector2Int>();
                    foreach (Vector2Int cell in layout.VillagerCells)
                    {
                        Assert.IsTrue(cells.Add(cell), context);
                        Assert.IsFalse(layout.IsDeploymentCell(cell.x, cell.y), context);
                        Assert.AreEqual(MapLayout.EmptySymbol, layout.GetObject(cell.x, cell.y), context);
                        inVillage += layout.SiteArea.Contains(cell) ? 1 : 0;
                        foreach (EnemyStart enemy in layout.EnemyStarts)
                        {
                            Assert.GreaterOrEqual(Vector2Int.Distance(cell, new Vector2Int(enemy.X, enemy.Z)), 4f, context);
                        }
                    }
                    Assert.GreaterOrEqual(inVillage, 5, context);
                }
            }
        }

        [Test]
        public void OtherMissions_HaveNoVillager()
        {
            var data = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>("Assets/Data/Maps/Environment_Forest.asset");
            MapGenerationSettings settings = MissionMapRules.CreateSettings(data.CreateGenerationSettings(), MissionType.Elimination, 5, 4, 3);
            Assert.AreEqual(0, MapGenerator.Generate(settings, 5).VillagerCells.Count);
            CollectionAssert.DoesNotContain(MissionTypeRules.All, MissionType.Evacuation, "seulement après un appel à l'aide");
            foreach (MissionEndReason reason in new[] { MissionEndReason.ObjectiveDone, MissionEndReason.ObjectiveFailed, MissionEndReason.ZoneSecured })
            {
                StringAssert.Contains("village", MissionEndText.GetSentence(MissionType.Evacuation, reason));
            }
        }

        private static readonly DiscoveryRules Discovery = new DiscoveryRules(240, _ => null);

        private static CampaignState Call(DistressRules rules)
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, confidence = 60, storyInitialized = true };
            CampaignDistress.StartCall(state, rules, Discovery, new System.Random(3));
            return state;
        }

        [Test]
        public void ACall_CanBeARaid_AndTheReportCountsTheVillagers()
        {
            Assert.IsFalse(Call(new DistressRules()).distress.raid);
            var rules = new DistressRules { EvacuationChance = 100 };
            var story = new StoryRules(null, 8, 12, 20, 1, string.Empty, rules);
            CampaignState state = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(Call(rules)));
            Assert.IsTrue(state.distress.raid);
            IGateDestination destination = CampaignDistress.GetDestination(state);
            Assert.AreEqual(MissionType.Evacuation, MissionAssignment.GetType(state, destination));
            StringAssert.Contains("Mission : ÉVACUATION", MissionAssignment.FormatBriefing(state, destination));
            StringAssert.Contains("villageois", StoryText.FormatNewsBody(state.storyNews[0], state, story));

            var report = new MissionReport
            {
                victory = true, destination = destination.Designation, missionType = MissionType.Evacuation, villagersSaved = 10, villagersTotal = 12
            };
            int naquadah = state.naquadah;
            CampaignDistress.ApplyMission(state, report, story, new System.Random(3));
            Assert.AreEqual(rules.GiftNaquadah + 5, report.giftNaquadah);
            Assert.AreEqual(naquadah + rules.GiftNaquadah + 5, state.naquadah);
            Assert.AreEqual(60 + rules.SavedConfidence + EvacuationRules.NearlyAllConfidence, state.confidence);
            Assert.IsFalse(CampaignDistress.IsActive(state));
            StringAssert.Contains("Villageois sauvés : 10 sur 12", CampaignDistress.FormatReport(report));
        }

        [Test]
        public void Infiltrators_HideInTheVillage_FromTheThirdThreatLevel()
        {
            int one = 0, two = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var plan = new MissionPlan { seed = seed, type = MissionType.Evacuation, threatLevel = 2 };
                Assert.AreEqual(0, InfiltrationRules.Draw(plan, 100), "trop tôt");
                plan.threatLevel = 5;
                Assert.AreEqual(1, InfiltrationRules.Draw(plan, 100), "un seul avant le niveau 6");
                Assert.AreEqual(0, InfiltrationRules.Draw(plan, 0));
                one += InfiltrationRules.Draw(plan, 65);
                plan.threatLevel = 8;
                two += InfiltrationRules.Draw(plan, 100) == 2 ? 1 : 0;
                plan.type = MissionType.Defense;
                Assert.AreEqual(0, InfiltrationRules.Draw(plan, 100));

                List<int> chosen = InfiltrationRules.Choose(EvacuationRules.VillagerCount, 2, seed);
                Assert.AreEqual(2, chosen.Count);
                Assert.Less(chosen[0], chosen[1], "deux habitants différents, dans l'ordre");
                Assert.GreaterOrEqual(chosen[0], EvacuationRules.FleeingCount, "jamais un de ceux qui ont fui");
                CollectionAssert.AreEqual(chosen, InfiltrationRules.Choose(EvacuationRules.VillagerCount, 2, seed), "une partie rechargée retrouve les mêmes");
            }
            Assert.That(one, Is.InRange(105, 155), "65 % de 200");
            Assert.That(two, Is.InRange(75, 125), "une fois sur deux");
            Assert.AreEqual(1, InfiltrationRules.Choose(3, 1, 5).Count, "même s'il ne reste que trois habitants");
            Assert.IsTrue(InfiltrationRules.CanSense(new GridPosition(4, 4), new GridPosition(8, 8)));
            Assert.IsFalse(InfiltrationRules.CanSense(new GridPosition(4, 4), new GridPosition(4, 11)));
        }

        [Test]
        public void TheInfiltrator_FightsAtContact_AndHisWoundsClose()
        {
            var forces = AssetDatabase.LoadAssetAtPath<EnemyForceData>("Assets/Data/Enemies/EnemyForces.asset");
            EnemyTypeData type = forces.FindSpecial(InfiltrationRules.Key);
            Assert.IsNotNull(type);
            Assert.IsTrue(type.IsMeleeOnly && type.HasMelee);
            Assert.Greater(type.Regeneration, 0);
            StringAssert.Contains("récupère 2 points de vie", UnitEnemyType.FormatTraits(type));
            Assert.AreEqual("goauld", new InterrogationRules().Find(InfiltrationRules.Key).typeKey, "capturé, il s'interroge comme un Goa'uld");
        }

        [Test]
        public void ALostVillage_CostsAsMuchAsALostDefense()
        {
            var rules = new DistressRules { EvacuationChance = 100 };
            var story = new StoryRules(null, 8, 12, 20, 1, string.Empty, rules);
            CampaignState state = Call(rules);
            var report = new MissionReport
            {
                destination = state.distress.address.designation, missionType = MissionType.Evacuation, villagersSaved = 2, villagersTotal = 10
            };
            CampaignDistress.ApplyMission(state, report, story, new System.Random(3));
            Assert.AreEqual(60 - rules.LostConfidence, state.confidence);
            Assert.AreEqual(0, report.giftNaquadah);
            StringAssert.Contains("Village perdu", CampaignDistress.FormatReport(report));
        }
    }
}
