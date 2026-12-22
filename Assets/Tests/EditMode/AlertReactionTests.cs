using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.UI;
using NUnit.Framework;

namespace DoorToHeaven.Tests
{
    /// <summary>Déplacement gratuit des gardes quand leur groupe passe en alerte (GameDesign, « Réaction à l'alerte »).</summary>
    public sealed class AlertReactionTests
    {
        private static CellOption Cell(int x, int threats, int uncovered, bool fullAll, bool coveredTowardNearest)
        {
            return new CellOption(new GridPosition(x, 0), 1, threats, uncovered, fullAll, 50, 10f, coveredTowardNearest);
        }

        [Test]
        public void AlertMove_GoesToBestProtectedCell()
        {
            CellOption here = Cell(0, 2, 2, false, false);
            var options = new List<CellOption>
            {
                Cell(1, 2, 1, false, false),  // moins exposée
                Cell(2, 2, 0, false, true),   // couverte face à tous et vers le soldat connu le plus proche
                Cell(3, 2, 0, true, true),    // en plus : couverture complète face à tous
                Cell(4, 1, 1, false, true)
            };
            Assert.AreEqual(2, EnemyDecisionMaker.ChooseAlertCoverCell(options, here));
        }

        [Test]
        public void AlertMove_WithoutRealCover_StillTakesMostProtectedCell()
        {
            // Réponse 5b : même sans vraie couverture, il va sur la case la plus protégée possible.
            CellOption here = Cell(0, 3, 3, false, false);
            var options = new List<CellOption> { Cell(1, 3, 3, false, false), Cell(2, 3, 2, false, false) };
            Assert.AreEqual(1, EnemyDecisionMaker.ChooseAlertCoverCell(options, here));
        }

        [Test]
        public void AlertMove_StaysWhenAlreadyBestProtected()
        {
            CellOption here = Cell(0, 1, 0, true, true);
            var options = new List<CellOption> { Cell(1, 1, 0, true, true), Cell(2, 0, 0, false, false) };
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseAlertCoverCell(options, here), "Aucune case strictement mieux protégée.");
            Assert.AreEqual(-1, EnemyDecisionMaker.ChooseAlertCoverCell(new List<CellOption>(), here));
        }

        [Test]
        public void AlertMove_OnlyDuringPlayerTurn_AndAnnouncement()
        {
            Assert.IsTrue(EnemyAlertReaction.GrantsAlertMove(TurnPhase.Player));
            Assert.IsFalse(EnemyAlertReaction.GrantsAlertMove(TurnPhase.Enemy), "Pendant le tour ennemi : le groupe joue à son tour.");
            Assert.IsFalse(EnemyAlertReaction.GrantsAlertMove(TurnPhase.Deployment));
            Assert.IsFalse(EnemyAlertReaction.GrantsAlertMove(TurnPhase.MissionOver));
            Assert.AreEqual("ENNEMIS REPÉRÉS", EnemyActionAnnouncer.AlertReactionText);
            var behavior = UnityEngine.ScriptableObject.CreateInstance<EnemyBehaviorData>();
            Assert.AreEqual(4, behavior.AlertMoveCells, "4 cases au plus.");
            UnityEngine.Object.DestroyImmediate(behavior);
        }
    }
}
