using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Décorations (étape 144), en mode Play : l'exploit pendant la mission, la remise à la base, puis l'effet à la mission suivante.</summary>
    public sealed class MedalPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator RaisingAComrade_WinsTheSilverStar_ChosenAtTheBase()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 5144);
            yield return StartMission(MissionType.Elimination, 5144);
            List<Unit> squad = SquadUnits();
            Unit savior = squad.Find(unit => unit.DisplayName == "Essai Un"), hurt = squad.Find(unit => unit.DisplayName == "Essai Deux");
            Down(hurt);
            Assert.IsTrue(hurt.GetComponent<UnitDowned>().Rescue(2, savior));
            Assert.IsTrue(savior.GetComponent<UnitDowned>().HasSavedComrade);
            Assert.IsFalse(hurt.GetComponent<UnitDowned>().HasSavedComrade);
            foreach (Unit enemy in Enemies())
            {
                enemy.GetComponent<Health>().TakeDamage(99);
            }
            yield return WaitUntil(() => state.missionReportPending, "mission sans fin");
            Assert.IsTrue(state.lastMission.FindResult(1).savedComrade);
            StringAssert.Contains("Étoile d'argent", state.lastMission.medalNews);

            state.missionReportPending = false;
            state.storyNews.RemoveAll(news => !CampaignMedals.IsNews(news) || news.detail != "1");
            yield return LoadBase(false);
            Assert.IsNull(GameObject.Find("FundingReportContinueButton"), "il faut choisir");
            Assert.AreEqual("ESPRIT CLAIR", GameObject.Find("DecisionButton_1").GetComponentInChildren<Text>().text);
            Text body = GameObject.Find("FundingReportBody").GetComponent<Text>();
            StringAssert.Contains("Essai Un", body.text);
            GameObject.Find("DecisionButton_1").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(CampaignMedals.IsDecision(state), "la nouvelle est lue");
            Assert.AreEqual(MedalType.SilverStar, state.FindSoldier(1).medals.Single().type);
            ContinueNews();
            Object.FindAnyObjectByType<PersonnelHud>().Open();
            Object.FindAnyObjectByType<SoldierSheetHud>().Open(1);
            StringAssert.Contains("Étoile d'argent</color> : jamais secoué", GameObject.Find("SheetInfo").GetComponent<Text>().text);
            CampaignSession.End();
        }

        [UnityTest]
        public IEnumerator EveryCeremony_FitsInTheWindow()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            state.soldiers[0].name = "Maximilienne Vandenberghe";
            foreach (MedalType type in CampaignMedals.ByRarity)
            {
                state.storyNews.Clear();
                CampaignMedals.Announce(state, state.soldiers[0], type);
                yield return LoadBase(false);
                Canvas.ForceUpdateCanvases();
                Text body = GameObject.Find("FundingReportBody").GetComponent<Text>();
                Assert.LessOrEqual(body.preferredHeight, body.rectTransform.rect.height, type.ToString());
                foreach (string button in new[] { "DecisionButton_1", "DecisionButton_2" })
                {
                    Text label = GameObject.Find(button).GetComponentInChildren<Text>();
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, label.text);
                }
                ContinueNews();
            }
            Assert.AreEqual(CampaignMedals.ByRarity.Length, state.soldiers[0].medals.Count);
            CampaignSession.End();
        }

        [UnityTest]
        public IEnumerator TheEffect_FollowsTheSoldierIntoTheNextMission()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 5145);
            state.FindSoldier(1).medals.Add(new SoldierMedal { type = MedalType.Honor, choice = 1 });
            state.FindSoldier(1).medals.Add(new SoldierMedal { type = MedalType.Air, choice = 0 });
            yield return StartMission(MissionType.Elimination, 5145);
            Unit decorated = SquadUnits().Find(unit => unit.DisplayName == "Essai Un");
            Assert.AreEqual(2, UnitPerks.Get(decorated, PerkType.Health));
            Assert.AreEqual(1, UnitPerks.Get(decorated, PerkType.Mobility));
            Health health = decorated.GetComponent<Health>();
            Assert.AreEqual(health.Max, health.Current, "il part avec tous ses points de vie");
            CampaignSession.End();
        }
    }
}
