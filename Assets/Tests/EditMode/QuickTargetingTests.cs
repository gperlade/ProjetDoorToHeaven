using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Ciblage rapide : icônes des cibles, tri par chance de toucher, touche W (GameDesign, section « Combat »).</summary>
    public sealed class QuickTargetingTests
    {
        [Test]
        public void Icons_ShowGuardLetterAndHitChance()
        {
            Assert.AreEqual("A", TargetIconsHud.FormatTargetLetter("Garde A"));
            Assert.AreEqual("B", TargetIconsHud.FormatTargetLetter("  garde b "));
            Assert.AreEqual("MÈ", TargetIconsHud.FormatTargetLetter("Mère des Réplicateurs"), "un ennemi unique n'a pas de lettre");
            Assert.AreEqual("MO", TargetIconsHud.FormatTargetLetter("Montu"));
            Assert.AreEqual("?", TargetIconsHud.FormatTargetLetter(""));
            Assert.AreEqual("65 %", TargetIconsHud.FormatHitChance(65));
            Assert.AreEqual("100 %", TargetIconsHud.FormatHitChance(130), "La chance affichée est bornée à 100 %.");
            Assert.AreEqual("0 %", TargetIconsHud.FormatHitChance(-5));

            // Le tir de suppression n'a pas de taux de succès : pas de pourcentage sous les icônes.
            Assert.IsTrue(TargetIconsHud.ShowsHitChance(AimPurpose.Shot));
            Assert.IsTrue(TargetIconsHud.ShowsHitChance(AimPurpose.AssaultShot));
            Assert.IsFalse(TargetIconsHud.ShowsHitChance(AimPurpose.Suppression));
        }

        [Test]
        public void Targets_AreSortedFromBestHitChance_KeepingOrderOnTies()
        {
            var targets = new List<string> { "A", "B", "C", "D" };
            var chances = new List<int> { 40, 75, 40, 90 };

            TargetingController.SortByHitChance(targets, chances);

            CollectionAssert.AreEqual(new[] { "D", "B", "A", "C" }, targets);
            CollectionAssert.AreEqual(new[] { 90, 75, 40, 40 }, chances);
        }

        [Test]
        public void NextTarget_StartsWithBest_ThenLoops()
        {
            Assert.AreEqual(0, TargetingController.GetNextTargetIndex(-1, 3), "Sans cible : la meilleure.");
            Assert.AreEqual(1, TargetingController.GetNextTargetIndex(0, 3));
            Assert.AreEqual(0, TargetingController.GetNextTargetIndex(2, 3), "Après la dernière : retour à la première.");
            Assert.AreEqual(-1, TargetingController.GetNextTargetIndex(-1, 0));
        }

        [Test]
        public void Camera_TurnsTowardTarget_ByRotationSteps_TheShortWay()
        {
            // Cible vers +X (90°) depuis une vue vers +Z (0°).
            Assert.AreEqual(90f, CameraController.GetClosestFacingYaw(0f, Vector3.right, 90f), 0.01f);
            // Vue à 360° (angle non borné) : la même direction donne 450°, sans faire un tour complet.
            Assert.AreEqual(450f, CameraController.GetClosestFacingYaw(360f, Vector3.right, 90f), 0.01f);
            // Direction en diagonale légère : arrondie au pas le plus proche.
            Assert.AreEqual(0f, CameraController.GetClosestFacingYaw(0f, new Vector3(0.3f, 0f, 1f), 90f), 0.01f);
            // Direction nulle : la vue ne bouge pas.
            Assert.AreEqual(180f, CameraController.GetClosestFacingYaw(180f, Vector3.zero, 90f), 0.01f);
        }
    }
}
