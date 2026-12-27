using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Vortex instable (étape 142) : cases touchées, textes, fait d'armes.</summary>
    public sealed class VortexTests
    {
        [TestCase(CardinalDirection.North, 0, 1)]
        [TestCase(CardinalDirection.East, 1, 0)]
        [TestCase(CardinalDirection.South, 0, -1)]
        [TestCase(CardinalDirection.West, -1, 0)]
        public void TheVortex_SweepsThreeByThreeCells_InFrontOfTheGate(CardinalDirection facing, int dx, int dz)
        {
            var gate = new Vector2Int(10, 20);
            List<Vector2Int> cells = VortexRules.GetCells(gate, facing);
            Assert.AreEqual(9, cells.Distinct().Count());
            foreach (Vector2Int cell in cells)
            {
                Vector2Int offset = cell - gate;
                Assert.That(offset.x * dx + offset.y * dz, Is.InRange(1, 3), "devant");
                Assert.That(Mathf.Abs(offset.x * dz + offset.y * dx), Is.LessThanOrEqualTo(1), "au milieu");
            }
            Assert.AreEqual(gate + new Vector2Int(dx, dz) * 2, cells[cells.Count / 2], "le texte se place au centre");
        }

        [Test]
        public void EveryGeneratedMap_HasFreeCells_AwayFromTheVortex()
        {
            MapLayout layout = BaseMapPlanner.Generate(4243, 4);
            List<Vector2Int> cells = VortexRules.GetCells(layout.GateCell, layout.GateFacing);
            CollectionAssert.DoesNotContain(cells, BaseMapPlanner.GetArrivalCell(layout), "les assaillants arrivent plus loin");
        }

        [Test]
        public void TheLabel_SaysWhoIsInDanger()
        {
            Assert.AreEqual("VORTEX À L'OUVERTURE", GateVortexView.FormatLabel(false, "", 0));
            Assert.AreEqual("LE VORTEX EMPORTERA\n1 ennemi", GateVortexView.FormatLabel(false, "", 1));
            Assert.AreEqual("LE VORTEX EMPORTERA\n2 ennemis", GateVortexView.FormatLabel(false, "", 2));
            Assert.AreEqual("DÉGAGEZ LA PORTE\nBravo est devant le vortex", GateVortexView.FormatLabel(false, "Bravo", 1));
            Assert.AreEqual("VORTEX AU PROCHAIN TOUR", GateVortexView.FormatLabel(true, "", 1));
            StringAssert.Contains("Bravo sera emporté", GateVortexView.FormatLabel(true, "Bravo", 0));
            StringAssert.Contains("BRAVO : VORTEX !", TurnFlowHud.FormatWarning("Bravo", true));
            StringAssert.Contains("BRAVO N'A PAS JOUÉ", TurnFlowHud.FormatWarning("Bravo"));
        }

        [Test]
        public void TheFeat_IsWorthOnePoint()
        {
            Assert.AreEqual(1, FeatRules.Count(TacticalFeat.Vortex));
            Assert.AreEqual("Par le vortex", FeatRules.FormatList(TacticalFeat.Vortex));
        }
    }
}
