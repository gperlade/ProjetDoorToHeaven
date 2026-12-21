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
    }
}
