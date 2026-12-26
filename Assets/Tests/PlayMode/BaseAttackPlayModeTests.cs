using System.Collections;
using DoorToHeaven.AI;
using DoorToHeaven.BaseManagement;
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
    /// <summary>Attaque de la base dans la campagne (étape 56) : de la nouvelle au combat, puis sauvegarde pendant l'attaque.</summary>
    public sealed class BaseAttackPlayModeTests : MissionPlayModeTestBase
    {
        private static string TextOf(string objectName)
        {
            GameObject found = GameObject.Find(objectName);
            Assert.IsNotNull(found, "objet absent ou caché : " + objectName);
            return found.GetComponentInChildren<Text>().text;
        }

        private static void Click(string objectName)
        {
            GameObject found = GameObject.Find(objectName);
            Assert.IsNotNull(found, "bouton absent ou caché : " + objectName);
            Assert.IsTrue(found.GetComponent<Button>().interactable, "bouton désactivé : " + objectName);
            found.GetComponent<Button>().onClick.Invoke();
        }

        private void BindMission()
        {
            builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            mission = Object.FindAnyObjectByType<MissionController>();
            extraction = Object.FindAnyObjectByType<ExtractionController>();
            interact = Object.FindAnyObjectByType<InteractController>();
            selection = Object.FindAnyObjectByType<UnitSelectionController>();
            turns = Object.FindAnyObjectByType<TurnManager>();
            grid = Object.FindAnyObjectByType<GridManager>().Grid;
        }

        [UnityTest]
        public IEnumerator AttackedBase_StopsTheTime_AndLeadsToTheFight()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            Assert.AreEqual("COMPOSER LA PORTE", TextOf("DialGateButton"));
            state.baseAttack = new BaseAttackState { attacks = 1, underAttack = true };
            state.storyNews.Add(new StoryNews { type = StoryNewsType.BaseAttack });
            yield return LoadBase(readNews: false);
            var preparation = Object.FindAnyObjectByType<SquadPreparationHud>();
            var clock = Object.FindAnyObjectByType<BaseClock>();
            Assert.AreEqual("ACTIVATION NON PROGRAMMÉE DE LA PORTE", TextOf("FundingReportTitle"));
            Assert.IsFalse(preparation.IsOpen, "la nouvelle se lit d'abord");
            ContinueNews();
            Assert.IsTrue(preparation.IsOpen, "le choix des défenseurs s'ouvre tout seul");
            StringAssert.Contains("DÉFENSE DE LA BASE", TextOf("PreparationInfo"));

            // La fenêtre peut se fermer (infirmerie, armurerie…), mais le temps reste arrêté et le bouton y ramène.
            preparation.Close();
            clock.SetSpeed(3);
            Assert.IsTrue(clock.IsPaused);
            int day = state.day, hour = state.hour;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(day, state.day);
            Assert.AreEqual(hour, state.hour);
            Assert.AreEqual("DÉFENDRE LA BASE", TextOf("DialGateButton"));
            Click("DialGateButton");
            Assert.IsTrue(preparation.IsOpen);
            Assert.IsFalse(Object.FindAnyObjectByType<GateScreenHud>().IsOpen, "l'ennemi tient la porte");

            Click("LaunchMissionButton");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "CombatTest", "la mission ne s'est pas ouverte");
            yield return null;
            yield return null;
            BindMission();
            Assert.AreEqual(MissionType.BaseDefense, mission.Type);
            Assert.AreEqual(BaseDefenseDestination.BaseDesignation, CampaignSession.PendingDestination);
            Assert.IsTrue(Object.FindAnyObjectByType<DeploymentController>().StartMission());
            yield return null;
            Time.timeScale = 20f;
            Unit soldier = SquadUnits()[0];
            foreach (Unit unit in SquadUnits())
            {
                unit.GetComponent<Health>().SetMaxHealth(500);
            }
            (builder.Objective as DefenseObjective).TakeDamage(99, Object.FindAnyObjectByType<EnemyAwareness>().Enemies[0]);
            for (int turn = 0; turn < 16 && mission.Outcome == MissionOutcome.InProgress; turn++)
            {
                foreach (Unit enemy in Enemies())
                {
                    enemy.GetComponent<Health>().TakeDamage(999, soldier);
                }
                if (mission.Outcome == MissionOutcome.InProgress)
                {
                    yield return EndTurn();
                }
            }
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            yield return WaitUntil(() => !CampaignSession.IsMissionInProgress, "le bilan n'a pas été appliqué");
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state));
            Assert.IsFalse(state.IsCampaignOver);
            Assert.AreEqual(day, state.day, "pas de voyage");
            Assert.AreEqual(state.lastMission.sentSoldierIds.Count, state.lastMission.soldierResults.Count, "les gardes ne sont pas au bilan");
            Assert.AreEqual(150000, state.lastMission.repairCost);

            Time.timeScale = 1f;
            yield return LoadBase(readNews: false);
            StringAssert.Contains("le générateur est à réparer", TextOf("MissionReportBody"));
            Assert.AreEqual("COMPOSER LA PORTE", TextOf("DialGateButton"));
        }

        /// <summary>Étape 123 : la base est tombée, l'équipe revient du Site Alpha par la porte et la reprend.</summary>
        [UnityTest]
        public IEnumerator LostBase_IsRetaken_FromTheAlphaSite()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            var settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            state.alphaSite = new AlphaSiteState { built = true };
            state.baseAttack = new BaseAttackState { attacks = 1 };
            Assert.IsTrue(CampaignAlphaSite.TryEvacuate(state, settings.StoryRules));
            yield return LoadBase(readNews: false);
            Assert.AreEqual("LA BASE EST TOMBÉE", TextOf("FundingReportTitle"));
            ContinueNews();
            var preparation = Object.FindAnyObjectByType<SquadPreparationHud>();
            Assert.IsTrue(preparation.IsOpen);
            StringAssert.Contains("RECONQUÊTE DE LA BASE", TextOf("PreparationInfo"));
            Assert.AreEqual("REPRENDRE LA BASE", TextOf("DialGateButton"));
            long budget = state.budget;
            Click("LaunchMissionButton");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "CombatTest", "la mission ne s'est pas ouverte");
            yield return null;
            yield return null;
            BindMission();
            Assert.AreEqual(MissionType.Recapture, mission.Type);
            Assert.IsNull(builder.Objective);
            Assert.IsNotNull(GameObject.Find("BaseGenerator"));
            Assert.IsNull(builder.Caches);
            Assert.AreEqual(BaseDefenseRules.GuardCount, builder.Guards.Count, "deux gardes évacués viennent avec l'équipe");
            Assert.IsTrue(Object.FindAnyObjectByType<DeploymentController>().StartMission());
            yield return null;
            Assert.IsTrue(SquadConcealment.Active != null && SquadConcealment.Active.IsConcealed);
            Assert.GreaterOrEqual(Enemies().Count, 4);
            foreach (Unit enemy in Enemies())
            {
                Assert.IsFalse(UnitVisibility.IsVisibleToPlayer(enemy), enemy.DisplayName + " : les murs le cachent");
            }
            foreach (Unit soldier in SquadUnits())
            {
                Assert.IsTrue(extraction.IsInArrivalZone(soldier), "devant la porte : un repli reste possible");
            }
            RemoveEnemies(1);
            Down(LastEnemy());
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            yield return WaitUntil(() => !CampaignSession.IsMissionInProgress, "le bilan n'a pas été appliqué");
            Assert.IsFalse(CampaignAlphaSite.IsBaseLost(state));
            Assert.IsFalse(CampaignBaseAttack.IsUnderAttack(state));
            Assert.AreEqual(settings.StoryRules.AlphaSite.repairCost, state.lastMission.repairCost);
            yield return LoadBase(readNews: false);
            StringAssert.Contains("La base est reprise", TextOf("MissionReportBody"));
            Assert.AreEqual("COMPOSER LA PORTE", TextOf("DialGateButton"));
        }

        [UnityTest]
        public IEnumerator Fight_SavedDuringTheAlarm_ResumesWithTheGuardsAndTheChevrons()
        {
            CampaignState state = BeginCampaign(MissionType.BaseDefense, 4243);
            state.missionDestination = BaseDefenseDestination.BaseDesignation;
            state.baseAttack = new BaseAttackState { attacks = 1, underAttack = true };
            yield return SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            BindMission();
            Assert.IsTrue(Object.FindAnyObjectByType<DeploymentController>().StartMission());
            yield return null;
            Time.timeScale = 20f;
            yield return EndTurn();
            Assert.IsTrue(Object.FindAnyObjectByType<StargateView>().IsDialing);
            Unit guard = builder.Guards[0];
            guard.GetComponent<Health>().TakeDamage(1, SquadUnits()[0]);
            int guardHealth = guard.GetComponent<Health>().Current, squadSize = SquadUnits().Count;
            string guardName = guard.DisplayName;
            var device = builder.Objective as DefenseObjective;
            device.TakeDamage(3, Object.FindAnyObjectByType<EnemyAwareness>().Enemies[0]);
            int deviceHealth = device.Health;
            yield return WaitUntil(() => CampaignSession.CanSaveNow, "sauvegarde impossible");
            CampaignSaveSystem saves = CampaignSaveSystem.CreateDefault();
            SaveHeader header = CampaignSession.QuickSave(saves);
            Assert.AreEqual("En mission : Base (tour 2)", header.location);

            Assert.IsTrue(CampaignSession.Load(saves, header.id));
            yield return SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            BindMission();
            Assert.AreEqual(2, turns.TurnNumber);
            Assert.AreEqual(squadSize, SquadUnits().Count);
            Assert.AreEqual(guardName, builder.Guards[0].DisplayName);
            Assert.AreEqual(guardHealth, builder.Guards[0].GetComponent<Health>().Current);
            Assert.AreEqual(deviceHealth, (builder.Objective as DefenseObjective).Health);
            var waves = Object.FindAnyObjectByType<ReinforcementController>();
            Assert.IsTrue(waves.IsIncoming);
            Assert.IsTrue(Object.FindAnyObjectByType<StargateView>().IsDialing, "les chevrons sont toujours allumés");
            yield return EndTurn();
            Assert.IsNotEmpty(Enemies(), "la vague arrive au tour prévu");
            Assert.AreEqual(2, waves.WavesLeft);
        }
    }
}
