using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Tireur d'élite (étape 137) : dans quelles missions, à la place de qui, sur quel toit, et sa fiche.</summary>
    public sealed class SniperTests
    {
        private static MissionPlan Plan(int seed, int threat, MissionType type = MissionType.Sabotage, string description = "Forêt tempérée.")
        {
            MissionPlan plan = MissionPlanner.CreatePlanFromDescription(description, false, seed, type);
            plan.threatLevel = threat;
            return plan;
        }

        private static EnemyForceData Forces => AssetDatabase.LoadAssetAtPath<EnemyForceData>("Assets/Data/Enemies/EnemyForces.asset");

        [Test]
        public void Snipers_ComeWithTheThreat_OnOpenGround()
        {
            int some = 0, more = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                Assert.IsFalse(SniperRules.Draw(Plan(seed, 2), 100), "trop tôt dans la campagne");
                Assert.IsFalse(SniperRules.Draw(Plan(seed, 8), 0), "réglage à 0 : jamais");
                some += SniperRules.Draw(Plan(seed, 3), 35) ? 1 : 0;
                more += SniperRules.Draw(Plan(seed, 6), 35) ? 1 : 0;
            }
            Assert.That(some, Is.InRange(110, 170), "environ 35 missions sur 100");
            Assert.That(more, Is.InRange(185, 255), "environ 55 à partir du niveau 6");
            Assert.IsFalse(SniperRules.Draw(Plan(7, 5, MissionType.Sabotage, "Vaisseau goa'uld en orbite."), 100), "pas dans des couloirs");
            Assert.IsFalse(SniperRules.Draw(Plan(7, 5, MissionType.Defense), 100));

            MissionPlan withPriest = Plan(7, 5);
            withPriest.priest = true;
            Assert.IsFalse(SniperRules.Draw(withPriest, 99), "une seule menace particulière avant le niveau 6");
            withPriest.threatLevel = 6;
            Assert.IsTrue(SniperRules.Draw(withPriest, 99));
        }

        [Test]
        public void TheSniper_TakesTheSpotOfAGuardOfTheSite()
        {
            var original = new[] { "officier", "jaffa", "zat" };
            var settings = new MapGenerationSettings();
            settings.EnemyGroups.Add(original);
            settings.EnemyGroups.Add(new[] { "jaffa", "jaffa", "jaffa", "jaffa" });
            MissionPlan plan = Plan(7, 4);
            SniperRules.Apply(settings, plan);
            CollectionAssert.AreEqual(original, settings.EnemyGroups[0], "pas de tireur dans ce plan");

            plan.sniper = true;
            SniperRules.Apply(settings, plan);
            CollectionAssert.AreEqual(new[] { "officier", "jaffa", SniperRules.Key }, settings.EnemyGroups[0]);
            CollectionAssert.AreEqual(new[] { "officier", "jaffa", "zat" }, original, "la liste d'origine n'est pas touchée");
            Assert.IsFalse(settings.EnemyGroups[1].Contains(SniperRules.Key), "un seul par mission");

            var other = new MapGenerationSettings();
            other.EnemyGroups.Add(new[] { "goauld", "kull" });
            other.EnemyGroups.Add(new[] { "jaffa", "jaffa" });
            SniperRules.Apply(other, plan);
            CollectionAssert.AreEqual(new[] { "jaffa", SniperRules.Key }, other.EnemyGroups[1], "sinon dans un autre groupe");
        }

        [Test]
        public void TheSniper_ClimbsOnTheRoof_InsteadOfTheOthers()
        {
            int placed = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                MapGenerationSettings settings = MissionMapRules.CreateSettings(null, MissionType.Elimination, seed, 4);
                settings.Site = SiteKind.Village;
                settings.EnemyGroups = new List<string[]> { new[] { "officier", SniperRules.Key, "jaffa" }, new[] { "jaffa", "jaffa" } };
                MapLayout layout = MapGenerator.Generate(settings, seed);
                if (LookoutRules.TryPlace(layout, seed))
                {
                    placed++;
                    EnemyStart lookout = layout.EnemyStarts.Single(start => start.Level == 1);
                    Assert.AreEqual(SniperRules.Key, layout.GetEnemyTypeKey(lookout.Letter), $"graine {seed}");
                }
            }
            Assert.Greater(placed, 6);
        }

        [Test]
        public void TheProbe_AnnouncesTheSniper_AndThePlanIsSaved()
        {
            MissionPlan plan = Plan(7, 5);
            int before = CampaignProbe.GetEnemies(plan, Forces.CreateTable(), out _, out _).Count;
            plan.sniper = true;
            plan = JsonUtility.FromJson<MissionPlan>(JsonUtility.ToJson(plan));
            List<string> enemies = CampaignProbe.GetEnemies(plan, Forces.CreateTable(), out _, out _);
            Assert.AreEqual(before, enemies.Count, "pas un ennemi de plus");
            Assert.AreEqual(1, enemies.Count(key => key == SniperRules.Key));
        }

        [Test]
        public void HisSheet_LetsHimAimFromFar()
        {
            EnemyTypeData type = Forces.Find(SniperRules.Key);
            Assert.IsNotNull(type);
            Assert.IsTrue(type.TakesAim);
            Assert.AreEqual("Tireur d'élite", type.DisplayName);
            Assert.AreEqual(2, type.Weapon.ShotCost, "le tir préparé prend tout son tour");
            Assert.GreaterOrEqual(type.Weapon.Range, 30f);
            Assert.Greater(type.Weapon.SightMultiplier, 1f);
            Assert.Less(type.Weapon.GetCloseRangeBonus(3f), 0, "de près, il tire mal");
            Assert.AreEqual(1, Forces.GetAllTypes().Count(data => data.TakesAim), "les autres types ne changent pas");
        }

        [Test]
        public void Texts_TellIfTheSoldierIsStillAimedAt()
        {
            StringAssert.Contains("VISÉ · 75 %", PreparedShotView.FormatTarget(75));
            StringAssert.Contains("HORS DE VUE DU TIREUR", PreparedShotView.FormatTarget(-1));
            StringAssert.Contains("TOUJOURS VISÉ (45 %)", PreparedShotView.FormatCell(45));
            StringAssert.Contains("HORS DE VUE DU TIREUR", PreparedShotView.FormatCell(-1));
            Assert.AreEqual("Tireur d'élite A vise Bravo : il tirera au prochain tour", EnemyActionAnnouncer.FormatAim("Tireur d'élite A", "Bravo"));
        }
    }
}
