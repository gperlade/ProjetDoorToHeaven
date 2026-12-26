using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Munitions spéciales, protections et trousse de secours (étape 120) : ce qu'ils disent, d'où ils viennent.</summary>
    public sealed class SpecialGearTests
    {
        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");

        [TestCase("Gear_PiercingAmmo", PerkType.ArmorShred, "les balles détruisent l'armure", "Research_TriniumAmmo")]
        [TestCase("Gear_FragmentAmmo", PerkType.MachineDamage, "+2 dégâts contre les machines (balles)", "Research_NaquadahExplosives")]
        [TestCase("Gear_NishtaAntidote", PerkType.ClearMind, "insensible au Nish'ta, jamais secoué", "Research_GoauldMedicine")]
        [TestCase("Gear_InsulatedLining", PerkType.StunProof, "ne peut pas être assommé", "Research_Zat")]
        public void EachAccessory_SaysWhatItDoes_AndIsMadeInTheWorkshop(string id, PerkType effect, string stats, string research)
        {
            var gear = Settings.ArmoryCatalog.FindItem(id) as GearData;
            Assert.IsNotNull(gear);
            Assert.AreEqual(effect, gear.Modifiers[0].type);
            Assert.AreEqual(stats, gear.FormatStats());
            WorkshopRecipe recipe = null;
            foreach (WorkshopRecipe candidate in Settings.TechnologyRules.Recipes)
            {
                if (candidate.ProductId == id)
                {
                    recipe = candidate;
                }
            }
            Assert.IsNotNull(recipe);
            Assert.AreEqual(research, recipe.RequiredResearch[0].Id);
        }

        [Test]
        public void TheMedkit_IsForSale_AndComesBackFromTheMission()
        {
            var medkit = Settings.ArmoryCatalog.FindItem("Device_Medkit") as GrenadeData;
            Assert.IsNotNull(medkit);
            Assert.IsTrue(medkit.IsInstant && medkit.IsReusable && medkit.IsDevice);
            Assert.IsFalse(medkit.IsWorn, "ce n'est pas un voile");
            Assert.AreEqual(4, medkit.DevicePower);
            StringAssert.StartsWith("rend 4 PV", medkit.FormatStats());
            ArmoryOffer offer = Settings.ArmoryRules.Find("Device_Medkit");
            Assert.AreEqual(6000, offer.Price);
            StringAssert.StartsWith("TROUSSE ×1", GrenadeHud.FormatButtonLabel(1, medkit.Deploys));
            StringAssert.Contains(" Bravo</size>", GrenadeHud.FormatButtonLabel(1, medkit.Deploys, "Bravo"));
        }

        [Test]
        public void PiercingAmmo_OpensTheArmorThreeTimesFaster()
        {
            // Gilet de 2 points : 4 dégâts sont tous arrêtés d'habitude, seulement 2 avec des balles perforantes.
            Assert.AreEqual(0, ArmorRules.Apply(2, 0, 4, false, false).HealthDamage);
            Assert.AreEqual(2, ArmorRules.Apply(2, 0, 4, true, false).HealthDamage);
        }
    }
}
