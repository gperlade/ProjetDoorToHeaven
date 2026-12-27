using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Tenues spéciales et lance-roquettes (étape 163) : un choix, pas seulement plus de protection.</summary>
    public sealed class SpecialArmorTests
    {
        private static ArmorData Armor(string name) => AssetDatabase.LoadAssetAtPath<ArmorData>($"Assets/Data/Armors/Armor_{name}.asset");
        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");

        [Test]
        public void EachSuit_HasAnAdvantage_AndAPrice()
        {
            ArmorData scout = Armor("Scout"), assault = Armor("Assault"), trinium = Armor("TriniumVest");
            Assert.IsTrue(scout.IsSpecial);
            Assert.IsTrue(assault.IsSpecial);
            Assert.IsFalse(trinium.IsSpecial);
            Assert.AreEqual("1 point d'armure, +1 case de déplacement, remarqué 3 cases moins loin en approche discrète", scout.FormatStats());
            Assert.AreEqual("4 points d'armure, −1 case de déplacement, +1 grenade", assault.FormatStats());
            foreach (ArmorData armor in Settings.ArmoryCatalog.Armors.Select(entry => entry.armor).Where(armor => !armor.IsSpecial))
            {
                Assert.Greater(assault.ArmorPoints, armor.ArmorPoints, armor.name);
            }
        }

        [Test]
        public void TheWorkshop_MakesTheSuits_AndTheArmory_SellsTheRocketLauncher()
        {
            CampaignSettings settings = Settings;
            foreach (string id in new[] { "Armor_Scout", "Armor_Assault" })
            {
                Assert.AreEqual(1, settings.TechnologyRules.Recipes.Count(recipe => recipe.ProductId == id), id);
                ArmoryOffer offer = settings.ArmoryRules.Find(id);
                Assert.IsNotNull(offer, id);
                Assert.AreEqual(0, offer.Power, "Une tenue spéciale ne se compare pas : le joueur la choisit.");
                StringAssert.Contains("déplacement", offer.Stats);
            }
            ArmoryOffer rocket = settings.ArmoryRules.Find("Grenade_Rocket");
            Assert.AreEqual(EquipmentSlot.Item, rocket.Slot);
            Assert.Greater(rocket.Price, 0);
            var data = (GrenadeData)settings.ArmoryCatalog.FindItem("Grenade_Rocket");
            Assert.IsTrue(data.FliesStraight);
            Assert.AreEqual("5 dégâts, zone 3 × 3, portée 18 cases, ouvre les murs", rocket.Stats);
            Assert.IsTrue(data.DestroysCovers);
            Assert.Greater(data.ThrowRange, 15f);
        }

        [Test]
        public void TheBestGear_NeverReplacesAChosenSuit_NorGivesOne()
        {
            CampaignSettings settings = Settings;
            CampaignState state = CampaignRules.CreateNew(1000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Class_Soldat"), ("Bravo", "Class_Soldat") });
            CampaignArmory.EnsureArmory(state, settings.ArmoryRules);
            CampaignArmory.EnsureSquad(state, 2);
            state.soldiers[0].armorId = "Armor_Scout";
            state.soldiers[1].armorId = "Armor_TacticalVest";
            CampaignArmory.AddStock(state, "Armor_Reinforced", 1);
            CampaignArmory.AddStock(state, "Armor_Assault", 1);
            CampaignSquadSetup.EquipBest(state, settings.ArmoryRules, true, out _);
            Assert.AreEqual("Armor_Scout", state.soldiers[0].armorId, "Choisie par le joueur.");
            Assert.AreEqual("Armor_Reinforced", state.soldiers[1].armorId);
            Assert.AreEqual(1, CampaignArmory.GetStock(state, "Armor_Assault"), "Elle ralentit : c'est au joueur de décider.");
        }

        [Test]
        public void TheComparison_ShowsWhatIsWonAndLost()
        {
            string toAssault = EquipmentComparison.FormatArmor(Armor("Reinforced"), Armor("Assault"));
            StringAssert.IsMatch("<color=#8CFF8C>armure \\+[0-9]</color>", toAssault);
            StringAssert.Contains("<color=#FF8A70>déplacement −1</color>", toAssault);
            StringAssert.Contains("<color=#8CFF8C>grenade +1</color>", toAssault);
            string toScout = EquipmentComparison.FormatArmor(Armor("Assault"), Armor("Scout"));
            StringAssert.Contains("<color=#FF8A70>armure −3</color>", toScout);
            StringAssert.Contains("<color=#8CFF8C>déplacement +2</color>", toScout);
            StringAssert.Contains("<color=#8CFF8C>discrétion +3 cases</color>", toScout);
            StringAssert.Contains("<color=#FF8A70>grenade −1</color>", toScout);
        }

        [Test]
        public void ADiscreetSoldier_IsNoticedLater_ButNeverUpClose()
        {
            var soldier = new GameObject("Eclaireur");
            try
            {
                Assert.AreEqual(10f, ConcealmentRules.GetNoticeRange(10f, soldier.transform));
                soldier.AddComponent<UnitPerks>().Configure(Armor("Scout").Modifiers, null, string.Empty);
                Assert.AreEqual(7f, ConcealmentRules.GetNoticeRange(10f, soldier.transform));
                Assert.AreEqual(ConcealmentRules.MinNoticeRange, ConcealmentRules.GetNoticeRange(5f, soldier.transform), "Jamais collé au garde.");
                Assert.AreEqual(3f, ConcealmentRules.GetNoticeRange(3f, soldier.transform), "Une tenue discrète n'aide jamais le garde.");
                Assert.AreEqual(10f, ConcealmentRules.GetNoticeRange(10f, null));
            }
            finally
            {
                Object.DestroyImmediate(soldier);
            }
        }
    }
}
