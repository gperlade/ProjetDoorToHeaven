using System.Collections;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Deployment;
using DoorToHeaven.Maps;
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
    /// <summary>Sonde (étape 51) : envoyée depuis la fenêtre de la porte, elle annonce les vrais ennemis de la mission et montre ceux de dehors.</summary>
    public sealed class ProbePlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Probe_FromTheGateWindow_ShowsTheEnemiesOfTheMission()
        {
            CampaignSession.End();
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            var gate = Object.FindAnyObjectByType<GateScreenHud>();
            gate.Open("G3X-219");
            long budget = state.budget;
            Button button = GameObject.Find("GateProbeButton").GetComponent<Button>();
            Assert.IsTrue(button.interactable);
            button.onClick.Invoke();
            Assert.Less(state.budget, budget);
            Assert.IsFalse(button.interactable);
            Assert.AreEqual("SONDE ENVOYÉE", button.GetComponentInChildren<Text>().text);
            StringAssert.Contains("Sonde :", GameObject.Find("GateMessage").GetComponent<Text>().text);

            // L'équipe part sur la mission que la sonde a vue.
            MissionPlan plan = CampaignProbe.TakePlan(state, "G3X-219");
            Assert.IsNotNull(plan);
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            string[] announced = CampaignProbe.GetEnemies(plan, settings.ProbeRules.Forces, out int width, out int depth).OrderBy(key => key).ToArray();
            CampaignSession.BeginMission(state.soldiers.Take(3).Select(s => s.id), "G3X-219", MissionScene, plan);
            yield return SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            Assert.AreEqual(width, builder.Layout.Width);
            Assert.AreEqual(depth, builder.Layout.Depth);
            var enemies = Object.FindAnyObjectByType<EnemyAwareness>().Enemies.Where(e => e.IsPlacedOnGrid).ToList();
            Assert.AreEqual(announced.Length, enemies.Count);

            // Silhouettes : les ennemis dehors, pas ceux des bâtiments.
            var ghosts = Object.FindAnyObjectByType<EnemyGhostView>();
            int outside = enemies.Count(e => !builder.Layout.IsUnderRoof(e.GridPosition.X, e.GridPosition.Z));
            Assert.Greater(outside, 0);
            Assert.AreEqual(outside, ghosts.ScoutedCount);
            Assert.AreEqual(outside, ghosts.ActiveGhostCount);
            StringAssert.Contains($"Sonde : {outside} ennemi", GameObject.Find("DeploymentHelpPanel").transform.Find("HintLabel").GetComponent<Text>().text);
            Assert.IsTrue(enemies.All(e => !UnitVisibility.IsVisibleToPlayer(e)));

            // Sans sonde, aucune silhouette.
            CampaignSession.End();
            yield return StartMission(MissionType.Elimination, 4270);
            Assert.AreEqual(0, Object.FindAnyObjectByType<EnemyGhostView>().ScoutedCount);
        }
    }
}
