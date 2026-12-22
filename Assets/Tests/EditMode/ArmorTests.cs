using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Armures et protections (GameDesign, « Armures »).</summary>
    public sealed class ArmorTests
    {
        private GameObject guardObject;
        private Unit guard;
        private ArmorData guardArmor;

        [SetUp]
        public void SetUp()
        {
            guardArmor = ScriptableObject.CreateInstance<ArmorData>();
            guardArmor.Configure("Armure de garde", 2, string.Empty);
            guardObject = new GameObject("Guard");
            guard = guardObject.AddComponent<Unit>();
            guardObject.AddComponent<Health>(); // 5 points de vie
            guardObject.AddComponent<UnitArmor>().Configure(guardArmor);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(guardObject);
            Object.DestroyImmediate(guardArmor);
        }

        [Test]
        public void ClassicWeapon_ArmorAbsorbsEverything_ThreeDamagePerPoint()
        {
            // Armure 2 : 6 dégâts classiques avant d'être détruite.
            ArmorHit first = ArmorRules.Apply(2, 0, 4, false, false);
            Assert.AreEqual(0, first.HealthDamage, "Tir entièrement absorbé.");
            Assert.AreEqual(4, first.Absorbed);
            Assert.AreEqual(1, first.ArmorAfter, "3 dégâts = 1 point détruit.");
            Assert.AreEqual(1, first.WearAfter, "1 dégât d'usure sur le point suivant.");

            ArmorHit second = ArmorRules.Apply(first.ArmorAfter, first.WearAfter, 4, false, false);
            Assert.AreEqual(2, second.Absorbed, "Il restait 2 dégâts à encaisser.");
            Assert.AreEqual(2, second.HealthDamage);
            Assert.AreEqual(0, second.ArmorAfter);
            Assert.AreEqual(0, second.WearAfter);
        }

        [Test]
        public void DestructiveWeapon_OnePointPerDamage_CriticalIgnoresArmor()
        {
            // Lance Jaffa et grenades : 4 dégâts sur une armure 2 = 2 points d'armure et 2 points de vie.
            ArmorHit staff = ArmorRules.Apply(2, 0, 4, true, false);
            Assert.AreEqual(2, staff.Absorbed);
            Assert.AreEqual(2, staff.HealthDamage);
            Assert.AreEqual(0, staff.ArmorAfter);

            ArmorHit worn = ArmorRules.Apply(2, 2, 1, true, false);
            Assert.AreEqual(1, worn.ArmorAfter, "Le point entamé est détruit le premier.");
            Assert.AreEqual(0, worn.WearAfter);

            ArmorHit critical = ArmorRules.Apply(2, 1, 6, false, true);
            Assert.AreEqual(6, critical.HealthDamage, "Un critique ignore l'armure.");
            Assert.AreEqual(2, critical.ArmorAfter, "L'armure n'est pas abîmée.");
            Assert.AreEqual(1, critical.WearAfter);

            ArmorHit noArmor = ArmorRules.Apply(0, 0, 3, false, false);
            Assert.AreEqual(3, noArmor.HealthDamage);
        }

        [Test]
        public void DamageRules_ArmorFirstThenHealth_AndTexts()
        {
            Health health = guardObject.GetComponent<Health>();
            UnitArmor armor = guardObject.GetComponent<UnitArmor>();
            int startHealth = health.Current;

            ArmorHit hit = DamageRules.ApplyDamage(guard, 4, false, false);
            Assert.AreEqual(startHealth, health.Current, "Absorbé : aucun point de vie perdu.");
            Assert.AreEqual(1, armor.Current);
            Assert.AreEqual(1, armor.Wear);
            Assert.IsTrue(armor.IsDamaged);
            Assert.AreEqual(2f / 6f, armor.RemainingFraction, 0.001f, "4 dégâts absorbés sur 6 possibles.");

            var absorbedShot = new ShotResult(true, 4, 10, false, hit.Absorbed);
            Assert.IsTrue(absorbedShot.IsFullyAbsorbed);
            Assert.AreEqual("Absorbé", FloatingTextView.FormatShotText(absorbedShot));
            Assert.AreEqual("\u22122", FloatingTextView.FormatShotText(new ShotResult(true, 4, 10, false, 2)));
            Assert.AreEqual("CRITIQUE \u22126", FloatingTextView.FormatShotText(new ShotResult(true, 6, 10, true)));

            DamageRules.ApplyDamage(guard, 4, true, false);
            Assert.AreEqual(0, armor.Current);
            Assert.AreEqual(startHealth - 3, health.Current, "1 point d'armure restant, 3 dégâts aux points de vie.");
        }

        [Test]
        public void ArmorBar_SegmentsEmptyWithWear()
        {
            Assert.AreEqual(1f, ArmorBar.GetSegmentFill(0, 2, 1), 0.001f, "Premier point intact.");
            Assert.AreEqual(2f / 3f, ArmorBar.GetSegmentFill(1, 2, 1), 0.001f, "Dernier point entamé d'un tiers.");
            Assert.AreEqual(0f, ArmorBar.GetSegmentFill(1, 1, 0), 0.001f, "Point détruit : vide.");

            Assert.AreEqual("2 / 2", UnitDetailsFormatter.FormatArmor(2, 2, 0));
            Assert.AreEqual("1 / 2, usure 1/3", UnitDetailsFormatter.FormatArmor(1, 2, 1));
            Assert.AreEqual("détruite (0 / 2)", UnitDetailsFormatter.FormatArmor(0, 2, 0));
        }

        [Test]
        public void Guards_PreferLessArmoredSoldier_AtEqualHitChance()
        {
            var options = new List<TargetOption>
            {
                new TargetOption(60, 3, 1),
                new TargetOption(60, 5, 0),
                new TargetOption(50, 1, 0)
            };
            Assert.AreEqual(1, EnemyDecisionMaker.ChooseTarget(options), "À chance égale : le moins d'armure, avant les points de vie.");

            options[1] = new TargetOption(55, 5, 0);
            Assert.AreEqual(0, EnemyDecisionMaker.ChooseTarget(options), "La chance de toucher reste prioritaire.");
        }
    }
}
