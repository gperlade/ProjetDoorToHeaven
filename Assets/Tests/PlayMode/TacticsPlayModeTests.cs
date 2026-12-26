using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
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
    /// <summary>Points de tactique en mode Play (étape 114) : faits d'armes en mission, sauvegarde, fiche du soldat.</summary>
    public sealed class TacticsPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Feats_CountOnce_AndAreSaved()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 6114);
            yield return StartMission(MissionType.Elimination, 6114);
            var earned = new List<TacticalFeat>();
            System.Action<Unit, TacticalFeat> listen = (_, feats) => earned.Add(feats);
            TacticalFeats.Earned += listen;
            try
            {
                Unit shooter = SquadUnits()[0];
                List<GridPosition> lane = FindOpenLane(6);
                Assert.IsTrue(shooter.PlaceAt(lane[0]));
                Unit first = LastEnemy();
                Assert.IsTrue(first.PlaceAt(lane[4]));
                Object.FindAnyObjectByType<DoorToHeaven.Vision.SquadVision>().Refresh();
                Shoot(shooter, first);
                Assert.IsTrue(first.IsEliminated);
                Assert.AreEqual(1, earned.Count);
                Assert.IsTrue(FeatRules.Has(earned[0], TacticalFeat.Ambush), "personne n'était alerté");
                Assert.AreEqual(earned[0], TacticalFeats.Active.Done);

                // Au contact, deux fois : un seul point.
                foreach (Unit victim in new[] { LastEnemy(), LastEnemy() })
                {
                    Unit target = victim.IsEliminated ? LastEnemy() : victim;
                    PlaceNextTo(shooter, target.GridPosition);
                    target.GetComponent<Health>().TakeDamage(target.GetComponent<Health>().Current - 1);
                    for (int i = 0; i < 10 && !target.IsEliminated; i++)
                    {
                        Object.FindAnyObjectByType<MeleeController>().Strike(shooter, target); // son armure peut encaisser le premier coup
                    }
                    Assert.IsTrue(target.IsEliminated);
                }
                Assert.AreEqual(2, earned.Count);
                Assert.AreEqual(TacticalFeat.Melee, earned[1]);
            }
            finally
            {
                TacticalFeats.Earned -= listen;
            }
            yield return null;
            TacticalFeat done = TacticalFeats.Active.Done;
            yield return EndTurn();
            MissionSnapshot saved = Object.FindAnyObjectByType<MissionRecorder>().Record();
            Assert.AreEqual(TacticalFeats.Active.Done, saved.feats);
            Assert.IsTrue(FeatRules.Has(saved.feats, done));

            RemoveEnemies(1);
            Down(LastEnemy());
            yield return WaitUntil(() => state.lastMission != null && state.lastMission.turns > 0, "pas de rapport");
            Assert.GreaterOrEqual(state.tacticsPoints, 2);
            StringAssert.Contains("Embuscade", CampaignTactics.FormatReport(state.lastMission));
        }

        [UnityTest]
        public IEnumerator TheSheet_TeachesASkillLeftAside()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            var hud = Object.FindAnyObjectByType<SoldierSheetHud>();
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            SoldierRecord soldier = state.soldiers.Find(record => record.classId == "Class_Soldat");
            soldier.rank = 1;
            var options = new List<SkillTreeNode>();
            Assert.IsTrue(CampaignProgression.TryGetChoiceOptions(soldier, settings.ProgressionRules, options));
            string chosen = options[0].id, other = options[1].id;
            CampaignProgression.TryChooseNode(soldier, chosen, settings.ProgressionRules);
            state.facility.rooms.RemoveAll(room => room.type == RoomType.TrainingCenter);
            state.tacticsPoints = 5;

            Object.FindAnyObjectByType<PersonnelHud>().Open();
            hud.Open(soldier.id);
            Text cell = GameObject.Find("Node_" + other).GetComponentInChildren<Text>();
            StringAssert.Contains("À APPRENDRE : 6 PTS", cell.text);
            GameObject.Find("Node_" + other).GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(hud.LearnButton.gameObject.activeInHierarchy);
            Assert.IsFalse(hud.LearnButton.interactable, "pas de centre d'entraînement");
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.TrainingCenter, 2, 3, 1));
            state.tacticsPoints = 9;
            yield return null; // les cases de l'arbre remplacées ne sont détruites qu'à l'image suivante
            GameObject.Find("Node_" + other).GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(hud.LearnButton.interactable);
            hud.LearnButton.onClick.Invoke();
            Assert.AreEqual(3, state.tacticsPoints);
            Assert.IsTrue(CampaignProgression.Knows(soldier, other));
            Assert.IsFalse(hud.LearnButton.gameObject.activeSelf);
            yield return null;
            StringAssert.Contains("ACQUISE", GameObject.Find("Node_" + other).GetComponentInChildren<Text>().text);
        }

        /// <summary>Tire jusqu'à ce que la cible tombe : elle n'a plus qu'un point de vie, et le tireur vise juste.</summary>
        private void Shoot(Unit shooter, Unit target)
        {
            target.GetComponent<Health>().TakeDamage(target.GetComponent<Health>().Current - 1);
            var controller = Object.FindAnyObjectByType<ShotController>();
            for (int i = 0; i < 40 && !target.IsEliminated; i++)
            {
                var prediction = new ShotPrediction();
                prediction.SetShotBonus(100, 0, "Essai");
                prediction.Compute(grid, shooter, shooter.GetComponent<Combatant>(), target);
                Assert.IsTrue(controller.Fire(prediction, false));
            }
        }
    }
}
