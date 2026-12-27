using DoorToHeaven.UI;
using NUnit.Framework;

namespace DoorToHeaven.Tests
{
    /// <summary>Bilan du tour ennemi (étape 172) : la ligne lue au début de notre tour.</summary>
    public sealed class EnemyTurnRecapTests
    {
        [Test]
        public void ACalmTurn_SaysNothing()
        {
            Assert.IsEmpty(EnemyTurnRecap.Format(null, 0));
            Assert.IsEmpty(EnemyTurnRecap.Format(new string[0], 0));
        }

        [Test]
        public void TheLine_NamesThreeSoldiers_ThenCounts()
        {
            Assert.AreEqual("TOUR ENNEMI : Moreau à terre, Sato −3 PV ; 1 ennemi éliminé", EnemyTurnRecap.Format(new[] { "Moreau à terre", "Sato −3 PV" }, 1));
            Assert.AreEqual("TOUR ENNEMI : A −4 PV, B −3 PV, C −2 PV, 1 autre touché", EnemyTurnRecap.Format(new[] { "A −4 PV", "B −3 PV", "C −2 PV", "D −1 PV" }, 0));
            StringAssert.EndsWith("C, 2 autres touchés", EnemyTurnRecap.Format(new[] { "A", "B", "C", "D", "E" }, 0));
            Assert.AreEqual("TOUR ENNEMI : 2 ennemis éliminés", EnemyTurnRecap.Format(null, 2), "une réaction peut suffire à en parler");
        }
    }
}
