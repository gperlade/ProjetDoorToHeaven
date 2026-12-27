using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Campaign.Testing;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Interception (étape 138) en mode Play : la nouvelle, le combat dans sa fenêtre, l'épave à la porte et sur la carte.</summary>
    public sealed class InterceptionPlayModeTests : MissionPlayModeTestBase
    {
        private static void Click(string name) => GameObject.Find(name).GetComponent<Button>().onClick.Invoke();
        private static string TextOf(string name) => GameObject.Find(name).GetComponentInChildren<Text>().text;

        [UnityTest]
        public IEnumerator AnAlkesh_IsIntercepted_ThenItsWreckIsAtTheGate()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            state.naquadah = 5;
            state.confidence = 50;
            foreach (TestTool tool in CampaignTestTools.Soldiers)
            {
                if (tool.Label.Contains("F-302"))
                {
                    tool.Run(state, settings);
                }
            }
            Assert.AreEqual(2, CampaignAirspace.CountReady(state));
            var news = Object.FindAnyObjectByType<FundingReportHud>();
            news.Show();
            Assert.AreEqual("INTERCEPTER", TextOf("DecisionButton_1"));
            Assert.AreEqual("PLUS TARD", TextOf("DecisionButton_2"));
            StringAssert.Contains("2 F-302 prêts", GetAllTexts());

            Click("DecisionButton_1");
            var window = Object.FindAnyObjectByType<InterceptionHud>();
            Assert.IsTrue(window.IsOpen && news.IsOpen);
            Assert.IsNull(GameObject.Find("DecisionButton_1"), "la nouvelle laisse la place au combat");
            Assert.IsTrue(BaseClock.IsBlocked(state));
            Assert.IsFalse(window.CloseButton.gameObject.activeSelf);
            window.Fight.Fighters[0].Hull = 1;
            Click("InterceptionManeuver_Missile");
            Assert.IsTrue(window.Fight.MissileUsed);
            if (!window.Fight.IsOver)
            {
                // Avec de la chance, le missile et l'attaque suffisent : le combat est alors déjà fini, et payé.
                Assert.IsFalse(window.ManeuverButtons[3].interactable, "un seul missile");
                Assert.AreEqual(5, state.naquadah, "payé à la fin du combat");
            }
            for (int round = 0; round < 6 && !window.Fight.IsOver; round++)
            {
                window.ManeuverButtons[1].onClick.Invoke();
            }
            Assert.IsTrue(window.Fight.IsOver);
            Assert.AreEqual(3, state.naquadah);
            Assert.IsNotEmpty(window.OutcomeText);
            Assert.IsFalse(state.airspace.scoutPending);
            Assert.IsTrue(window.CloseButton.gameObject.activeSelf);
            Assert.IsFalse(window.BreakOffButton.gameObject.activeSelf);
            window.CloseButton.onClick.Invoke();
            Assert.IsFalse(window.IsOpen || news.IsOpen);
            Assert.IsFalse(BaseClock.IsBlocked(state));

            // Un second, laissé pour plus tard ; puis l'épave d'un troisième est proposée par la porte.
            CampaignAirspace.Sight(state, settings.StoryRules.Airspace);
            state.airspace.fighters.Clear(); // le premier combat a pu coûter les deux appareils
            state.airspace.fighters.Add(new FighterRecord { number = 1 });
            int confidence = state.confidence;
            news.Show();
            Click("DecisionButton_2");
            Assert.IsFalse(news.IsOpen);
            Assert.AreEqual(confidence, state.confidence, "il est encore là : rien n'est perdu");
            Assert.IsTrue(CampaignAirspace.CanIntercept(state));
            CampaignAirspace.LetPass(state, settings.StoryRules.Airspace);
            Assert.AreEqual(confidence - 4, state.confidence);

            CampaignAirspace.Sight(state, settings.StoryRules.Airspace);
            var fight = new AirFight(new[] { 99 }, 1, new AirspaceRules { MissileChance = 100, MissileDamage = 50 }, null);
            fight.Play(AirManeuver.Missile);
            CampaignAirspace.ApplyFight(state, fight, settings.StoryRules.Airspace, settings.DiscoveryRules);
            string designation = state.airspace.wreck.designation;
            Assert.IsNotEmpty(designation);
            Object.FindAnyObjectByType<GateScreenHud>().Open(designation);
            yield return null;
            string all = GetAllTexts();
            StringAssert.Contains("ÉPAVE<", all); // étiquette courte depuis l'étape 168
            StringAssert.Contains("ÉPAVE À FOUILLER", all);
            StringAssert.Contains("9 j", all);
            CampaignSession.End();
        }

        /// <summary>Étape 174 : les F-302 construits après l'arrivée de l'al'kesh peuvent l'attaquer, depuis la nouvelle ou la liste À FAIRE.</summary>
        [UnityTest]
        public IEnumerator FightersBuiltAfterTheAlkeshArrived_AreSentFromTheAgenda()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            state.storyNews.Clear();
            state.pendingReports.Clear();
            var news = Object.FindAnyObjectByType<FundingReportHud>();
            CampaignAirspace.Sight(state, settings.StoryRules.Airspace);
            news.Show();
            Assert.IsNull(GameObject.Find("DecisionButton_1"), "aucun F-302 : rien à décider");
            StringAssert.Contains("Il repartira dans", GetAllTexts());
            ContinueNews();
            Assert.IsFalse(news.IsOpen);
            Assert.IsTrue(state.airspace.scoutPending, "il reste au-dessus de la Terre");
            Assert.IsFalse(news.TryIntercept(), "personne pour décoller");

            CampaignAirspace.AddFighter(state); // l'atelier l'a fini
            news.Show();
            Assert.AreEqual("INTERCEPTER", TextOf("DecisionButton_1"));
            Click("DecisionButton_2");
            Assert.IsFalse(news.IsOpen);

            StringAssert.Contains("Al'kesh au-dessus de la Terre : repart dans 10 j", GetAllTexts(), "liste CHANTIERS à jour sans attendre");
            var agenda = Object.FindAnyObjectByType<AgendaHud>();
            agenda.Refresh(state);
            Assert.AreEqual(AgendaTarget.Interception, agenda.Items[0].Target, "en tête de la liste À FAIRE");
            StringAssert.StartsWith("Al'kesh à intercepter", agenda.Rows[0].GetComponentInChildren<Text>().text);
            yield return null;
            var defects = new List<string>();
            TextFitChecker.Collect("À FAIRE", defects);
            Assert.IsEmpty(defects);
            agenda.Rows[0].onClick.Invoke();
            var window = Object.FindAnyObjectByType<InterceptionHud>();
            Assert.IsTrue(window.IsOpen, "le combat s'ouvre");
            for (int round = 0; round < 6 && !window.Fight.IsOver; round++)
            {
                window.ManeuverButtons[1].onClick.Invoke();
            }
            window.CloseButton.onClick.Invoke();
            Assert.IsFalse(state.airspace.scoutPending);
            StringAssert.DoesNotContain("Al'kesh au-dessus de la Terre : repart", GetAllTexts());
            agenda.Refresh(state);
            foreach (AgendaItem item in agenda.Items)
            {
                Assert.AreNotEqual(AgendaTarget.Interception, item.Target);
            }
            CampaignSession.End();
        }

        private static string GetAllTexts()
        {
            string all = string.Empty;
            foreach (Text text in Object.FindObjectsByType<Text>())
            {
                all += text.text + "\n";
            }
            return all;
        }

        [UnityTest]
        public IEnumerator TheWreckMap_IsPlayable()
        {
            yield return StartMission(MissionType.Recovery, 13801, 3, plan => plan.site = SiteKind.CrashedShip);
            Assert.AreEqual(SiteKind.CrashedShip, builder.Layout.Site);
            Assert.GreaterOrEqual(builder.Layout.Structures.Count, 1);
            Assert.Greater(Enemies().Count, 2);
            Assert.IsNotNull(builder.Objective);
            Assert.AreEqual(4, SquadUnits().Count);
            yield return EndTurn();
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
        }
    }
}
