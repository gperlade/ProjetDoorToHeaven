using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Voile de l'Ashrak (étape 118) : l'objet, ses règles, et comment on l'obtient.</summary>
    public sealed class VeilTests
    {
        private static ArmoryCatalog Catalog => AssetDatabase.LoadAssetAtPath<ArmoryCatalog>("Assets/Data/Campaign/ArmoryCatalog.asset");

        [Test]
        public void TheItem_IsInTheCatalog_NotForSale_AndReusable()
        {
            var veil = Catalog.FindItem(new AshrakRules().VeilItemId) as GrenadeData;
            Assert.IsNotNull(veil, "l'objet nommé dans les règles existe");
            Assert.IsTrue(veil.IsWorn && veil.IsReusable && veil.IsDevice);
            Assert.AreEqual(2, veil.DeviceTurns);
            StringAssert.Contains("invisible à plus de 4 cases, 2 tours", veil.FormatStats());
            Assert.AreEqual("VOILE", FieldDeviceRules.GetButtonName(veil.Deploys));
            StringAssert.StartsWith("VOILE ×1", GrenadeHud.FormatButtonLabel(1, veil.Deploys));
            ArmoryOffer offer = Catalog.CreateOffers().Find(candidate => candidate.Id == veil.name);
            Assert.AreEqual(0, offer.Price, "pas en vente");
            Assert.AreEqual(EquipmentSlot.Item, offer.Slot);

            // Un objet lancé ordinaire est toujours consommé.
            var smoke = Catalog.FindItem("Device_Smoke") as GrenadeData;
            Assert.IsFalse(smoke.IsWorn || smoke.IsReusable);
        }

        [Test]
        public void TheVeil_IsGuessed_AtFourCellsOrLess()
        {
            var soldier = new GridPosition(10, 10);
            Assert.IsTrue(UnitVeil.IsWithinReveal(soldier, new GridPosition(14, 10)));
            Assert.IsTrue(UnitVeil.IsWithinReveal(soldier, new GridPosition(12, 13)));
            Assert.IsFalse(UnitVeil.IsWithinReveal(soldier, new GridPosition(15, 10)));
            Assert.IsFalse(UnitVeil.IsWithinReveal(soldier, new GridPosition(13, 13)), "en diagonale, à plus de 4 cases");
            Assert.IsFalse(UnitVeil.Hides(null, soldier), "personne à cacher");
            Assert.AreEqual("VOILÉ · 1 tour", VeilView.FormatLabel(1));
        }

        [TestCase(AshrakOutcome.Killed, true, 1)]
        [TestCase(AshrakOutcome.Killed, false, 0)]
        [TestCase(AshrakOutcome.Captured, false, 1)]
        [TestCase(AshrakOutcome.Escaped, true, 0)]
        public void ABeatenAshrak_LeavesHisVeil(AshrakOutcome outcome, bool victory, int veils)
        {
            var rules = new AshrakRules();
            var story = new StoryRules(null, 10, 12, 20, 1, ashrak: rules);
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1, storyInitialized = true, confidence = 50 };
            state.ashrak.active = true;
            var report = new MissionReport { victory = victory, ashrak = outcome };
            CampaignAshrak.ApplyMission(state, report, story, new System.Random(1));
            Assert.AreEqual(veils, CampaignArmory.GetStock(state, rules.VeilItemId));
            Assert.AreEqual(veils > 0, report.ashrakVeil);
            Assert.AreEqual(veils > 0, CampaignAshrak.FormatReport(report).Contains("voile"));
        }
    }
}
