using DoorToHeaven.CameraSystem;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Caméra d'action (étape 110) : quels tirs sont montrés, et où la caméra se place.</summary>
    public sealed class ActionCameraTests
    {
        [TestCase(ActionCameraMode.Never, true, true, true, false)]
        [TestCase(ActionCameraMode.Highlights, true, false, false, false)]
        [TestCase(ActionCameraMode.Highlights, true, true, false, true)]
        [TestCase(ActionCameraMode.Highlights, true, false, true, true)]
        [TestCase(ActionCameraMode.Highlights, false, true, true, false)]
        [TestCase(ActionCameraMode.Always, true, false, false, true)]
        [TestCase(ActionCameraMode.Always, false, true, true, false)]
        public void OnlyWantedAndVisibleShots_AreShown(ActionCameraMode mode, bool visible, bool critical, bool isOut, bool expected)
        {
            Assert.AreEqual(expected, ActionCameraRules.ShouldPlay(mode, visible, critical, isOut));
        }

        [Test]
        public void TheCamera_IsBehindTheShooter_AndLooksAtTheTarget()
        {
            Vector3 shooter = new Vector3(4f, 1f, 4f), target = new Vector3(4f, 1f, 14f);
            Assert.IsTrue(ActionCameraRules.TryPlace(shooter, target, (from, to) => true, out Vector3 position, out Quaternion rotation, out float view));
            Assert.Less(position.z, shooter.z, "derrière");
            Assert.Greater(position.x, shooter.x, "épaule droite");
            Vector3 chest = target + Vector3.up * ActionCameraRules.ChestHeight;
            Assert.Less(Vector3.Angle(rotation * Vector3.forward, chest - position), 0.1f);
            Assert.That(view, Is.InRange(28f, 50f));
        }

        [Test]
        public void AWall_SendsItToTheOtherSide_ThenAboveAll_ThenNowhere()
        {
            Vector3 shooter = new Vector3(4f, 0f, 4f), target = new Vector3(4f, 0f, 14f);
            Assert.IsTrue(ActionCameraRules.TryPlace(shooter, target, (from, to) => to.x <= 4f && from.x <= 4f, out Vector3 left, out _, out _));
            Assert.Less(left.x, shooter.x);
            Assert.IsTrue(ActionCameraRules.TryPlace(shooter, target, (from, to) => Mathf.Max(from.y, to.y) > 4f, out Vector3 high, out _, out _));
            Assert.Greater(high.y, 4f);
            Assert.IsFalse(ActionCameraRules.TryPlace(shooter, target, (from, to) => false, out _, out _, out _));
            Assert.IsFalse(ActionCameraRules.TryPlace(shooter, shooter + Vector3.right, (from, to) => true, out _, out _, out _), "trop près");
        }
    }
}
