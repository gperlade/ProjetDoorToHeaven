using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Compétences passives des classes (GameDesign, « Classes et compétences », livraison 14c).</summary>
    public sealed class PassiveTests
    {
        private GameObject soldierObject;
        private Unit soldier;
        private WeaponData weapon;
        private SoldierClassData classData;
        private PassiveData passive;

        [SetUp]
        public void SetUp()
        {
            weapon = ScriptableObject.CreateInstance<WeaponData>();
            classData = ScriptableObject.CreateInstance<SoldierClassData>();
            passive = ScriptableObject.CreateInstance<PassiveData>();
            soldierObject = new GameObject("Soldier");
            soldier = soldierObject.AddComponent<Unit>();
            soldierObject.AddComponent<Health>();
            soldierObject.AddComponent<Combatant>().Configure(weapon, 70);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(soldierObject);
            Object.DestroyImmediate(weapon);
            Object.DestroyImmediate(classData);
            Object.DestroyImmediate(passive);
        }

        /// <summary>Donne au soldat une classe de 7 points de vie avec le passif demandé.</summary>
        private void GivePassive(PassiveKind kind, float value)
        {
            passive.Configure("Passif", kind, value, "Description");
            classData.Configure("Classe", 7, weapon);
            classData.SetPassive(passive);
            soldierObject.AddComponent<UnitClass>().Configure(classData);
        }

        [Test]
        public void NoPassive_NormalValues()
        {
            Assert.IsNull(PassiveRules.GetPassive(soldier));
            Assert.AreEqual(15, PassiveRules.GetReactionPenalty(soldier, 15));
            Assert.AreEqual(90f, PassiveRules.GetOverwatchConeAngle(soldier, 90f));
            Assert.AreEqual(1, PassiveRules.GetStartingGrenades(soldier, 1));
            Assert.AreEqual(0, PassiveRules.GetRegeneration(soldier));
            Assert.AreEqual(15, PassiveRules.GetReactionPenalty(null, 15), "Sans personnage : valeur normale.");
        }

        [Test]
        public void Discipline_RemovesTheReactionPenalty()
        {
            GivePassive(PassiveKind.Discipline, 0f);

            Assert.AreEqual(0, PassiveRules.GetReactionPenalty(soldier, 15));
            Assert.AreEqual(90f, PassiveRules.GetOverwatchConeAngle(soldier, 90f), "Les autres passifs ne s'appliquent pas.");
        }

        [Test]
        public void Observer_WidensTheOverwatchCone()
        {
            GivePassive(PassiveKind.Observer, 120f);

            Assert.AreEqual(120f, PassiveRules.GetOverwatchConeAngle(soldier, 90f));
            Assert.AreEqual(15, PassiveRules.GetReactionPenalty(soldier, 15));
        }

        [Test]
        public void Gadgets_TwoGrenades()
        {
            UnitGrenades grenades = soldierObject.AddComponent<UnitGrenades>();
            Assert.AreEqual(1, grenades.Remaining, "Sans passif : 1 grenade.");

            GivePassive(PassiveKind.Gadgets, 2f);

            Assert.AreEqual(2, grenades.StartingCount);
            Assert.IsTrue(grenades.TrySpend());
            Assert.AreEqual(1, grenades.Remaining);
            Assert.IsTrue(grenades.TrySpend());
            Assert.IsFalse(grenades.HasGrenade);
        }

        [Test]
        public void Symbiote_HealsOnePointWithoutExceedingTheMaximum()
        {
            GivePassive(PassiveKind.Symbiote, 1f);
            Health health = soldierObject.GetComponent<Health>();

            Assert.AreEqual(0, PassiveEffectsController.ApplyRegeneration(soldier), "Pas blessé : rien.");

            health.TakeDamage(2);
            Assert.AreEqual(1, PassiveEffectsController.ApplyRegeneration(soldier));
            Assert.AreEqual(6, health.Current);
            Assert.AreEqual(1, PassiveEffectsController.ApplyRegeneration(soldier));
            Assert.AreEqual(0, PassiveEffectsController.ApplyRegeneration(soldier), "Au maximum : rien.");
            Assert.AreEqual(7, health.Current);
        }

        [Test]
        public void Symbiote_OtherClassesDoNotRegenerate()
        {
            GivePassive(PassiveKind.Gadgets, 2f);
            soldierObject.GetComponent<Health>().TakeDamage(2);

            Assert.AreEqual(0, PassiveEffectsController.ApplyRegeneration(soldier));
        }

        [Test]
        public void DetailsWindow_Texts()
        {
            Assert.AreEqual("ALPHA — JAFFA", UnitDetailsFormatter.FormatTitle("Alpha", "Jaffa"));
            Assert.AreEqual("ALPHA", UnitDetailsFormatter.FormatTitle("Alpha", null));

            // Le passif est dans la colonne de droite de la fenêtre (section PASSIF), « aucun » pour un soldat sans passif.
            var sheet = new UnitDetailsSheet { UnitName = "Alpha", HasClass = true };
            StringAssert.Contains("PASSIF</b></color>\naucun", UnitDetailsFormatter.FormatRightColumn(sheet));

            passive.Configure("Symbiote", PassiveKind.Symbiote, 1f, "+1 point de vie au début de chaque tour.");
            sheet.Passive = passive;
            string right = UnitDetailsFormatter.FormatRightColumn(sheet);
            StringAssert.Contains("<b>Symbiote</b>", right);
            StringAssert.Contains("+1 point de vie au début de chaque tour.", right);
        }

        [Test]
        public void SuppressionFireSettings_Defaults()
        {
            SuppressionFireSettings settings = SuppressionFireSettings.Default;

            Assert.AreEqual(1.1f, settings.Interval, 0.001f);
            Assert.AreEqual(0.35f, settings.IntervalJitter, 0.001f);
            Assert.AreEqual(0.25f, settings.BoltDuration, 0.001f);
            Assert.AreEqual(0.7f, settings.MissOffset, 0.001f);
            Assert.AreSame(settings, SuppressionFireSettings.OrDefault(null));
        }
    }
}
