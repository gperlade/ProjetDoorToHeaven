using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Murs qui s'abaissent quand ils gênent la vue (étape 78) : géométrie seule.</summary>
    public sealed class WallCutTests
    {
        // Caméra du jeu : 16 m derrière le point visé, inclinée d'environ 50 degrés, vers le nord.
        private static readonly Vector3 Camera = new Vector3(5f, 12f, -10f);

        [Test]
        public void OpenBuilding_LowersOnlyTheWallsBetweenTheCameraAndTheRooms()
        {
            Assert.IsTrue(WallCutRules.FacesCamera(Camera, new Vector3(5f, 0f, 2f), Vector3.back, false), "façade sud, face à la caméra");
            Assert.IsFalse(WallCutRules.FacesCamera(Camera, new Vector3(5f, 0f, 8f), Vector3.forward, false), "mur du fond");
            Assert.IsFalse(WallCutRules.FacesCamera(Camera, new Vector3(8f, 0f, 5f), Vector3.right, false), "mur de côté");
            Assert.IsTrue(WallCutRules.FacesCamera(Camera, new Vector3(5f, 0f, 5f), Vector3.forward, true), "cloison : elle cache toujours une pièce");
            Assert.IsFalse(WallCutRules.FacesCamera(Camera, new Vector3(5f, 0f, 5f), Vector3.right, true), "cloison vue de profil");
        }

        [Test]
        public void Wall_BlocksWhatStandsRightBehindIt()
        {
            var wall = new Vector3(5f, 0f, 2f);
            Assert.IsTrue(WallCutRules.Blocks(Camera, new Vector3(5f, 0.2f, 3.5f), wall, Vector3.forward, 3f, WallCutRules.CutMargin), "une case et demie derrière");
            Assert.IsFalse(WallCutRules.Blocks(Camera, new Vector3(5f, 0.2f, 0.5f), wall, Vector3.forward, 3f, WallCutRules.CutMargin), "devant le mur");
            Assert.IsFalse(WallCutRules.Blocks(Camera, new Vector3(5f, 0.2f, 9f), wall, Vector3.forward, 3f, WallCutRules.CutMargin), "loin derrière : on voit par-dessus");
            Assert.IsFalse(WallCutRules.Blocks(Camera, new Vector3(9f, 0.2f, 3.5f), wall, Vector3.forward, 3f, WallCutRules.CutMargin), "loin sur le côté");
            var near = new Vector3(6.6f, 0.2f, 3.5f);
            Assert.IsFalse(WallCutRules.Blocks(Camera, near, wall, Vector3.forward, 3f, WallCutRules.CutMargin));
            Assert.IsTrue(WallCutRules.Blocks(Camera, near, wall, Vector3.forward, 3f, WallCutRules.RestoreMargin), "déjà abaissé, il revient un peu plus tard");
        }

        [Test]
        public void Building_HidesWhatIsInsideOrBehind_NotWhatIsOnTheRoof()
        {
            var building = new Bounds();
            building.SetMinMax(new Vector3(3f, 0f, 2f), new Vector3(8f, 3f, 6f));
            Assert.IsTrue(WallCutRules.BuildingBlocks(Camera, new Vector3(5f, 0.9f, 4f), building), "à l'intérieur");
            Assert.IsTrue(WallCutRules.BuildingBlocks(Camera, new Vector3(5f, 0.9f, 6.6f), building), "juste derrière");
            Assert.IsFalse(WallCutRules.BuildingBlocks(Camera, new Vector3(5f, 0.9f, 1f), building), "devant");
            Assert.IsFalse(WallCutRules.BuildingBlocks(Camera, new Vector3(5f, 3.9f, 4f), building), "sur le toit");
            Assert.IsFalse(WallCutRules.BuildingBlocks(Camera, new Vector3(5f, 0.9f, 20f), building), "loin derrière");
        }
    }
}
