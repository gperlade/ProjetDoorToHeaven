using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Core;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Bilan du tour ennemi en mode Play (étape 172) : la ligne apparaît quand on reprend la main, puis s'efface.</summary>
    public sealed class EnemyTurnRecapPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheRecap_TellsTheLosses_ThenFades()
        {
            yield return StartMission(MissionType.Recovery, 4244);
            RemoveEnemies(1);
            var announcer = Object.FindAnyObjectByType<EnemyActionAnnouncer>();
            announcer.RecapDuration = 1f;
            GameObject panel = announcer.transform.Find("EnemyActionPanel").gameObject;
            Text label = panel.GetComponentInChildren<Text>(true);
            yield return EndTurn();
            StringAssert.DoesNotContain("TOUR ENNEMI", label.text, "tour calme : rien à dire");

            // Les blessures arrivent pendant le tour ennemi, comme celles d'un tir.
            List<Unit> squad = SquadUnits();
            void Hurt(TurnPhase phase)
            {
                if (phase == TurnPhase.Enemy)
                {
                    squad[0].GetComponent<Health>().TakeDamage(2);
                    Down(squad[1]);
                }
            }
            turns.PhaseChanged += Hurt;
            yield return EndTurn();
            turns.PhaseChanged -= Hurt;
            Assert.IsTrue(panel.activeSelf);
            Assert.AreEqual($"TOUR ENNEMI : {squad[1].DisplayName} à terre, {squad[0].DisplayName} −2 PV", label.text);
            Canvas.ForceUpdateCanvases();
            var defects = new List<string>();
            TextFitChecker.Collect("BILAN DU TOUR", defects);
            Assert.IsEmpty(defects, string.Join("\n", defects));
            yield return WaitUntil(() => !panel.activeSelf, "la ligne ne s'efface pas");
        }
    }
}
