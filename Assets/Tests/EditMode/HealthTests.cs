using System;
using DoorToHeaven.Combat;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorToHeaven.Tests
{
    /// <summary>Tests des points de vie (HitPoints et composant Health).</summary>
    public sealed class HealthTests
    {
        // ------------------------------------------------------------------
        // HitPoints
        // ------------------------------------------------------------------

        [Test]
        public void NewHitPoints_StartFull()
        {
            var hitPoints = new HitPoints(5);

            Assert.AreEqual(5, hitPoints.Max);
            Assert.AreEqual(5, hitPoints.Current);
            Assert.IsFalse(hitPoints.IsDead);
        }

        [Test]
        public void ApplyDamage_RemovesPoints()
        {
            var hitPoints = new HitPoints(5);

            Assert.AreEqual(3, hitPoints.ApplyDamage(3));
            Assert.AreEqual(2, hitPoints.Current);
            Assert.IsFalse(hitPoints.IsDead);
        }

        [Test]
        public void ApplyDamage_NeverGoesBelowZero_AndReportsRealDamage()
        {
            var hitPoints = new HitPoints(5);
            hitPoints.ApplyDamage(3);

            Assert.AreEqual(2, hitPoints.ApplyDamage(4), "Seuls les 2 points restants peuvent être perdus.");
            Assert.AreEqual(0, hitPoints.Current);
            Assert.IsTrue(hitPoints.IsDead);
            Assert.AreEqual(0, hitPoints.ApplyDamage(3), "Un personnage éliminé ne subit plus de dégâts.");
        }

        [Test]
        public void InvalidValues_AreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new HitPoints(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new HitPoints(5).ApplyDamage(-1));
        }

        // ------------------------------------------------------------------
        // Health (composant)
        // ------------------------------------------------------------------

        private GameObject unitObject;

        [TearDown]
        public void TearDown()
        {
            if (unitObject != null)
            {
                Object.DestroyImmediate(unitObject);
            }
        }

        private Health CreateHealth()
        {
            unitObject = new GameObject("Health_Test");
            return unitObject.AddComponent<Health>();
        }

        [Test]
        public void TakeDamage_RaisesDamaged_ThenDiedAtZero()
        {
            Health health = CreateHealth();
            int damagedCount = 0;
            int lastAmount = 0;
            int diedCount = 0;
            health.Damaged += (_, amount) => { damagedCount++; lastAmount = amount; };
            health.Died += _ => diedCount++;

            health.TakeDamage(3);
            Assert.AreEqual(2, health.Current);
            Assert.AreEqual(1, damagedCount);
            Assert.AreEqual(3, lastAmount);
            Assert.AreEqual(0, diedCount);

            health.TakeDamage(5);
            Assert.AreEqual(0, health.Current);
            Assert.AreEqual(2, lastAmount, "Dégâts réellement subis.");
            Assert.AreEqual(1, diedCount);

            health.TakeDamage(3);
            Assert.AreEqual(2, damagedCount, "Plus aucun événement après l'élimination.");
            Assert.AreEqual(1, diedCount);
        }
    }
}
