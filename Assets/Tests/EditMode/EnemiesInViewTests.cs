using System.Collections.Generic;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Ennemis en vue (étape 153) : ordre de la rangée, texte sous l'icône, et place des flèches au bord de l'écran.</summary>
    public sealed class EnemiesInViewTests
    {
        private static readonly Vector2 Screen = new Vector2(1600f, 900f);
        private static readonly Rect Area = Rect.MinMaxRect(150f, 200f, 1550f, 800f);

        private static EnemiesInViewHud.Entry Entry(EnemiesInViewHud.Reach reach, int chance = 0, int distance = 5, bool isFlanked = false)
        {
            return new EnemiesInViewHud.Entry(null, reach, chance, isFlanked, distance);
        }

        [Test]
        public void TheRow_StartsWithTheBestShots_ThenTheNearestOthers()
        {
            var entries = new List<EnemiesInViewHud.Entry>
            {
                Entry(EnemiesInViewHud.Reach.TooFar, 0, 25), Entry(EnemiesInViewHud.Reach.Hidden, 0, 9), Entry(EnemiesInViewHud.Reach.Shootable, 40),
                Entry(EnemiesInViewHud.Reach.Hidden, 0, 4), Entry(EnemiesInViewHud.Reach.Shootable, 85)
            };
            entries.Sort(EnemiesInViewHud.Compare);
            Assert.AreEqual(85, entries[0].HitChance);
            Assert.AreEqual(40, entries[1].HitChance);
            Assert.AreEqual(4, entries[2].Distance);
            Assert.AreEqual(9, entries[3].Distance);
            Assert.AreEqual(EnemiesInViewHud.Reach.TooFar, entries[4].Reach);
        }

        [Test]
        public void EachEnemy_SaysWhatTheSoldierCanDo()
        {
            Assert.AreEqual("65 %", EnemiesInViewHud.Format(Entry(EnemiesInViewHud.Reach.Shootable, 65)));
            StringAssert.StartsWith("<color=#FFD24A>65 %", EnemiesInViewHud.Format(Entry(EnemiesInViewHud.Reach.Shootable, 65, 5, true)), "de flanc : en jaune");
            StringAssert.Contains("caché", EnemiesInViewHud.Format(Entry(EnemiesInViewHud.Reach.Hidden)));
            StringAssert.Contains("loin", EnemiesInViewHud.Format(Entry(EnemiesInViewHud.Reach.TooFar)));
            StringAssert.Contains("65 % de le toucher, à 5 cases", ActionHints.FormatReach(Entry(EnemiesInViewHud.Reach.Shootable, 65)));
            StringAssert.Contains("flanc", ActionHints.FormatReach(Entry(EnemiesInViewHud.Reach.Shootable, 65, 5, true)));
            Assert.AreEqual("Hors de portée, à 25 cases", ActionHints.FormatReach(Entry(EnemiesInViewHud.Reach.TooFar, 0, 25)));
            Assert.AreEqual("Ce soldat ne le voit pas, à 1 case", ActionHints.FormatReach(Entry(EnemiesInViewHud.Reach.Hidden, 0, 1)));
        }

        [Test]
        public void AnArrow_PointsToWhatIsOutOfThePicture()
        {
            Assert.IsFalse(EnemiesInViewHud.TryPlaceAtEdge(new Vector3(800f, 450f, 10f), Screen, Area, out _, out _), "dans l'image : pas de flèche");
            Assert.IsFalse(EnemiesInViewHud.TryPlaceAtEdge(new Vector3(20f, 450f, 10f), Screen, Area, out _, out _), "tout au bord, mais visible");

            Assert.IsTrue(EnemiesInViewHud.TryPlaceAtEdge(new Vector3(-400f, 450f, 10f), Screen, Area, out Vector2 position, out char arrow));
            Assert.AreEqual('◄', arrow);
            Assert.AreEqual(150f, position.x, 0.5f);
            Assert.IsTrue(EnemiesInViewHud.TryPlaceAtEdge(new Vector3(800f, 1300f, 10f), Screen, Area, out position, out arrow));
            Assert.AreEqual('▲', arrow);
            Assert.AreEqual(800f, position.y, 0.5f);
            // Derrière la caméra, la projection est inversée : ce qui paraît à gauche est à droite.
            Assert.IsTrue(EnemiesInViewHud.TryPlaceAtEdge(new Vector3(200f, 450f, -5f), Screen, Area, out position, out arrow));
            Assert.AreEqual('►', arrow);
            Assert.AreEqual(1550f, position.x, 0.5f);
            Assert.IsTrue(EnemiesInViewHud.TryPlaceAtEdge(new Vector3(800f, 450f, -5f), Screen, Area, out position, out arrow), "juste derrière");
            Assert.AreEqual('▼', arrow);

            Assert.AreEqual("◄ A B", EnemiesInViewHud.FormatArrow("A B", '◄'));
            Assert.AreEqual("A ►", EnemiesInViewHud.FormatArrow("A", '►'));
        }
    }
}
