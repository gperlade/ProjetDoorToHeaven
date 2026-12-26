using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Embuscade d'une expédition (étape 122) en mode Play : le choix à la base, le combat, le retour par la porte.</summary>
    public sealed class AmbushPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Ambush_StartsConcealed_TheOpenGateCallsEveryone_AndItEndsThere()
        {
            yield return StartMission(MissionType.Ambush, 6200, 3);
            Time.timeScale = 20f;
            Assert.IsInstanceOf<AmbushObjective>(builder.Objective);
            Assert.IsTrue(SquadConcealment.Active != null && SquadConcealment.Active.IsConcealed, "l'équipe a vu le piège à temps");
            Assert.IsNull(builder.Caches);
            Assert.IsFalse(Object.FindAnyObjectByType<StargateView>().IsOpen, "la porte est loin, et fermée");
            Assert.IsTrue(mission.IsObjectiveDone);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome);
            StringAssert.Contains("DHD", builder.Objective.Describe());
            List<Unit> squad = SquadUnits();
            foreach (Unit soldier in squad)
            {
                Assert.IsFalse(extraction.IsInArrivalZone(soldier));
                soldier.GetComponent<Health>().SetMaxHealth(60); // il s'agit de voir l'ennemi venir, pas de survivre
            }
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            var reinforcements = Object.FindAnyObjectByType<ReinforcementController>();
            Assert.AreEqual(2, reinforcements.WaveCount);
            Assert.IsFalse(awareness.IsAlerted);
            Assert.IsFalse(reinforcements.IsIncoming);

            // L'ouverture de la porte se voit de loin : tous les ennemis accourent, et des renforts arrivent derrière l'équipe.
            yield return OpenGate(squad[0]);
            StringAssert.Contains("ouverte", builder.Objective.Describe());
            Assert.IsTrue(awareness.Enemies.Count > 0);
            foreach (Unit enemy in awareness.Enemies)
            {
                if (TargetFinder.IsInPlay(enemy))
                {
                    Assert.IsTrue(awareness.IsEnemyAlerted(enemy), enemy.DisplayName);
                }
            }
            Assert.IsFalse(SquadConcealment.Active.IsConcealed);
            yield return EndTurn();
            Assert.IsTrue(reinforcements.IsIncoming, "annoncés à la fin du tour de l'alerte");
            GridPosition start = builder.Objective.Cell;
            foreach (Vector2Int cell in builder.Layout.DeploymentCells)
            {
                Assert.GreaterOrEqual(Vector2.Distance(cell, new Vector2(reinforcements.Site.X, reinforcements.Site.Z)), ReinforcementRules.MinArrivalZoneDistance);
            }
            Assert.LessOrEqual(Vector2.Distance(new Vector2(start.X, start.Z), new Vector2(reinforcements.Site.X, reinforcements.Site.Z)), 20f, "près du départ de l'équipe");

            foreach (Unit soldier in squad)
            {
                Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome, "il reste un soldat");
                yield return LeaveThroughGate(soldier);
            }
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            Assert.AreEqual(MissionEndReason.ObjectiveDone, mission.EndReason);
        }

        [UnityTest]
        public IEnumerator Base_AsksThenPlaysTheFight_AndTheRewardComesHome()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            state.day = 8;
            CampaignExpedition.Progress(state, 1, settings.StoryRules, new System.Random(3));
            state.storyNews.Clear();
            var offer = new ExpeditionOffer { type = ExpeditionType.Trinium, world = "G4K-731", description = "Désert de sable. Une mine." };
            state.expedition.offers.Insert(0, offer);
            int first = state.soldiers[0].id;
            int second = state.soldiers[1].id;
            Assert.AreEqual(ExpeditionCheck.Ok, CampaignExpedition.TryLaunch(state, offer, new[] { first, second }, settings.StoryRules.Expedition));
            state.expedition.risk = 100;
            CampaignRules.AdvanceHours(state, state.expedition.hoursLeft, null, story: settings.StoryRules);
            yield return LoadBase(false);
            while (!CampaignExpedition.IsAmbushDecision(state))
            {
                ContinueNews();
            }
            Assert.IsNull(GameObject.Find("FundingReportContinueButton"), "il faut choisir");
            GameObject fight = GameObject.Find("DecisionButton_1");
            Assert.AreEqual(CampaignExpedition.FightLabel, fight.GetComponentInChildren<Text>().text);
            Assert.AreEqual(CampaignExpedition.AbandonLabel, GameObject.Find("DecisionButton_2").GetComponentInChildren<Text>().text);
            int trinium = state.trinium;
            fight.GetComponent<Button>().onClick.Invoke();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == MissionScene, "le combat ne se charge pas");
            yield return null;
            yield return null;
            Assert.IsTrue(state.missionInProgress);
            CollectionAssert.AreEqual(new[] { first, second }, state.missionSquad);
            builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            mission = Object.FindAnyObjectByType<MissionController>();
            selection = Object.FindAnyObjectByType<UnitSelectionController>();
            Assert.AreEqual(MissionType.Ambush, mission.Type);
            Assert.AreEqual(EnvironmentChoice.Desert, builder.Plan.environmentId);
            Assert.AreEqual(2, SquadUnits().Count);
            Assert.IsNull(builder.Ally);
            Assert.IsNull(builder.Vehicle);

            // Tous les ennemis présents tombent : l'embuscade est brisée.
            Assert.IsTrue(Object.FindAnyObjectByType<DeploymentController>().StartMission());
            yield return null;
            RemoveEnemies(1);
            Down(LastEnemy());
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            yield return WaitUntil(() => !state.missionInProgress, "pas de rapport");
            Assert.AreEqual(trinium + 12, state.trinium - state.lastMission.trinium);
            Assert.IsFalse(CampaignExpedition.IsActive(state));
            Assert.IsTrue(state.storyNews.Exists(news => news.type == StoryNewsType.ExpeditionBack));
            yield return LoadBase(false);
            Assert.AreEqual("Base", SceneManager.GetActiveScene().name);
        }
    }
}
