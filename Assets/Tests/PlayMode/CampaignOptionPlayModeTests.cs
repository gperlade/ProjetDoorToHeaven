using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Options avancées en mode Play (étape 113) : fenêtre du menu principal, effets en mission.</summary>
    public sealed class CampaignOptionPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheMenu_ChoosesTheOptions_AndTheCampaignReceivesThem()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
            yield return null;
            Press("NewGameButton");
            Text label = GameObject.Find("AdvancedOptionsButton").GetComponentInChildren<Text>();
            Assert.AreEqual("OPTIONS AVANCÉES : AUCUNE", label.text);
            Press("AdvancedOptionsButton");
            var window = Object.FindAnyObjectByType<CampaignOptionsWindow>();
            Assert.IsTrue(window.IsOpen);
            Press("Option_LongFights");
            Press("Option_RedFog");
            Press("Option_NoRescue");
            Press("Option_NoRescue");
            Assert.AreEqual(CampaignOption.LongFights | CampaignOption.RedFog, window.Chosen);
            Assert.AreEqual("COMBATS LONGS : OUI", GameObject.Find("Option_LongFights").GetComponentInChildren<Text>().text);
            Assert.AreEqual("MORT IMMÉDIATE : NON", GameObject.Find("Option_NoRescue").GetComponentInChildren<Text>().text);
            Press("Back");
            Assert.IsFalse(window.IsOpen);
            Assert.AreEqual("OPTIONS AVANCÉES : 2", label.text);

            // Les sauvegardes des tests sont dans un dossier à part.
            Press("StartCampaignButton");
            Assert.AreEqual(CampaignOption.LongFights | CampaignOption.RedFog, CampaignSession.Current.options);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator InMission_HealthTimersWoundsAndDeath_FollowTheOptions()
        {
            yield return StartMission(MissionType.Sabotage, 5113);
            int turns = builder.Objective.TurnLimit;
            Unit soldier = SquadUnits()[0];
            int normal = soldier.GetComponent<Health>().Max;

            yield return StartMission(MissionType.Sabotage, 5113, 1, plan => plan.options =
                CampaignOption.LongFights | CampaignOption.LongTimers | CampaignOption.RedFog | CampaignOption.NoRescue);
            Assert.AreEqual(CampaignOptionRules.ScaleTurns(CampaignOption.LongTimers, turns), builder.Objective.TurnLimit);
            Assert.Greater(builder.Objective.TurnLimit, turns);
            soldier = SquadUnits()[0];
            var health = soldier.GetComponent<Health>();
            Assert.AreEqual(CampaignOptionRules.ScaleHealth(CampaignOption.LongFights, normal), health.Max);
            Unit enemy = LastEnemy();
            Assert.AreEqual(CampaignOptionRules.ScaleHealth(CampaignOption.LongFights, UnitEnemyType.GetData(enemy).MaxHealth), enemy.GetComponent<Health>().Max);

            // Brouillard rouge : le blessé vise moins bien, et la fenêtre de visée le dit.
            Assert.AreEqual(0, Health.GetWoundAimPenalty(soldier));
            health.TakeDamage(health.Max - 1);
            Assert.AreEqual(20, Health.GetWoundAimPenalty(soldier));
            var prediction = new ShotPrediction();
            prediction.Compute(grid, soldier, soldier.GetComponent<Combatant>(), enemy);
            bool written = false;
            foreach (HitModifier modifier in prediction.Modifiers)
            {
                written |= modifier.Label == CampaignOptionRules.RedFogLabel && modifier.Value == -20;
            }
            Assert.IsTrue(written);

            // Mort immédiate : personne à secourir.
            health.TakeDamage(5);
            Assert.IsFalse(soldier.GetComponent<UnitDowned>().IsBleeding);
            yield return null;
            Assert.IsFalse(soldier.IsPlacedOnGrid, "mort, et non à terre");
            Assert.IsFalse(MissionConditions.Options == CampaignOption.None);
            yield return EndTurn();
            Assert.IsFalse(soldier.GetComponent<UnitDowned>().CanBeRescued);
        }

        private static void Press(string button)
        {
            GameObject target = GameObject.Find(button);
            Assert.IsNotNull(target, button);
            target.GetComponent<Button>().onClick.Invoke();
        }
    }
}
