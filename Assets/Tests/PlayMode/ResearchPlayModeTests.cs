using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Recherche et entraînement (étape 46) dans les vraies scènes : fenêtre de la base, puis mission à six soldats.</summary>
    public sealed class ResearchPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Base_StartsAResearch_FromTheWindow()
        {
            CampaignSession.End();
            yield return SceneManager.LoadSceneAsync("Base", LoadSceneMode.Single);
            yield return null;
            CampaignState state = CampaignSession.Current;
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Generator, 1, 0, 1));
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Laboratory, 1, 1, 1));
            state.naquadah = 10;
            var window = Object.FindAnyObjectByType<TechnologyHud>();
            Assert.IsFalse(window.IsOpen);
            GameObject.Find("TechnologyButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(window.IsOpen);
            Assert.IsTrue(Object.FindAnyObjectByType<BaseClock>().IsPaused);
            StringAssert.Contains("Naquadah : 10", GameObject.Find("TechnologyInfo").GetComponent<Text>().text);

            long budget = state.budget;
            var start = GameObject.Find("TechnologyStartButton").GetComponent<Button>();
            Assert.IsTrue(start.interactable);
            start.onClick.Invoke();
            Assert.AreEqual("Research_Naquadah", state.activeResearch);
            Assert.AreEqual(budget - 20000, state.budget);
            Assert.AreEqual(6, state.naquadah);
            Assert.IsFalse(start.interactable, "déjà en cours");
            StringAssert.Contains("Recherche : Étude du naquadah", GameObject.Find("ProjectsLabel").GetComponent<Text>().text);

            window.ShowTab(ResearchBranch.Training);
            Assert.IsFalse(start.interactable, "pas de centre d'entraînement");
            window.Close();
            Assert.IsFalse(window.IsOpen);

            // Équipe de 6 : la fenêtre de préparation a six emplacements, qui tiennent dans la largeur.
            state.bonuses.squadSize = 2;
            Object.FindAnyObjectByType<SquadPreparationHud>().Open();
            Assert.AreEqual(6, state.squadSlots.Count);
            var last = (RectTransform)GameObject.Find("SquadSlot6").transform;
            Assert.LessOrEqual(last.anchoredPosition.x + last.sizeDelta.x, ((RectTransform)last.parent).rect.width);
        }

        [UnityTest]
        public IEnumerator Mission_WithSixSoldiers_GivesThemTheResearchEffects()
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1 };
            string[] classes = { "Class_Soldat", "Class_Scientifique", "Class_Jaffa", "Class_Archeologue", "Class_Soldat", "Class_Scientifique" };
            var ids = new List<int>();
            for (int i = 0; i < classes.Length; i++)
            {
                state.soldiers.Add(new SoldierRecord { id = i + 1, name = "Essai " + (i + 1), classId = classes[i] });
                ids.Add(i + 1);
            }
            state.nextSoldierId = classes.Length + 1;
            state.research.Add(new ResearchProgress { id = "Research_TriniumAmmo", completed = true });
            state.research.Add(new ResearchProgress { id = "Training_Endurance" }); // payé, pas terminé : aucun effet
            CampaignSession.Begin(state);
            CampaignSession.BeginMission(ids, "G3X-219", MissionScene, MissionPlanner.CreatePlan(null, false, 4270, MissionType.Elimination));
            yield return StartMission(MissionType.Elimination, 4270);

            List<Unit> squad = SquadUnits();
            Assert.AreEqual(6, squad.Count);
            var cells = new HashSet<GridPosition>();
            foreach (Unit unit in squad)
            {
                Assert.IsTrue(unit.IsPlacedOnGrid, unit.DisplayName);
                Assert.IsTrue(cells.Add(unit.GridPosition), "deux soldats sur la même case");
                Assert.IsTrue(extraction.IsInArrivalZone(unit), unit.DisplayName);
                Assert.AreEqual(1, UnitPerks.Get(unit, PerkType.Damage), unit.DisplayName);
                Assert.AreEqual(0, UnitPerks.Get(unit, PerkType.Health), unit.DisplayName);
            }
        }
    }
}
