using DoorToHeaven.AI;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Approche discrète (étape 79) : règles sans scène.</summary>
    public sealed class ConcealmentTests
    {
        private EnemyBehaviorData behavior;

        [SetUp]
        public void SetUp() => behavior = ScriptableObject.CreateInstance<EnemyBehaviorData>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(behavior);

        [Test]
        public void RestingGuards_SeeHalfAsFar_AndSentinelsALittleFarther()
        {
            Assert.IsTrue(ConcealmentRules.IsEnabled(behavior));
            Assert.AreEqual(0.5f, ConcealmentRules.GetVisionFactor(behavior, EnemyGroupBehavior.Patrol), 0.001f);
            Assert.AreEqual(0.7f, ConcealmentRules.GetVisionFactor(behavior, EnemyGroupBehavior.Sentinel), 0.001f);
            Assert.AreEqual(ConcealmentRules.DefaultVisionFactor, ConcealmentRules.GetVisionFactor(null, EnemyGroupBehavior.Post), 0.001f);
        }

        [Test]
        public void SettingOfOne_BringsTheOldRuleBack()
        {
            JsonUtility.FromJsonOverwrite("{\"concealedVisionFactor\":1}", behavior);
            Assert.IsFalse(ConcealmentRules.IsEnabled(behavior));
            Assert.AreEqual(1f, ConcealmentRules.GetVisionFactor(behavior, EnemyGroupBehavior.Sentinel), 0.001f, "jamais moins que les autres");
        }

        [Test]
        public void Tip_QuotesTheSettings()
        {
            string text = TipCatalog.Find("mission.concealed").Body;
            StringAssert.Contains($"+{behavior.AmbushAim} de visée", text);
            StringAssert.Contains($"+{behavior.AmbushCritical} % de critique", text);
        }
    }
}
