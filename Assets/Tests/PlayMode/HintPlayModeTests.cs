using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Info-bulles (étape 152), en mode Play : la bulle attend, explique un bouton grisé, suit la souris, et décrit un soldat ou le budget.</summary>
    public sealed class HintPlayModeTests : MissionPlayModeTestBase
    {
        private static HoverTip Find(string objectName)
        {
            foreach (HoverTip tip in Object.FindObjectsByType<HoverTip>(FindObjectsInactive.Include))
            {
                if (tip.name == objectName)
                {
                    return tip;
                }
            }
            Assert.Fail($"pas d'info-bulle sur {objectName}");
            return null;
        }

        private static IEnumerator Hover(HoverTip tip)
        {
            tip.OnPointerEnter(null);
            yield return new WaitForSecondsRealtime(HoverTipBubble.Delay + 0.1f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator InMission_AGreyButtonSaysWhy_AndATileDescribesItsSoldier()
        {
            yield return StartMission(MissionType.Elimination, 4263, 1);
            yield return null;
            Unit soldier = SquadUnits()[0];
            selection.Select(soldier);
            HoverTip reload = Find("ReloadButton");
            reload.OnPointerEnter(null);
            yield return null;
            Assert.IsFalse(HoverTipBubble.Current.IsShown, "pas tout de suite");
            yield return new WaitForSecondsRealtime(HoverTipBubble.Delay + 0.1f);
            yield return null;
            Assert.IsTrue(HoverTipBubble.Current.IsShown);
            StringAssert.Contains("Impossible : " + ActionHints.FullMagazine, HoverTipBubble.Current.Label);
            Assert.Greater(HoverTipBubble.Current.Panel.rect.height, 40f);

            // Le voisin répond aussitôt ; quitter le bouton éteint la bulle.
            HoverTip aim = Find("AimButton");
            reload.OnPointerExit(null);
            aim.OnPointerEnter(null);
            yield return null;
            StringAssert.Contains("TIRER", HoverTipBubble.Current.Label);
            StringAssert.DoesNotContain("Impossible", HoverTipBubble.Current.Label);
            soldier.GetComponent<UnitActionPoints>().TrySpend(2);
            yield return new WaitForSecondsRealtime(0.4f);
            StringAssert.Contains(ActionHints.NoPoints, HoverTipBubble.Current.Label, "le texte suit ce qui se passe");
            aim.OnPointerExit(null);
            yield return null;
            Assert.IsFalse(HoverTipBubble.Current.IsShown);

            yield return Hover(Find("SquadTile_" + soldier.DisplayName));
            StringAssert.Contains(soldier.DisplayName, HoverTipBubble.Current.Label);
            StringAssert.Contains("Vie ", HoverTipBubble.Current.Label);
            foreach (string button in new[] { "OverwatchButton", "HunkerButton", "GrenadeButton", "EndTurnButton", "SquadMoveButton", "WatchAllButton", "SkillButton" })
            {
                Assert.IsNotEmpty(Find(button).Text, button);
            }
        }

        [UnityTest]
        public IEnumerator AtTheBase_EveryMenuButtonAndTheBudgetAreExplained()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4263);
            yield return LoadBase(true);
            foreach (string button in BaseHints.Buttons.Keys)
            {
                Assert.IsNotEmpty(Find(button).Text, button);
            }
            long budget = state.budget;
            HoverTip funds = null;
            foreach (HoverTip tip in Object.FindObjectsByType<HoverTip>())
            {
                funds = tip.TryGetComponent(out Text label) && label.text.StartsWith("Budget") ? tip : funds;
            }
            Assert.IsNotNull(funds);
            yield return Hover(funds);
            StringAssert.Contains("Prochain bilan", HoverTipBubble.Current.Label);
            Assert.AreEqual(budget, state.budget);
        }
    }
}
