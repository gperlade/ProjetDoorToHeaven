using DoorToHeaven.Core;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Vitesse du jeu (GameDesign, « Vitesse du jeu »).</summary>
    public sealed class GameSpeedTests
    {
        private GameObject speedObject;

        [TearDown]
        public void TearDown()
        {
            if (speedObject != null)
            {
                Object.DestroyImmediate(speedObject);
            }
            Time.timeScale = 1f;
        }

        [Test]
        public void Speeds_AreOneTwoAndFour()
        {
            CollectionAssert.AreEqual(new[] { 1f, 2f, 4f }, GameSpeedRules.Speeds);
            Assert.AreEqual(2f, GameSpeedRules.Sanitize(2.2f));
            Assert.AreEqual(1f, GameSpeedRules.Sanitize(-3f));
            Assert.AreEqual(4f, GameSpeedRules.Sanitize(10f));
        }

        [Test]
        public void Announcements_SpeedUpButStayReadable()
        {
            Assert.AreEqual(0.8f, GameSpeedRules.GetAnnouncementRealSeconds(0.8f, 1f), 0.0001f);
            Assert.AreEqual(0.4f, GameSpeedRules.GetAnnouncementRealSeconds(0.8f, 2f), 0.0001f);
            Assert.AreEqual(0.4f, GameSpeedRules.GetAnnouncementRealSeconds(0.8f, 4f), 0.0001f, "Minimum 0,4 s.");
            Assert.AreEqual(0.3f, GameSpeedRules.GetAnnouncementRealSeconds(0.3f, 4f), 0.0001f, "Jamais plus long que la pause prévue.");
            Assert.AreEqual(0f, GameSpeedRules.GetAnnouncementRealSeconds(0f, 2f));
        }

        [Test]
        public void Controller_AppliesSpeedToTheWholeGame()
        {
            speedObject = new GameObject("GameSpeed");
            GameSpeedController controller = speedObject.AddComponent<GameSpeedController>();
            float notified = 0f;
            controller.SpeedChanged += speed => notified = speed;

            controller.SetSpeed(4f);
            Assert.AreEqual(4f, controller.CurrentSpeed);
            Assert.AreEqual(4f, Time.timeScale);
            Assert.AreEqual(4f, notified);

            controller.SetSpeed(1f);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void Hud_SpeedLabels()
        {
            Assert.AreEqual("×1", GameSpeedHud.FormatSpeedLabel(1f));
            Assert.AreEqual("×4", GameSpeedHud.FormatSpeedLabel(4f));
        }
    }
}
