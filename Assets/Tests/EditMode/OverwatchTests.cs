using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de la vigilance : zone surveillée (OverwatchRules.IsInCone), malus du tir de réaction
    /// (HitChanceCalculator) et état de vigilance d'un soldat (UnitOverwatch).
    /// </summary>
    public sealed class OverwatchTests
    {
        private const float Range = 20f;
        private GameObject soldierObject;

        [TearDown]
        public void TearDown()
        {
            if (soldierObject != null)
            {
                Object.DestroyImmediate(soldierObject);
            }
        }

        // ------------------------------------------------------------------
        // Zone surveillée : cône de 90° vers le nord (+Z), portée 20 m
        // ------------------------------------------------------------------

        private static bool InNorthCone(float x, float z)
        {
            return OverwatchRules.IsInCone(Vector3.zero, Vector3.forward, OverwatchRules.ConeAngleDegrees, Range, new Vector3(x, 0f, z));
        }

        [Test]
        public void Cone_ContainsPointsInFrontWithinRange()
        {
            Assert.IsTrue(InNorthCone(0f, 5f), "Droit devant.");
            Assert.IsTrue(InNorthCone(3f, 10f), "Légèrement sur le côté.");
            Assert.IsTrue(InNorthCone(0f, 20f), "Juste à la portée maximale.");
        }

        [Test]
        public void Cone_ExcludesPointsOutsideTheAngle()
        {
            Assert.IsFalse(InNorthCone(10f, 5f), "À 63° de la direction : hors de l'ouverture de 90°.");
            Assert.IsFalse(InNorthCone(5f, 0f), "Sur le côté.");
            Assert.IsFalse(InNorthCone(0f, -5f), "Derrière.");
        }

        [Test]
        public void Cone_EdgeAt45DegreesIsInside()
        {
            Assert.IsTrue(InNorthCone(5f, 5f), "Bord droit du cône (45°).");
            Assert.IsTrue(InNorthCone(-5f, 5f), "Bord gauche du cône (45°).");
        }

        [Test]
        public void Cone_ExcludesPointsBeyondRange()
        {
            Assert.IsFalse(InNorthCone(0f, 20.5f));
        }

        [Test]
        public void Cone_IgnoresHeight()
        {
            Assert.IsTrue(OverwatchRules.IsInCone(Vector3.zero, Vector3.forward, 90f, Range, new Vector3(0f, 3f, 19f)),
                "Une cible sur un plateau 3 m plus haut, à 19 m : dans le cône.");
            Assert.IsTrue(OverwatchRules.IsInCone(Vector3.zero, new Vector3(0f, -1f, 1f), 90f, Range, new Vector3(0f, 0f, 5f)),
                "Une direction inclinée est ramenée à l'horizontale.");
        }

        [Test]
        public void Cone_ContainsItsOrigin()
        {
            Assert.IsTrue(InNorthCone(0f, 0f));
        }

        [Test]
        public void Cone_AngleIsAdjustable()
        {
            var point = new Vector3(10f, 0f, 5f); // à 63° de la direction
            Assert.IsFalse(OverwatchRules.IsInCone(Vector3.zero, Vector3.forward, 90f, Range, point), "Hors d'un cône de 90°.");
            Assert.IsTrue(OverwatchRules.IsInCone(Vector3.zero, Vector3.forward, 140f, Range, point), "Dans un cône de 140°.");
        }

        // ------------------------------------------------------------------
        // Malus du tir de réaction
        // ------------------------------------------------------------------

        [Test]
        public void ReactionShot_AppliesPenalty()
        {
            Assert.AreEqual(55, HitChanceCalculator.Calculate(70, CoverLevel.None, 0f, null, OverwatchRules.ReactionShotPenalty),
                "70 − 15 à découvert.");
            Assert.AreEqual(15, HitChanceCalculator.Calculate(70, CoverLevel.Full, 0f, null, OverwatchRules.ReactionShotPenalty),
                "70 − 40 (couverture totale) − 15.");
            Assert.AreEqual(5, HitChanceCalculator.Calculate(30, CoverLevel.Full, 0f, null, OverwatchRules.ReactionShotPenalty),
                "Jamais moins de 5 %.");
        }

        [Test]
        public void ReactionShot_AppearsInTheDetail()
        {
            var modifiers = new List<HitModifier>();

            HitChanceCalculator.Calculate(70, CoverLevel.Partial, 0f, modifiers, OverwatchRules.ReactionShotPenalty);

            Assert.AreEqual(3, modifiers.Count);
            Assert.AreEqual(HitChanceCalculator.ReactionShotLabel, modifiers[2].Label);
            Assert.AreEqual(-OverwatchRules.ReactionShotPenalty, modifiers[2].Value);
        }

        [Test]
        public void NormalShot_HasNoReactionModifier()
        {
            var modifiers = new List<HitModifier>();

            HitChanceCalculator.Calculate(70, CoverLevel.None, 0f, modifiers);

            Assert.AreEqual(1, modifiers.Count, "Seulement la précision.");
        }

        // ------------------------------------------------------------------
        // Réglages et annonces
        // ------------------------------------------------------------------

        [Test]
        public void Settings_DefaultsAreTheValidatedRules()
        {
            var settings = ScriptableObject.CreateInstance<OverwatchSettings>();
            try
            {
                Assert.AreEqual(90f, settings.ConeAngleDegrees);
                Assert.AreEqual(15, settings.ReactionShotPenalty);
                Assert.AreSame(settings, OverwatchSettings.OrDefault(settings), "Un fichier fourni est utilisé.");
                Assert.IsNotNull(OverwatchSettings.OrDefault(null), "Sans fichier : valeurs par défaut.");
                Assert.AreEqual(15, OverwatchSettings.OrDefault(null).ReactionShotPenalty);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Announcements_UseTheValidatedWording()
        {
            Assert.AreEqual("Bravo : tir de réaction sur Garde A (40 %)", EnemyActionAnnouncer.FormatReactionShot("Bravo", "Garde A", 40));
            Assert.AreEqual("Garde A tire sur Bravo (55 %)", EnemyActionAnnouncer.FormatEnemyShot("Garde A", "Bravo", 55));
        }

        // ------------------------------------------------------------------
        // État de vigilance d'un soldat
        // ------------------------------------------------------------------

        [Test]
        public void UnitOverwatch_ActivatesThenEnds()
        {
            soldierObject = new GameObject("Soldier_Test");
            var overwatch = soldierObject.AddComponent<UnitOverwatch>();
            int changes = 0;
            overwatch.Changed += _ => changes++;

            Assert.IsFalse(overwatch.IsActive, "Pas de vigilance au départ.");

            overwatch.Activate(new Vector3(2f, 1f, 0f));
            Assert.IsTrue(overwatch.IsActive);
            Assert.AreEqual(Vector3.right, overwatch.Direction, "Direction à plat et normalisée.");

            overwatch.End();
            Assert.IsFalse(overwatch.IsActive);
            overwatch.End();
            Assert.AreEqual(2, changes, "Un seul avertissement par changement réel.");
        }

        [Test]
        public void UnitHunker_ActivatesThenEnds()
        {
            soldierObject = new GameObject("Soldier_Test");
            var hunker = soldierObject.AddComponent<UnitHunker>();
            int changes = 0;
            hunker.Changed += _ => changes++;

            Assert.IsFalse(hunker.IsActive, "Pas à l'abri au départ.");
            hunker.Activate();
            hunker.Activate();
            Assert.IsTrue(hunker.IsActive);
            hunker.End();
            Assert.IsFalse(hunker.IsActive);
            Assert.AreEqual(2, changes, "Un seul avertissement par changement réel.");
        }

        [Test]
        public void UnitOverwatch_IgnoresZeroDirection()
        {
            soldierObject = new GameObject("Soldier_Test");
            var overwatch = soldierObject.AddComponent<UnitOverwatch>();

            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Direction de vigilance nulle"));
            overwatch.Activate(Vector3.up);

            Assert.IsFalse(overwatch.IsActive);
        }
    }
}
