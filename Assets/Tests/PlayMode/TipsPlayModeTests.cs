using System.Collections;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Conseils (étape 60) dans la vraie mission et la vraie base : ils arrivent au bon moment et une seule fois.</summary>
    public sealed class TipsPlayModeTests : MissionPlayModeTestBase
    {
        private float delay;

        [SetUp]
        public void SetUpTips()
        {
            delay = TipHud.DelayBetweenTips;
            TipHud.DelayBetweenTips = 0f;
            GameOptionsStore.UseForTests(new GameOptions());
        }

        [TearDown]
        public void TearDownTips()
        {
            TipHud.DelayBetweenTips = delay;
        }

        [UnityTest]
        public IEnumerator Mission_ShowsEachTipOnce_AndTheButtonStopsThem()
        {
            yield return StartMission(MissionType.Recovery, 5);
            var tips = Object.FindAnyObjectByType<TipHud>();
            CollectionAssert.AreEquivalent(TipCatalog.All.Where(tip => tip.Place == TipPlace.Mission).Select(tip => tip.Id),
                Object.FindAnyObjectByType<MissionTips>().WatchedIds, "chaque conseil de mission a sa situation");

            tips.Close(); // conseil du déploiement, ouvert avant le lancement
            selection.Select(selection.Units[0]);
            yield return WaitForTip(tips, "mission.move");
            StringAssert.Contains("2 points d'action", GameObject.Find("TipBody").GetComponent<Text>().text);
            Assert.AreEqual(1f, Time.timeScale, "le combat n'est pas arrêté");
            Click("TipCloseButton");
            Assert.IsFalse(tips.IsOpen);
            Assert.IsTrue(GameOptionsStore.Current.IsTipSeen("mission.move"));

            yield return EndTurn();
            yield return WaitUntil(() => tips.IsOpen, "pas de conseil au tour 2");
            Assert.AreNotEqual("mission.move", tips.Current.Id);

            Click("TipDisableButton");
            Assert.IsFalse(GameOptionsStore.Current.showTips);
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsFalse(tips.IsOpen);
        }

        [UnityTest]
        public IEnumerator Base_ShowsTheWelcome_ThenTheTipOfEachWindow()
        {
            yield return LoadBase();
            var tips = Object.FindAnyObjectByType<TipHud>();
            var clock = Object.FindAnyObjectByType<BaseClock>();
            CollectionAssert.AreEquivalent(TipCatalog.All.Where(tip => tip.Place == TipPlace.Base).Select(tip => tip.Id),
                Object.FindAnyObjectByType<BaseTips>().WatchedIds, "chaque conseil de la base a sa situation");
            clock.SetSpeed(1);
            yield return WaitForTip(tips, "base.welcome");
            Assert.IsTrue(clock.IsPaused);
            Click("TipCloseButton");
            Assert.AreEqual(1, clock.SpeedIndex);

            Click("PersonnelButton");
            yield return WaitForTip(tips, "base.personnel");
            Click("TipCloseButton");
            Object.FindAnyObjectByType<PersonnelHud>().Close();

            CampaignSession.Current.soldiers[0].status = SoldierStatus.Wounded;
            yield return WaitForTip(tips, "base.wounded");
            Click("TipCloseButton");
        }

        [UnityTest]
        public IEnumerator Options_ListEveryTip_AndCanShowThemAgain()
        {
            yield return LoadBase();
            var options = Object.FindAnyObjectByType<OptionsPanel>();
            GameOptionsStore.Current.showTips = false;
            GameOptionsStore.Current.MarkTipSeen("base.welcome");
            options.Open();
            Click("Tab_Help");
            var page = Object.FindAnyObjectByType<HelpPage>();
            Assert.AreEqual(TipCatalog.All.Count, page.GetComponentsInChildren<PersonnelRow>().Length);
            page.Select(1);
            Assert.AreEqual(TipCatalog.All[1].Title, GameObject.Find("HelpTitle").GetComponent<Text>().text);
            Click("HelpResetButton");
            Assert.IsTrue(GameOptionsStore.Current.showTips);
            Assert.AreEqual(0, GameOptionsStore.Current.seenTips.Count);
            Click("Tab_Game");
            Assert.IsFalse(page.gameObject.activeSelf);
        }

        private static IEnumerator WaitForTip(TipHud tips, string id)
        {
            float end = Time.realtimeSinceStartup + 5f;
            while (!tips.IsOpen && Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
            Assert.IsTrue(tips.IsOpen, id);
            Assert.AreEqual(id, tips.Current.Id);
        }

        private static void Click(string name)
        {
            GameObject target = GameObject.Find(name);
            Assert.IsNotNull(target, name);
            target.GetComponent<Button>().onClick.Invoke();
        }
    }
}
