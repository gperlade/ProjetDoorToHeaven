using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Comparaison d'équipement (étape 159) : ce qu'une arme ou une armure change par rapport à celle que le soldat porte.</summary>
    public sealed class EquipmentComparisonTests
    {
        private const string Better = "#8CFF8C";
        private const string Worse = "#FF8A70";

        private static WeaponData Weapon(string name) => AssetDatabase.LoadAssetAtPath<WeaponData>($"Assets/Data/Weapons/Weapon_{name}.asset");
        private static ArmorData Armor(string name) => AssetDatabase.LoadAssetAtPath<ArmorData>($"Assets/Data/Armors/Armor_{name}.asset");

        [Test]
        public void ASniperRifle_HitsHarder_ButShootsOnce()
        {
            string text = EquipmentComparison.FormatWeapon(Weapon("AssaultRifle"), Weapon("SniperRifle"));
            StringAssert.Contains("Différence :", text);
            StringAssert.IsMatch($"<color={Better}>\\+[0-9,]+ dégâts?</color>", text);
            StringAssert.IsMatch($"<color={Better}>portée \\+[0-9]+</color>", text);
            StringAssert.IsMatch($"<color={Worse}>chargeur −[0-9]+</color>", text);
            StringAssert.Contains($"<color={Worse}>un seul tir par tour</color>", text);

            string back = EquipmentComparison.FormatWeapon(Weapon("SniperRifle"), Weapon("AssaultRifle"));
            StringAssert.IsMatch($"<color={Worse}>−[0-9,]+ dégâts?</color>", back);
            StringAssert.Contains($"<color={Better}>deux tirs par tour</color>", back);
        }

        [Test]
        public void SpecialEffects_AreGainedOrLost()
        {
            string zat = EquipmentComparison.FormatWeapon(Weapon("Sidearm"), Weapon("Zat"));
            StringAssert.Contains($"<color={Better}>assomme</color>", zat);
            StringAssert.Contains($"<color={Worse}>n'assomme plus</color>", EquipmentComparison.FormatWeapon(Weapon("Zat"), Weapon("Sidearm")));
            string staff = EquipmentComparison.FormatWeapon(Weapon("AssaultRifle"), Weapon("JaffaStaff"));
            StringAssert.Contains($"<color={Better}>munitions infinies</color>", staff);
            StringAssert.Contains($"<color={Better}>détruit l'armure</color>", staff);
            StringAssert.DoesNotContain("chargeur", staff);
        }

        [Test]
        public void NothingIsWritten_WithoutTwoDifferentItems()
        {
            Assert.IsEmpty(EquipmentComparison.FormatWeapon(Weapon("P90"), Weapon("P90")));
            Assert.IsEmpty(EquipmentComparison.FormatWeapon(null, Weapon("P90")));
            Assert.IsEmpty(EquipmentComparison.FormatWeapon(Weapon("P90"), null));
            Assert.IsEmpty(EquipmentComparison.FormatArmor(null, Armor("Reinforced")));
        }

        [Test]
        public void AnArmor_IsComparedByItsPoints()
        {
            ArmorData vest = Armor("TacticalVest");
            ArmorData reinforced = Armor("Reinforced");
            int change = reinforced.ArmorPoints - vest.ArmorPoints;
            Assert.Greater(change, 0);
            StringAssert.Contains($"<color={Better}>armure +{change}</color>", EquipmentComparison.FormatArmor(vest, reinforced));
            StringAssert.Contains($"<color={Worse}>armure −{change}</color>", EquipmentComparison.FormatArmor(reinforced, vest));
        }
    }
}
