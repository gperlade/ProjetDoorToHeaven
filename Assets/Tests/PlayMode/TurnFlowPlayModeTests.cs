using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Confort en combat (étape 104), en mode Play : soldat suivant, avertissement et fin de tour automatique.</summary>
    public sealed class TurnFlowPlayModeTests : MissionPlayModeTestBase
    {
        private List<Unit> squad;
        private TurnFlowHud flow;

        private IEnumerator Begin(GameOptions options)
        {
            options.showTips = false;
            GameOptionsStore.UseForTests(options);
            yield return StartMission(MissionType.Elimination, 4242);
            RemoveEnemies(1);
            squad = SquadUnits();
            flow = Object.FindAnyObjectByType<TurnFlowHud>();
            Assert.IsNotNull(flow);
            foreach (Unit soldier in squad)
            {
                soldier.GetComponent<UnitActionPoints>().Refill();
            }
            selection.Select(squad[0]);
            yield return null;
        }

        private static void Exhaust(Unit soldier) => soldier.GetComponent<UnitActionPoints>().SpendAll();

        private static IEnumerator Real(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheNextReadySoldier_IsSelected_ButAnExhaustedOneCanBeLookedAt()
        {
            yield return Begin(new GameOptions { autoNextSoldier = true });
            Assert.Greater(squad.Count, 2);
            Exhaust(squad[1]);
            Exhaust(squad[0]);
            yield return WaitUntil(() => selection.SelectedUnit != squad[0], "la sélection n'est pas passée au suivant");
            Assert.AreSame(squad[2], selection.SelectedUnit, "le deuxième n'a plus de point : il est sauté");

            selection.Select(squad[0]);
            yield return Real(TurnFlowHud.NextSoldierDelay + 0.4f);
            Assert.AreSame(squad[0], selection.SelectedUnit, "choisi exprès : il reste sélectionné");
            selection.SelectNextReady();
            Assert.AreSame(squad[2], selection.SelectedUnit);
        }

        [UnityTest]
        public IEnumerator EndTurn_WarnsOnce_WhenASoldierDidNothing()
        {
            yield return Begin(new GameOptions { autoNextSoldier = false });
            Button button = GameObject.Find("EndTurnButton").GetComponent<Button>();
            var text = button.GetComponentInChildren<Text>();
            Assert.IsFalse(flow.RequestEndTurn());
            yield return null;
            StringAssert.Contains(squad[0].DisplayName.ToUpperInvariant() + " N'A PAS JOUÉ", text.text);
            Assert.IsTrue(turns.IsPlayerTurn);

            // Celui qui était signalé joue : le bouton nomme le suivant, puis redevient ordinaire.
            foreach (Unit soldier in squad)
            {
                StringAssert.Contains(soldier.DisplayName.ToUpperInvariant(), text.text);
                Exhaust(soldier);
                yield return null;
            }
            StringAssert.StartsWith("FIN DE TOUR", text.text);
            Assert.IsTrue(flow.RequestEndTurn(), "tous ont joué : aucun avertissement");
            yield return WaitUntil(() => turns.IsPlayerTurn, "le tour suivant n'a pas commencé");

            Assert.IsFalse(flow.RequestEndTurn());
            Assert.IsTrue(flow.RequestEndTurn(), "le second appui termine le tour");
        }

        [UnityTest]
        public IEnumerator TheTurn_CanEndByItself()
        {
            yield return Begin(new GameOptions { autoEndTurn = true, warnIdleSoldier = true });
            int turn = turns.TurnNumber;
            yield return Real(TurnFlowHud.AutoEndDelay + 0.3f);
            Assert.AreEqual(turn, turns.TurnNumber, "il reste des points");
            for (int i = squad.Count - 1; i >= 0; i--)
            {
                selection.Select(squad[i]);
                Exhaust(squad[i]);
                yield return null;
            }
            yield return WaitUntil(() => turns.TurnNumber == turn + 1, "le tour ne s'est pas terminé seul");
        }
    }
}
