using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Feuillages (étape 73) : lesquels cachent ce que le joueur regarde.</summary>
    public sealed class CanopyTests
    {
        private static readonly Vector3 Center = new Vector3(10f, 3.6f, 10f);
        private static readonly Vector3 Extents = new Vector3(0.9f, 1.1f, 0.9f);

        [Test]
        public void Canopy_BetweenTheCameraAndTheSoldier_Blocks()
        {
            var soldier = new Vector3(10f, 0.9f, 12f);
            Vector3 behind = soldier + (Center - soldier) * 4f;
            Assert.IsTrue(CanopyRules.Blocks(behind, soldier, Center, Extents, 1f));
            Assert.IsTrue(CanopyRules.Blocks(soldier + Vector3.up * 20f + (Center - soldier) * 4f, new Vector3(10f, 0.9f, 10f), Center, Extents, 1f),
                "un soldat au pied de l'arbre, vu presque d'en haut");
        }

        [Test]
        public void Canopy_BesideOrBehind_DoesNotBlock()
        {
            var soldier = new Vector3(10f, 0.9f, 12f);
            Vector3 toCanopy = Center - soldier;
            Assert.IsFalse(CanopyRules.Blocks(soldier - toCanopy * 4f + Vector3.up * 25f, soldier, Center, Extents, 1f), "l'arbre est derrière le soldat");
            Assert.IsFalse(CanopyRules.Blocks(soldier + toCanopy * 4f, soldier + Vector3.right * 6f, Center, Extents, 1f), "le regard passe à côté");
            Assert.IsFalse(CanopyRules.Blocks(soldier + toCanopy * 0.3f, soldier, Center, Extents, 1f), "la caméra est entre l'arbre et le soldat");
        }

        [Test]
        public void Canopy_ComesBackLaterThanItLeft()
        {
            // Le regard passe à 1,2 demi-largeur du centre : pas assez près pour effacer, trop près pour faire revenir.
            Vector3 focus = Center + new Vector3(Extents.x * 1.2f, 0f, 5f);
            Vector3 camera = Center + new Vector3(Extents.x * 1.2f, 0f, -20f);
            Assert.IsFalse(CanopyRules.Blocks(camera, focus, Center, Extents, CanopyRules.HideMargin));
            Assert.IsTrue(CanopyRules.Blocks(camera, focus, Center, Extents, CanopyRules.ShowMargin));
        }

        [Test]
        public void Canopy_HandlesDegenerateInput()
        {
            Assert.IsTrue(CanopyRules.Blocks(Center, Center, Center, Extents, 1f), "caméra dans le feuillage");
            Assert.IsFalse(CanopyRules.Blocks(Vector3.zero, Vector3.zero, Center, Extents, 1f));
            Assert.IsFalse(CanopyRules.Blocks(Vector3.zero, Vector3.right, Center, Vector3.zero, 1f), "feuillage sans taille");
        }

        [Test]
        public void OnlyBigCanopies_AreWatched()
        {
            Assert.IsTrue(CanopyRules.IsBigEnough(Extents));
            Assert.IsFalse(CanopyRules.IsBigEnough(new Vector3(0.54f, 0.8f, 0.19f)), "les bras d'un cactus");
        }
    }
}
