using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Moral (étape 66) : chances d'être secoué, tirage reproductible, durée de l'état.</summary>
    public sealed class MoraleTests
    {
        private MoraleSettings settings;

        [SetUp]
        public void SetUp() => settings = ScriptableObject.CreateInstance<MoraleSettings>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void Chance_FallsWithRank_AndRisesWhenAnOfficerFalls()
        {
            Assert.AreEqual(30, MoraleRules.GetChance(settings, UnitTeam.Player, 0, false, false));
            Assert.AreEqual(10, MoraleRules.GetChance(settings, UnitTeam.Player, 2, false, false));
            Assert.AreEqual(0, MoraleRules.GetChance(settings, UnitTeam.Player, 5, false, false));
            Assert.AreEqual(25, MoraleRules.GetChance(settings, UnitTeam.Enemy, 0, false, false));
            Assert.AreEqual(60, MoraleRules.GetChance(settings, UnitTeam.Enemy, 0, true, false));
            Assert.AreEqual(0, MoraleRules.GetChance(settings, UnitTeam.Enemy, 0, true, true));
            settings.SetEnabled(false);
            Assert.AreEqual(0, MoraleRules.GetChance(settings, UnitTeam.Enemy, 0, true, false));
            Assert.AreEqual(0, MoraleRules.GetChance(null, UnitTeam.Player, 0, false, false));
        }

        [Test]
        public void Roll_IsRepeatable_AndEvenlySpread()
        {
            Assert.AreEqual(MoraleRules.Roll(12, 3, "Garde A", "Garde B"), MoraleRules.Roll(12, 3, "Garde A", "Garde B"));
            int below25 = 0;
            var values = new HashSet<int>();
            for (int seed = 0; seed < 100; seed++)
            {
                for (int turn = 1; turn <= 20; turn++)
                {
                    foreach (string witness in new[] { "Garde A", "Garde B", "Garde C" })
                    {
                        int roll = MoraleRules.Roll(seed, turn, "Officier jaffa", witness);
                        Assert.That(roll, Is.InRange(0, 99));
                        values.Add(roll);
                        below25 += roll < 25 ? 1 : 0;
                    }
                }
            }
            Assert.AreEqual(100, values.Count);
            Assert.That(below25 / 6000f, Is.InRange(0.22f, 0.28f));
        }
    }
}
