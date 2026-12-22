using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using NUnit.Framework;

namespace DoorToHeaven.Tests
{
    /// <summary>Tests de la résolution des tirs (ShotResolver) et des règles de fin de mission (MissionRules).</summary>
    public sealed class ShotResolutionTests
    {
        /// <summary>
        /// Faux tirage : renvoie, dans l'ordre, les valeurs qu'on lui a données.
        /// Permet de tester un tir sans hasard (on choisit le résultat du dé).
        /// </summary>
        private sealed class QueuedRandomSource : IRandomSource
        {
            private readonly Queue<int> values;

            public QueuedRandomSource(params int[] queuedValues)
            {
                values = new Queue<int>(queuedValues);
            }

            public int Range(int minInclusive, int maxExclusive)
            {
                int value = values.Dequeue();
                Assert.That(value, Is.GreaterThanOrEqualTo(minInclusive).And.LessThan(maxExclusive),
                    "Valeur de test hors de l'intervalle demandé.");
                return value;
            }
        }

        // ------------------------------------------------------------------
        // ShotResolver
        // ------------------------------------------------------------------

        [Test]
        public void Roll_BelowHitChance_Hits_AndDealsRolledDamage()
        {
            // Dé de 0 à 99 : 69 < 70 % → touché ; dégâts tirés = 4.
            ShotResult result = ShotResolver.Resolve(70, 3, 5, new QueuedRandomSource(69, 4));

            Assert.IsTrue(result.IsHit);
            Assert.AreEqual(4, result.Damage);
            Assert.AreEqual(69, result.Roll);
        }

        [Test]
        public void Roll_EqualToHitChance_Misses_AndDealsNoDamage()
        {
            // 70 sur 70 % : raté (les valeurs 0 à 69 touchent, soit exactement 70 chances sur 100).
            ShotResult result = ShotResolver.Resolve(70, 3, 5, new QueuedRandomSource(70));

            Assert.IsFalse(result.IsHit);
            Assert.AreEqual(0, result.Damage);
        }

        [Test]
        public void Damage_IsDrawnBetweenMinAndMaxIncluded()
        {
            var random = new SystemRandomSource(12345);
            bool sawMin = false;
            bool sawMax = false;

            for (int i = 0; i < 500; i++)
            {
                ShotResult result = ShotResolver.Resolve(100, 3, 5, random);
                Assert.IsTrue(result.IsHit);
                Assert.That(result.Damage, Is.InRange(3, 5));
                sawMin |= result.Damage == 3;
                sawMax |= result.Damage == 5;
            }

            Assert.IsTrue(sawMin && sawMax, "Le minimum et le maximum doivent pouvoir sortir.");
        }

        [Test]
        public void Resolve_WithoutRandomSource_IsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => ShotResolver.Resolve(70, 3, 5, null));
        }

        // ------------------------------------------------------------------
        // MissionRules
        // ------------------------------------------------------------------

        [Test]
        public void BothSidesAlive_MissionInProgress()
        {
            Assert.AreEqual(MissionOutcome.InProgress, MissionRules.Evaluate(4, 4));
        }

        [Test]
        public void NoEnemyLeft_Victory()
        {
            Assert.AreEqual(MissionOutcome.Victory, MissionRules.Evaluate(2, 0));
        }

        [Test]
        public void NoSoldierLeft_Defeat()
        {
            Assert.AreEqual(MissionOutcome.Defeat, MissionRules.Evaluate(0, 3));
        }

        [Test]
        public void NobodyLeft_DefeatTakesPriority()
        {
            Assert.AreEqual(MissionOutcome.Defeat, MissionRules.Evaluate(0, 0));
        }

        // ------------------------------------------------------------------
        // Coups critiques (10 %, +2 dégâts)
        // ------------------------------------------------------------------

        [Test]
        public void Critical_AddsBonusDamageWhenCriticalRollIsLow()
        {
            // Tirages : toucher 10 (< 70), dégâts 4, critique 9 (< 10).
            ShotResult result = ShotResolver.Resolve(70, 3, 5, 10, 2, new QueuedRandomSource(10, 4, 9));

            Assert.IsTrue(result.IsHit);
            Assert.IsTrue(result.IsCritical);
            Assert.AreEqual(6, result.Damage, "4 + 2 de critique.");
        }

        [Test]
        public void Critical_RollEqualToChanceIsNotCritical()
        {
            ShotResult result = ShotResolver.Resolve(70, 3, 5, 10, 2, new QueuedRandomSource(10, 4, 10));

            Assert.IsTrue(result.IsHit);
            Assert.IsFalse(result.IsCritical);
            Assert.AreEqual(4, result.Damage);
        }

        [Test]
        public void Critical_MissIsNeverCriticalAndDrawsNothingMore()
        {
            // Un seul tirage disponible : un second tirage ferait échouer le test.
            ShotResult result = ShotResolver.Resolve(70, 3, 5, 100, 2, new QueuedRandomSource(85));

            Assert.IsFalse(result.IsHit);
            Assert.IsFalse(result.IsCritical);
            Assert.AreEqual(0, result.Damage);
        }

        [Test]
        public void Critical_ZeroChanceDrawsNoCriticalRoll()
        {
            ShotResult result = ShotResolver.Resolve(70, 3, 5, 0, 2, new QueuedRandomSource(10, 4));

            Assert.IsFalse(result.IsCritical);
            Assert.AreEqual(4, result.Damage);
        }

        [Test]
        public void Critical_WeaponDefaultsAre10PercentAndPlus2()
        {
            var weapon = UnityEngine.ScriptableObject.CreateInstance<WeaponData>();
            try
            {
                Assert.AreEqual(10, weapon.CriticalChance);
                Assert.AreEqual(2, weapon.CriticalBonusDamage);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(weapon);
            }
        }
    }
}
