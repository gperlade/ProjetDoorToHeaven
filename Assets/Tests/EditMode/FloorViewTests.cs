using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Toit ou intérieur d'un bâtiment survolé, et clic sur une échelle (étape 77).</summary>
    public sealed class FloorViewTests
    {
        [TestCase(FloorPlace.Outside, true, 3, 9, true, TestName = "Près de l'échelle : le toit")]
        [TestCase(FloorPlace.Outside, true, 9, 3, false, TestName = "Près de la porte : l'intérieur")]
        [TestCase(FloorPlace.Outside, true, 5, -1, true, TestName = "Seul le toit est accessible")]
        [TestCase(FloorPlace.Outside, true, -1, 5, false, TestName = "Seul l'intérieur est accessible")]
        [TestCase(FloorPlace.Outside, true, -1, -1, false, TestName = "Rien d'accessible : l'intérieur, comme avant")]
        [TestCase(FloorPlace.Outside, false, 3, 9, false, TestName = "Souris sur un mur ou une porte : l'intérieur")]
        [TestCase(FloorPlace.OnRoof, true, 1, -1, true, TestName = "Soldat déjà sur le toit")]
        [TestCase(FloorPlace.Inside, true, 2, 0, false, TestName = "Soldat déjà à l'intérieur")]
        public void ShowsRoof_PicksTheNearestFloor(FloorPlace selected, bool pointsAtRoof, int roof, int interior, bool expected)
        {
            Assert.AreEqual(expected, FloorViewRules.ShowsRoof(false, pointsAtRoof, selected, roof, interior));
            Assert.IsTrue(FloorViewRules.ShowsRoof(true, pointsAtRoof, selected, roof, interior), "par l'échelle : toujours le toit");
        }

        [Test]
        public void Hint_NamesTheFloor_AndHowToSeeTheOther()
        {
            Assert.AreEqual(FloorHintHud.RoofText, FloorHintHud.GetText(false, false));
            Assert.AreEqual(FloorHintHud.InteriorText, FloorHintHud.GetText(true, false));
            Assert.AreEqual("TOIT", FloorHintHud.GetText(false, true), "Alt gauche déjà enfoncé");
        }

        [Test]
        public void DistanceToSegment_FindsTheClosestPoint()
        {
            Vector3 foot = Vector3.zero, top = new Vector3(0f, 4f, 0f);
            // De face, à mi-hauteur, 30 cm à côté.
            float gap = GridLadder.DistanceToSegment(new Ray(new Vector3(0.3f, 2f, -5f), Vector3.forward), foot, top, out float along);
            Assert.AreEqual(0.3f, gap, 0.001f);
            Assert.AreEqual(5f, along, 0.001f);
            // Au-dessus du sommet : la distance se mesure au bout de l'échelle.
            gap = GridLadder.DistanceToSegment(new Ray(new Vector3(0f, 6f, -5f), Vector3.forward), foot, top, out along);
            Assert.AreEqual(2f, gap, 0.001f);
            // Derrière la caméra : jamais plus près que la caméra elle-même.
            gap = GridLadder.DistanceToSegment(new Ray(new Vector3(0f, 2f, 5f), Vector3.forward), foot, top, out along);
            Assert.AreEqual(0f, along, 0.001f);
            Assert.AreEqual(5f, gap, 0.001f);
        }
    }
}
