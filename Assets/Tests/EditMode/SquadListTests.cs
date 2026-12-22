using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Liste des personnages en haut à gauche (GameDesign, section « Interface »).</summary>
    public sealed class SquadListTests
    {
        private GameObject tileObject;
        private Texture2D texture;
        private Sprite sprite;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(tileObject);
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void Initial_FromName()
        {
            Assert.AreEqual("A", SquadListHud.FormatInitial("Alpha"));
            Assert.AreEqual("B", SquadListHud.FormatInitial("  bravo"));
            Assert.AreEqual("?", SquadListHud.FormatInitial(""));
            Assert.AreEqual("?", SquadListHud.FormatInitial(null));
        }

        [Test]
        public void Tile_PortraitSelectionAndElimination()
        {
            tileObject = new GameObject("Tile", typeof(RectTransform), typeof(Image), typeof(Button));
            var portrait = new GameObject("Portrait", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            portrait.transform.SetParent(tileObject.transform, false);
            var initial = new GameObject("Initial", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            initial.transform.SetParent(tileObject.transform, false);
            Outline outline = tileObject.AddComponent<Outline>();
            var eliminated = new GameObject("Eliminated");
            eliminated.transform.SetParent(tileObject.transform, false);
            eliminated.SetActive(false);
            SquadListTile tile = tileObject.AddComponent<SquadListTile>();
            tile.Configure(portrait, initial, outline, eliminated);

            tile.SetIdentity(null, "Charlie");
            Assert.AreEqual("C", initial.text);
            Assert.IsTrue(initial.enabled, "Sans portrait : l'initiale.");
            Assert.IsFalse(portrait.enabled);

            texture = new Texture2D(4, 4);
            sprite = Sprite.Create(texture, new Rect(0, 0, 4, 4), Vector2.zero);
            tile.SetIdentity(sprite, "Charlie");
            Assert.IsTrue(portrait.enabled, "Avec un portrait : il remplace l'initiale.");
            Assert.IsFalse(initial.enabled);

            tile.SetSelected(true);
            Assert.IsTrue(outline.enabled);
            tile.SetSelected(false);
            Assert.IsFalse(outline.enabled);

            tile.SetEliminated(true);
            Assert.IsTrue(eliminated.activeSelf);
            Assert.IsFalse(tile.Button.interactable, "Un soldat éliminé n'est plus cliquable.");
        }
    }
}
