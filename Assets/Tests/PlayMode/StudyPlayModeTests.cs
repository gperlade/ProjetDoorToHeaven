using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests.PlayMode
{
    /// <summary>Mission d'exploration en mode Play (étape 125) : trois dalles à déchiffrer, deux suffisent pour rentrer.</summary>
    public sealed class StudyPlayModeTests : MissionPlayModeTestBase
    {
        private Unit archaeologist;
        private Unit soldier;

        private void FindReaders()
        {
            archaeologist = soldier = null;
            foreach (Unit unit in SquadUnits())
            {
                if (UnitClass.CanDecipher(unit))
                {
                    archaeologist = unit;
                }
                else if (soldier == null)
                {
                    soldier = unit;
                }
            }
            Assert.IsNotNull(archaeologist, "un Archéologue dans l'escouade");
            Assert.IsNotNull(soldier);
            // Les ennemis tirent pendant leur tour : personne ne doit tomber, quel que soit le tirage.
            foreach (Unit unit in SquadUnits())
            {
                unit.GetComponent<Health>().SetMaxHealth(100);
            }
        }

        [UnityTest]
        public IEnumerator TwoSlabsAreRead_ThenTheSquadGoesHome()
        {
            yield return StartMission(MissionType.Study, 4243);
            var study = (StudyObjective)builder.Objective;
            Assert.AreEqual(StudyRules.SlabCount, study.Total);
            Assert.IsNull(builder.Caches, "pas de cache en exploration");
            FindReaders();
            for (int i = 0; i < study.Total; i++)
            {
                Assert.IsTrue(grid.GetCell(study.GetCell(i)).IsWalkable, "on marche sur les dalles");
            }
            var labels = Object.FindAnyObjectByType<SlabLabels>();
            Assert.IsNotNull(labels);
            Assert.AreEqual("DALLE\n▼", labels.Labels[0].text);

            // L'Archéologue : une seule action.
            PlaceNextTo(archaeologist, study.GetCell(0));
            selection.Select(archaeologist);
            Assert.AreEqual("DÉCHIFFRER LA DALLE", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(study.IsRead(0));
            Assert.AreEqual(1, archaeologist.GetComponent<UnitActionPoints>().Current);
            Assert.IsFalse(study.ShouldLeave);
            Assert.IsFalse(labels.Labels[0].enabled, "dalle lue : plus de repère");
            Assert.AreEqual(study.GetCell(1), study.Cell, "la dalle suivante");

            // Un autre soldat : deux actions.
            PlaceNextTo(soldier, study.GetCell(1));
            selection.Select(soldier);
            Assert.AreEqual("ÉTUDIER LA DALLE (1/2)", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsFalse(study.IsRead(1));
            Assert.AreEqual("DALLE 1/2\n▼", labels.Labels[1].text);
            Assert.AreEqual("DÉCHIFFRER LA DALLE", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreEqual(2, study.Read);
            Assert.IsTrue(study.ShouldLeave);
            Assert.IsTrue(mission.IsObjectiveDone);
            Assert.AreEqual(MissionOutcome.InProgress, mission.Outcome, "il faut encore rentrer");
            Assert.AreEqual(2, study.GetFinalRead(false));
            Assert.AreEqual(3, study.GetFinalRead(true), "zone sécurisée : tout est lu");

            yield return EndTurn();
            yield return OpenGate(soldier);
            foreach (Unit unit in SquadUnits())
            {
                if (!unit.IsEvacuated && !unit.IsEliminated)
                {
                    yield return LeaveThroughGate(unit);
                }
            }
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            Assert.AreEqual(MissionEndReason.ObjectiveDone, mission.EndReason);
        }

        [UnityTest]
        public IEnumerator InCampaign_TheReadSlabs_SurviveASave_AndArePaid()
        {
            CampaignState state = BeginCampaign(MissionType.Study, 4243);
            yield return StartMission(MissionType.Study, 4243);
            var study = (StudyObjective)builder.Objective;
            Unit reader = SquadUnits()[0];
            bool expert = UnitClass.CanDecipher(reader);
            PlaceNextTo(reader, study.GetCell(1));
            selection.Select(reader);
            Assert.IsTrue(interact.TryInteract());
            if (!expert)
            {
                Assert.IsTrue(interact.TryInteract());
            }
            Assert.IsTrue(study.IsRead(1), "dans l'ordre que l'on veut");
            var saved = new ObjectiveSnapshot();
            study.Capture(saved);
            CollectionAssert.AreEqual(new List<int> { 0, StudyRules.WorkPerSlab, 0 }, JsonUtility.FromJson<ObjectiveSnapshot>(JsonUtility.ToJson(saved)).slabs);

            // La même mission, relancée puis remise dans l'état sauvegardé.
            saved.slabs[0] = 1;
            study.RestoreState(saved, _ => null);
            Assert.AreEqual("DALLE 1/2", study.GetMarker(0));
            Assert.AreEqual(1, study.Read);

            long budget = state.budget;
            foreach (Unit enemy in Enemies())
            {
                Down(enemy);
            }
            yield return WaitUntil(() => mission.Outcome != MissionOutcome.InProgress, "fin de la mission");
            Assert.AreEqual(MissionOutcome.Victory, mission.Outcome);
            yield return WaitUntil(() => state.missionReportPending, "le bilan n'est pas arrivé");
            Assert.AreEqual(3, state.lastMission.slabsRead, "zone sécurisée : toutes les dalles");
            Assert.AreEqual(3 * new StudySettings().moneyPerSlab, state.lastMission.rewardMoney);
            Assert.Greater(state.budget, budget);
            Assert.Greater(state.studyPoints, 0);
        }
    }
}
