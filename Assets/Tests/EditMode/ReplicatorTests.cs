using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Tests
{
    /// <summary>Réplicateurs (étape 85) : les fiches, l'essaim d'une mission, la menace dans la campagne.</summary>
    public sealed class ReplicatorTests
    {
        private const int Day = 24;
        private const string Planet = "Désert de sable rouge. " + CampaignReplicators.PlanetDetail;

        private static EnemyForceData Forces => AssetDatabase.LoadAssetAtPath<EnemyForceData>("Assets/Data/Enemies/EnemyForces.asset");

        private static WeaponData Weapon(string name) => AssetDatabase.LoadAssetAtPath<WeaponData>($"Assets/Data/Weapons/Weapon_{name}.asset");

        [Test]
        public void TheData_IsLinked_AndOnlyTheSmallOnesAreASwarm()
        {
            EnemyTypeData small = Forces.Infestation.Find(InfestationRules.ReplicatorKey);
            EnemyTypeData mother = Forces.Infestation.Find(InfestationRules.MotherKey);
            Assert.IsNotNull(small);
            Assert.IsNotNull(mother);
            Assert.IsNull(Forces.Infestation.Find("jaffa"));
            foreach (EnemyTypeData type in new[] { small, mother })
            {
                Assert.IsTrue(type.ImmuneToEnergy && type.ImmuneToStun && type.HasBlockBody && type.IsMeleeOnly && type.HasMelee, type.name);
            }
            Assert.IsTrue(small.IsSwarm);
            Assert.IsFalse(mother.IsSwarm);
            Assert.Greater(mother.MaxHealth, 3 * small.MaxHealth);
            StringAssert.Contains("rend le point d'action", UnitEnemyType.FormatTraits(small));
            StringAssert.Contains("Absorbe les armes à énergie", UnitEnemyType.FormatTraits(mother));
        }

        [TestCase("JaffaStaff", true)]
        [TestCase("Zat", true)]
        [TestCase("KullDisruptor", true)]
        [TestCase("StandardRifle", false)]
        [TestCase("Sidearm", false)]
        [TestCase("NaquadahAssaultRifle", false)]
        public void OnlyEnergyWeapons_AreAbsorbed(string weapon, bool energy)
        {
            Assert.AreEqual(energy, Weapon(weapon).IsEnergyWeapon);
        }

        [Test]
        public void EveryClass_HasAWeaponThatWorks()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:SoldierClassData", new[] { "Assets/Data/Classes" }))
            {
                var soldierClass = AssetDatabase.LoadAssetAtPath<SoldierClassData>(AssetDatabase.GUIDToAssetPath(guid));
                bool main = soldierClass.Weapon != null && !soldierClass.Weapon.IsEnergyWeapon;
                bool sidearm = soldierClass.Sidearm != null && !soldierClass.Sidearm.IsEnergyWeapon;
                Assert.IsTrue(main || sidearm, soldierClass.name);
            }
        }

        [Test]
        public void TheSwarm_GrowsWithTheThreat_AndLettersNeverRunOut()
        {
            int previous = 0;
            for (int level = EnemyForceRules.MinLevel; level <= EnemyForceRules.MaxLevel; level++)
            {
                for (int swarm = 0; swarm <= InfestationRules.MaxSwarm; swarm++)
                {
                    List<string[]> groups = InfestationRules.CreateGroups(level, swarm);
                    int total = 0, mothers = 0;
                    foreach (string[] group in groups)
                    {
                        total += group.Length;
                        mothers += System.Array.FindAll(group, key => key == InfestationRules.MotherKey).Length;
                    }
                    string context = $"menace {level}, essaim {swarm} : {total}";
                    Assert.AreEqual(1, mothers, context);
                    Assert.AreEqual(InfestationRules.MotherKey, groups[0][0], context);
                    int copies = InfestationRules.GetWaveCount(level, swarm) * InfestationRules.GetCopiesPerWave(level, swarm);
                    Assert.That(copies, Is.InRange(4, InfestationRules.MaxCopies), context);
                    Assert.LessOrEqual(total + copies, 26, context);
                    if (swarm == 0)
                    {
                        Assert.GreaterOrEqual(total, previous, context);
                        previous = total;
                    }
                }
            }
            Assert.Greater(InfestationRules.GetGroupSize(3, 2), InfestationRules.GetGroupSize(3, 0), "un essaim plus grand");
        }

        [Test]
        public void TheDescription_CallsTheSwarm_OnAPlanetOrAboard()
        {
            MissionPlan planet = MissionPlanner.CreatePlanFromDescription(Planet, false, 7, MissionType.Capture);
            Assert.IsTrue(planet.infested);
            Assert.AreEqual(MissionType.Elimination, planet.type, "personne à capturer");
            Assert.AreEqual(EnvironmentChoice.Desert, planet.environmentId);
            Assert.That(planet.ImposedSite, Is.EqualTo(SiteKind.Village).Or.EqualTo(SiteKind.RuinedTemple));

            MissionPlan ship = MissionPlanner.CreatePlanFromDescription(CampaignReplicators.ShipDescription, false, 7, MissionType.Sabotage);
            Assert.IsTrue(ship.infested && ship.IsInsideShip);
            Assert.AreEqual(SiteKind.GoauldShip, ship.ImposedSite);
            Assert.AreEqual(MissionType.Sabotage, ship.type);

            foreach (string detail in DiscoveryRules.DefaultDetails)
            {
                Assert.IsFalse(MissionPlanner.CreatePlanFromDescription("Forêt tempérée. " + detail, false, 7).infested, detail);
            }
        }

        [Test]
        public void EveryMap_HasItsMotherOnTheSite()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                int level = 1 + seed % 8;
                MissionPlan plan = MissionPlanner.CreatePlanFromDescription(seed % 3 == 0 ? CampaignReplicators.ShipDescription : Planet, false, seed,
                    seed % 2 == 0 ? MissionType.Elimination : MissionType.Sabotage);
                MapGenerationSettings settings = MissionMapRules.CreateSettings(null, plan.type, seed, 4, level);
                MissionMapRules.ApplyStory(settings, plan.ImposedSite, null);
                InfestationRules.Apply(settings, seed, level, seed % 4);
                MapLayout layout = MapGenerator.Generate(settings, seed);
                Assert.IsEmpty(layout.Validate(), $"graine {seed}");
                int mothers = 0;
                foreach (EnemyStart start in layout.EnemyStarts)
                {
                    string key = layout.GetEnemyTypeKey(start.Letter);
                    Assert.That(key, Is.EqualTo(InfestationRules.MotherKey).Or.EqualTo(InfestationRules.ReplicatorKey), $"graine {seed}");
                    mothers += key == InfestationRules.MotherKey ? 1 : 0;
                }
                Assert.AreEqual(1, mothers, $"graine {seed}");
                Assert.AreEqual(EnemyGroupBehavior.Post, layout.GetGroupBehavior(1), $"graine {seed}");
                Assert.GreaterOrEqual(layout.EnemyStarts.Count, 11, $"graine {seed} : ils ont tous trouvé une place");
            }
        }

        [Test]
        public void TheProbe_CountsTheReplicators()
        {
            MissionPlan plan = MissionPlanner.CreatePlanFromDescription(Planet, false, 11);
            plan.threatLevel = 4;
            List<string> enemies = CampaignProbe.GetEnemies(plan, null, out _, out _);
            Assert.AreEqual(12, enemies.Count);
            Assert.AreEqual(InfestationRules.MotherKey, enemies[0]);
        }

        // ------------------------------------------------------------------
        // Campagne
        // ------------------------------------------------------------------

        private static StoryRules CreateStory(ReplicatorRules rules, AllianceRules alliances = null)
        {
            return new StoryRules(null, 8, 12, 20, 1, alliances: alliances, replicators: rules);
        }

        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat") });
            state.storyInitialized = true;
            return state;
        }

        [Test]
        public void AnAbandonedWorld_MakesTheSwarmGrow_AndTheNextOneComesSooner()
        {
            CampaignState state = NewState();
            var rules = new ReplicatorRules();
            StoryRules story = CreateStory(rules);
            var discovery = new DiscoveryRules(240, null);
            var random = new Random(4);
            CampaignReplicators.Progress(state, rules.FirstMinDays * Day - 1, story, discovery, random);
            Assert.IsFalse(CampaignReplicators.IsActive(state), "trop tôt");
            CampaignReplicators.Progress(state, (rules.FirstMaxDays - rules.FirstMinDays) * Day + 1, story, discovery, random);
            Assert.IsTrue(CampaignReplicators.IsActive(state));
            string designation = state.replicators.address.designation;
            Assert.AreEqual("RÉPLICATEURS", StoryText.FormatNewsTitle(state.storyNews[0], story));
            StringAssert.Contains(designation, StoryText.FormatNewsBody(state.storyNews[0], state, story));
            var destinations = new List<IGateDestination>();
            CampaignReplicators.AddDestinations(state, destinations);
            Assert.AreEqual(state.replicators.mission, MissionAssignment.GetType(state, destinations[0]));
            Assert.IsTrue(MissionPlanner.CreateCampaignPlan(state, null, destinations[0], new Random(1)).infested);
            CampaignState loaded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.IsTrue(CampaignReplicators.IsTarget(loaded, designation));

            CampaignReplicators.Progress(state, rules.StayDays * Day, story, discovery, random);
            Assert.IsFalse(CampaignReplicators.IsActive(state));
            Assert.AreEqual(1, state.replicators.swarm);
            Assert.AreEqual("L'ESSAIM GRANDIT", StoryText.FormatNewsTitle(state.storyNews[1], story));
            StringAssert.Contains("1 sur 3", StoryText.FormatNewsBody(state.storyNews[1], state, story));
            Assert.LessOrEqual(state.replicators.hoursToNext, (rules.MaxDays - rules.DaysPerSwarm) * Day);

            for (int i = 0; i < 6; i++)
            {
                CampaignReplicators.Progress(state, 60 * Day, story, discovery, random);
            }
            Assert.LessOrEqual(state.replicators.swarm, InfestationRules.MaxSwarm);
        }

        [Test]
        public void ACleanWorld_PleasesTheAsgard_AndAFailedMissionCanBeTriedAgain()
        {
            CampaignState state = NewState();
            var rules = new ReplicatorRules();
            var alliances = new AllianceRules();
            StoryRules story = CreateStory(rules, alliances);
            CampaignReplicators.Invade(state, rules, new DiscoveryRules(240, null), new Random(5));
            state.replicators.swarm = 2;
            state.invasionPoints = 3 * story.HoursPerSegment;
            string designation = state.replicators.address.designation;
            Assert.AreEqual(2, MissionPlanner.CreateCampaignPlan(state, null, state.replicators.address, new Random(1)).swarm);

            var failed = new MissionReport { victory = false, missionType = MissionType.Sabotage, destination = designation };
            CampaignReplicators.ApplyMission(state, failed, story, new Random(1));
            CampaignAlliances.ApplyMission(state, failed, story);
            Assert.IsTrue(CampaignReplicators.IsTarget(state, designation), "on peut y retourner");
            Assert.AreEqual(0, CampaignAlliances.GetPoints(state, AllyFaction.Asgard));
            StringAssert.Contains("une autre équipe", CampaignReplicators.FormatReport(failed));

            var won = new MissionReport { victory = true, missionType = MissionType.Sabotage, destination = designation };
            CampaignReplicators.ApplyMission(state, won, story, new Random(1));
            CampaignAlliances.ApplyMission(state, won, story);
            CampaignStory.ApplyMission(state, won, story);
            Assert.AreEqual(alliances.worldCleansed, CampaignAlliances.GetPoints(state, AllyFaction.Asgard));
            Assert.AreEqual(0, CampaignAlliances.GetPoints(state, AllyFaction.Tokra), "ce n'était pas un sabotage goa'uld");
            Assert.AreEqual(3, CampaignStory.GetSegments(state, story), "la flotte de Montu n'est pas touchée");
            Assert.AreEqual(rules.Trinium, state.trinium);
            Assert.AreEqual(1, state.replicators.swarm);
            Assert.AreEqual(1, state.replicators.cleansed);
            Assert.IsFalse(CampaignReplicators.IsActive(state));
        }

        [Test]
        public void TheTip_NamesTheKey_AndTheMother()
        {
            string text = ControlsCatalog.Format(TipCatalog.Find("mission.replicators").Body);
            StringAssert.Contains("Mère", text);
            Assert.IsFalse(text.Contains("{"), text);
            Assert.IsFalse(ControlsCatalog.Format(TargetingHud.AbsorbedText).Contains("{"));
        }
    }
}
