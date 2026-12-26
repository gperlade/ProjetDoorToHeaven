using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Prêtre goa'uld et Nish'ta (étape 119) : dans quelles missions, à la place de qui, quelle chance, et sa fiche.</summary>
    public sealed class NishtaTests
    {
        private static MissionPlan Plan(int seed, int threat, MissionType type = MissionType.Sabotage, string description = "Forêt tempérée.")
        {
            MissionPlan plan = MissionPlanner.CreatePlanFromDescription(description, false, seed, type);
            plan.threatLevel = threat;
            return plan;
        }

        private static EnemyForceData Forces => AssetDatabase.LoadAssetAtPath<EnemyForceData>("Assets/Data/Enemies/EnemyForces.asset");

        [Test]
        public void Priests_ComeWithTheThreat_AndNeverWhereTheyMakeNoSense()
        {
            int some = 0, more = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                Assert.IsFalse(PriestRules.Draw(Plan(seed, 3), 100), "trop tôt dans la campagne");
                Assert.IsFalse(PriestRules.Draw(Plan(seed, 8), 0), "réglage à 0 : jamais");
                some += PriestRules.Draw(Plan(seed, 4), 35) ? 1 : 0;
                more += PriestRules.Draw(Plan(seed, 6), 35) ? 1 : 0;
            }
            Assert.That(some, Is.InRange(110, 170), "environ 35 missions sur 100");
            Assert.That(more, Is.InRange(205, 275), "environ 60 à partir du niveau 6");

            Assert.IsTrue(PriestRules.IsPossible(Plan(7, 5, MissionType.Sabotage, "Vaisseau goa'uld en orbite.")), "à bord d'un vaisseau aussi");
            Assert.IsFalse(PriestRules.IsPossible(Plan(7, 5, MissionType.Defense)));
            Assert.IsFalse(PriestRules.IsPossible(Plan(7, 5, MissionType.Evacuation)));
            Assert.IsFalse(PriestRules.IsPossible(Plan(7, 5, MissionType.BaseDefense)));
            MissionPlan story = Plan(7, 5);
            story.siteGuards = new[] { "montu" };
            Assert.IsFalse(PriestRules.IsPossible(story), "l'histoire choisit ses gardes");
            MissionPlan infested = Plan(7, 5);
            infested.infested = true;
            Assert.IsFalse(PriestRules.IsPossible(infested));
            Assert.IsFalse(PriestRules.IsPossible(null));
        }

        [Test]
        public void ThePriest_TakesTheSpotOfAnOrdinaryGuard()
        {
            var original = new[] { "officier", "jaffa", "zat" };
            var settings = new MapGenerationSettings();
            settings.EnemyGroups.Add(new[] { "goauld", "kull", "unas", "unas" });
            settings.EnemyGroups.Add(original);
            settings.EnemyGroups.Add(new[] { "jaffa", "jaffa" });
            MissionPlan plan = Plan(7, 6);
            PriestRules.Apply(settings, plan);
            CollectionAssert.AreEqual(original, settings.EnemyGroups[1], "pas de prêtre dans ce plan");

            plan.priest = true;
            PriestRules.Apply(settings, plan);
            CollectionAssert.AreEqual(new[] { "officier", "jaffa", PriestRules.Key }, settings.EnemyGroups[1]);
            CollectionAssert.AreEqual(new[] { "officier", "jaffa", "zat" }, original, "la liste d'origine n'est pas touchée");
            CollectionAssert.AreEqual(new[] { "goauld", "kull", "unas", "unas" }, settings.EnemyGroups[0], "un super-soldat ou un Unas garde sa place");

            var leadersOnly = new MapGenerationSettings();
            leadersOnly.EnemyGroups.Add(new[] { "jaffa" });
            leadersOnly.EnemyGroups.Add(new[] { "goauld", "kull" });
            PriestRules.Apply(leadersOnly, plan);
            Assert.IsFalse(leadersOnly.EnemyGroups.Any(group => group.Contains(PriestRules.Key)));
        }

        [Test]
        public void TheProbe_AnnouncesThePriest_AndThePlanIsSaved()
        {
            MissionPlan plan = Plan(7, 5);
            int before = CampaignProbe.GetEnemies(plan, Forces.CreateTable(), out _, out _).Count;
            plan.priest = true;
            plan = JsonUtility.FromJson<MissionPlan>(JsonUtility.ToJson(plan));
            List<string> enemies = CampaignProbe.GetEnemies(plan, Forces.CreateTable(), out _, out _);
            Assert.AreEqual(before, enemies.Count, "pas un ennemi de plus");
            Assert.AreEqual(1, enemies.Count(key => key == PriestRules.Key));
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:CampaignSettings")[0]));
            Assert.AreEqual("Prêtre goa'uld", settings.ProbeRules.EnemyName(PriestRules.Key));
            Assert.AreEqual("officier", new InterrogationRules().Find(PriestRules.Key).typeKey, "capturé, il s'interroge comme un officier");
        }

        [Test]
        public void EveryMapWithAPriest_HasExactlyOne()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:MapEnvironmentData", new[] { "Assets/Data/Maps" }))
            {
                var environment = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>(AssetDatabase.GUIDToAssetPath(guid));
                if (environment.Id == EnvironmentChoice.Base)
                {
                    continue;
                }
                for (int seed = 1; seed <= 6; seed++)
                {
                    MissionPlan plan = Plan(seed, 6);
                    plan.priest = true;
                    MapGenerationSettings settings = MissionMapRules.CreateSettings(environment.CreateGenerationSettings(), plan.type, seed, 4,
                        plan.threatLevel, Forces.CreateTable());
                    PriestRules.Apply(settings, plan);
                    MapLayout layout = MapGenerator.Generate(settings, seed);
                    Assert.AreEqual(1, layout.EnemyStarts.Count(start => layout.GetEnemyTypeKey(start.Letter) == PriestRules.Key), $"{environment.Id}, graine {seed}");
                }
            }
        }

        [Test]
        public void Veterans_ResistBetter()
        {
            Assert.AreEqual(80, NishtaRules.GetChance(0));
            Assert.AreEqual(55, NishtaRules.GetChance(5));
            Assert.AreEqual(0, NishtaRules.GetChance(50));
        }

        [Test]
        public void TheSheet_IsComplete_AndTheTextGivesTheRealNumbers()
        {
            EnemyTypeData priest = Forces.FindSpecial(PriestRules.Key);
            Assert.IsNotNull(priest);
            Assert.IsTrue(priest.Weapon.StunsTarget && priest.SeeksCover && !priest.CarriesGrenade);
            Assert.AreEqual(1, priest.Skills.Count);
            SkillData skill = priest.Skills[0];
            Assert.AreEqual(SkillKind.Nishta, skill.Kind);
            StringAssert.Contains($"{skill.RangeInCells:0} cases", skill.Description);
            StringAssert.Contains($"{skill.DurationTurns} tours", skill.Description);
            Assert.IsTrue(skill.HasLimitedUses);
        }
    }
}
