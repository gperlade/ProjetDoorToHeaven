using DoorToHeaven.Combat;
using NUnit.Framework;

namespace DoorToHeaven.Tests
{
    /// <summary>Prévision des dégâts (étape 131) : bornes et phrases du panneau de visée. Les calculs sont comparés aux vrais dégâts en mode Play.</summary>
    public sealed class DamageForecastTests
    {
        [Test]
        public void TheForecast_NeverGoesBeyondTheHealth()
        {
            var forecast = new DamageForecast(3, 9, 5);
            Assert.AreEqual(3, forecast.Min);
            Assert.AreEqual(5, forecast.Max);
            Assert.IsTrue(forecast.MayKill);
            Assert.IsFalse(forecast.Kills);
            Assert.IsTrue(new DamageForecast(6, 6, 5).Kills);
            Assert.IsFalse(default(DamageForecast).Kills || default(DamageForecast).MayKill, "rien de prévu");
            Assert.IsFalse(DamageForecast.ForShot(null).MayKill);
        }

        [Test]
        public void TheSentence_OnlySaysWhatTheDamageDoesNot()
        {
            Assert.IsEmpty(new DamageForecast(3, 5, 9).FormatShot(3, 5), "tout passe, sans suffire : rien à ajouter");
            StringAssert.Contains("−1 à −3 PV", new DamageForecast(1, 3, 9).FormatShot(3, 5));
            StringAssert.Contains("−2 PV", new DamageForecast(2, 2, 9).FormatShot(4, 4));
            StringAssert.Contains("MORTEL", new DamageForecast(3, 5, 3).FormatShot(3, 5));
            StringAssert.Contains("peut suffire", new DamageForecast(3, 5, 4).FormatShot(3, 5));
            StringAssert.Contains("sauf critique", new DamageForecast(0, 0, 4).FormatShot(3, 5, true));
            StringAssert.Contains("arrêtés par la protection", new DamageForecast(0, 0, 4).FormatShot(3, 5));
            Assert.AreEqual("éliminé", new DamageForecast(4, 4, 4).FormatLoss());
            Assert.AreEqual("à terre", new DamageForecast(4, 4, 4).FormatLoss(true));
        }
    }
}
