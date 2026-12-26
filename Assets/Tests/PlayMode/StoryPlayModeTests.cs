using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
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
    /// <summary>Histoire de la campagne (étape 48) dans les vraies scènes : premier chapitre à la base, puis mission finale et victoire.</summary>
    public sealed class StoryPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Base_TellsTheStory_AndLeadsToTheMission()
        {
            CampaignSession.End();
            yield return LoadBase(readNews: false);
            CampaignState state = CampaignSession.Current;
            Assert.AreEqual("CHAPITRE 1 — LE REBELLE", TextOf("FundingReportTitle"));
            StringAssert.Contains("G6S-204", TextOf("FundingReportBody"));
            Object.FindAnyObjectByType<StoryHud>().Open();
            Assert.IsFalse(Object.FindAnyObjectByType<StoryHud>().IsOpen, "la nouvelle se lit d'abord");
            ContinueNews();
            Assert.IsFalse(Object.FindAnyObjectByType<FundingReportHud>().IsOpen);

            StringAssert.Contains("libérer le rebelle", TextOf("StoryGoalLabel"));
            Assert.AreEqual("PRÉPARATIFS DE L'INVASION", TextOf("StoryInvasionLabel"));
            GameObject.Find("StoryJournalButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(Object.FindAnyObjectByType<StoryHud>().IsOpen);
            Assert.AreEqual("Le rebelle", TextOf("StoryName"));
            GameObject.Find("StoryStartButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(Object.FindAnyObjectByType<StoryHud>().IsOpen);
            var gate = Object.FindAnyObjectByType<GateScreenHud>();
            Assert.IsTrue(gate.IsOpen);
            bool shown = false;
            foreach (Text text in Object.FindObjectsByType<Text>())
            {
                shown |= text.text.Contains("MISSION DE L'HISTOIRE") && text.text.Contains("SAUVETAGE");
            }
            Assert.IsTrue(shown, "la fenêtre de la porte annonce la mission de l'histoire");
            gate.Close();

            // La flotte est prête : une nouvelle, puis le compte à rebours dans le bandeau.
            state.storyNews.Add(new StoryNews { type = StoryNewsType.FleetReady });
            state.invasionCountdown = 50;
            yield return LoadBase(readNews: false);
            Assert.AreEqual("LA FLOTTE D'INVASION EST PRÊTE", TextOf("FundingReportTitle"));
            ContinueNews();
            StringAssert.StartsWith("LA FLOTTE PART DANS", TextOf("StoryInvasionLabel"));

            state.campaignLost = true;
            state.lossReason = CampaignLossReason.Invasion;
            yield return LoadBase();
            Assert.AreEqual("CAMPAGNE PERDUE", TextOf("FundingReportTitle"));
            StringAssert.Contains("La flotte est partie", TextOf("FundingReportBody"));
        }

        [UnityTest]
        public IEnumerator FinalMission_HasMontu_AndWinsTheCampaign()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4290);
            state.storyInitialized = true;
            state.storyChapter = 6;
            state.missionDestination = "G8Z-711";
            // En campagne, la carte vient de la partie (CampaignStory.PreparePlan la complète au départ).
            state.missionPlan.threatLevel = 8;
            state.missionPlan.environmentId = EnvironmentChoice.Ship; // étape 84 : à bord de son vaisseau amiral
            state.missionPlan.site = SiteKind.GoauldShip;
            state.missionPlan.siteGuards = new[] { "montu", "kull", "elite" };
            yield return StartMission(MissionType.Elimination, 4290);
            Assert.AreEqual(SiteKind.GoauldShip, builder.Layout.Site);
            Unit montu = Enemies().Find(enemy => enemy.DisplayName == "Montu");
            Assert.IsNotNull(montu, "Montu, sans lettre");
            Assert.IsTrue(UnitEnergyShield.IsUp(montu));
            Assert.IsTrue(Enemies().Exists(enemy => UnitEnemyType.IsSuperSoldier(enemy)));

            // Tous les ennemis tombent (renforts compris) : zone sécurisée, chapitre accompli, campagne gagnée.
            Unit soldier = SquadUnits()[0];
            foreach (Unit enemy in Object.FindObjectsByType<Unit>(FindObjectsInactive.Include))
            {
                if (enemy.Team == UnitTeam.Enemy)
                {
                    enemy.GetComponent<Health>().TakeDamage(500, soldier);
                }
            }
            yield return WaitUntil(() => !CampaignSession.IsMissionInProgress, "la mission ne se termine pas");
            Assert.IsTrue(state.campaignWon);
            Assert.AreEqual("Le dieu de la guerre", state.lastMission.storyChapter);
            Assert.AreEqual(1, DefeatedEnemy.Count(state.defeatedEnemies, "montu"));

            yield return LoadBase(readNews: false);
            Assert.IsTrue(BaseClock.IsBlocked(state));
            StringAssert.Contains("Mission de l'histoire accomplie", TextOf("MissionReportBody"));
            GameObject.Find("MissionReportContinueButton").GetComponent<Button>().onClick.Invoke();
            while (TextOf("FundingReportTitle").StartsWith("BILAN"))
            {
                ContinueNews();
            }
            Assert.AreEqual("CAMPAGNE GAGNÉE", TextOf("FundingReportTitle"));
            StringAssert.Contains("Montu est mort", TextOf("FundingReportBody"));
            StringAssert.Contains("Missions réussies : 1", TextOf("FundingReportBody"));
            Assert.IsNull(GameObject.Find("StoryBanner"), "plus d'objectif à afficher");

            // Bilan complet (étape 111) : il s'ouvre par-dessus la fenêtre de fin, puis y revient.
            var epilogue = Object.FindAnyObjectByType<CampaignEpilogueHud>();
            epilogue.OpenButton.onClick.Invoke();
            Assert.IsTrue(epilogue.IsOpen);
            StringAssert.Contains("Missions : 1 réussie sur 1 (100 %)", TextOf("CampaignEpilogueText_1"));
            StringAssert.Contains("Montu : 1", TextOf("CampaignEpilogueText_1"));
            StringAssert.Contains("Meilleur tireur", TextOf("CampaignEpilogueText_2"));
            StringAssert.Contains("Aucun mort au combat", TextOf("CampaignEpilogueText_3"));
            GameObject.Find("CampaignEpilogueCloseButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(epilogue.IsOpen);
            Assert.AreEqual("CAMPAGNE GAGNÉE", TextOf("FundingReportTitle"));
            ContinueNews();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "MainMenu", "retour au menu principal");
            Assert.IsFalse(CampaignSession.HasCampaign);
        }

        private static string TextOf(string objectName)
        {
            GameObject found = GameObject.Find(objectName);
            Assert.IsNotNull(found, "objet absent ou caché : " + objectName);
            return found.GetComponent<Text>().text;
        }
    }
}
