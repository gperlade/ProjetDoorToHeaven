using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Une arme par rôle (étape 132) : P90, fusil de précision, fusil à pompe, mitrailleuse.</summary>
    public sealed class WeaponRoleTests
    {
        private GameObject shooter;

        [SetUp]
        public void SetUp()
        {
            shooter = new GameObject("Tireur");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(shooter);
        }

        private static WeaponData Load(string name) => AssetDatabase.LoadAssetAtPath<WeaponData>($"Assets/Data/Weapons/{name}.asset");

        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");

        [Test]
        public void TheScope_SeesFurther_ButOverwatchDoesNot()
        {
            var combatant = shooter.AddComponent<Combatant>();
            combatant.Configure(Load("Weapon_SniperRifle"), 70);
            combatant.SetSightRange(20f);
            Assert.AreEqual(30f, combatant.ShotRangeInCells, 1e-4f, "de jour, à la lunette");
            Assert.AreEqual(20f, combatant.WatchRangeInCells, 1e-4f, "en vigilance, à l'œil nu");
            Assert.IsFalse(combatant.IsShotRangeLimitedBySight);
            Assert.AreEqual(2, combatant.ShotCost);
            combatant.SetSightRange(14f);
            Assert.AreEqual(21f, combatant.ShotRangeInCells, 1e-4f, "la nuit");
            Assert.IsTrue(combatant.IsShotRangeLimitedBySight);

            combatant.SetWeapon(Load("Weapon_AssaultRifle"));
            combatant.SetSightRange(20f);
            Assert.AreEqual(20f, combatant.ShotRangeInCells, 1e-4f, "une arme ordinaire : rien ne change");
            Assert.AreEqual(1, combatant.ShotCost);
        }

        [Test]
        public void CloseRange_HelpsTheShotgun_AndHindersTheSniper()
        {
            WeaponData sniper = Load("Weapon_SniperRifle"), shotgun = Load("Weapon_Shotgun");
            Assert.AreEqual(-20, sniper.GetCloseRangeBonus(6f));
            Assert.AreEqual(0, sniper.GetCloseRangeBonus(7f));
            Assert.AreEqual(15, shotgun.GetCloseRangeBonus(4f));
            Assert.AreEqual(0, shotgun.GetCloseRangeBonus(5f));

            var modifiers = new List<HitModifier>();
            Assert.AreEqual(50, HitChanceCalculator.Calculate(70, CoverLevel.None, 0f, modifiers, closeRangeBonus: sniper.GetCloseRangeBonus(3f)));
            Assert.AreEqual(HitChanceCalculator.CloseRangeLabel, modifiers[1].Label);
            Assert.AreEqual(-20, modifiers[1].Value);
        }

        [Test]
        public void ShotSkills_NeverCostLessThanTheShot()
        {
            shooter.AddComponent<Unit>();
            var unit = shooter.GetComponent<Unit>();
            var combatant = shooter.AddComponent<Combatant>();
            var aimed = AssetDatabase.LoadAssetAtPath<SkillData>("Assets/Data/Skills/Skill_AimedShot.asset");
            var suppression = AssetDatabase.LoadAssetAtPath<SkillData>("Assets/Data/Skills/Skill_Suppression.asset");
            var assault = AssetDatabase.LoadAssetAtPath<SkillData>("Assets/Data/Skills/Skill_AssaultMove.asset");
            combatant.Configure(Load("Weapon_AssaultRifle"), 70);
            Assert.AreEqual(1, SkillController.GetActionCost(unit, aimed));
            combatant.Configure(Load("Weapon_SniperRifle"), 70);
            Assert.AreEqual(2, SkillController.GetActionCost(unit, aimed));
            Assert.AreEqual(2, SkillController.GetActionCost(unit, suppression));
            Assert.AreEqual(assault.ActionPointCost, SkillController.GetActionCost(unit, assault), "ce n'est pas un tir");
        }

        [Test]
        public void TheMainWeapon_WeighsEvenOnTheBack()
        {
            WeaponData heavy = Load("Weapon_MachineGun"), light = Load("Weapon_P90"), pistol = Load("Weapon_Sidearm");
            var combatant = shooter.AddComponent<Combatant>();
            combatant.Configure(light, 70);
            Assert.AreEqual(1, UnitSidearm.GetMovementModifier(combatant));
            combatant.Configure(heavy, 70);
            UnitSidearm.Equip(shooter, heavy, pistol);
            Assert.AreEqual(-1, UnitSidearm.GetMovementModifier(combatant));
            Assert.IsTrue(shooter.GetComponent<UnitSidearm>().TrySwap());
            Assert.AreSame(pistol, combatant.Weapon);
            Assert.AreEqual(-1, UnitSidearm.GetMovementModifier(combatant), "la mitrailleuse est toujours sur son dos");
        }

        [Test]
        public void TheArmory_SellsThem_ToTheRightClasses()
        {
            ArmoryRules rules = Settings.ArmoryRules;
            var expected = new Dictionary<string, string>
            {
                { "Weapon_P90", "Class_Soldat Class_Scientifique Class_Archeologue" },
                { "Weapon_SniperRifle", "Class_Soldat" },
                { "Weapon_Shotgun", "Class_Soldat" },
                { "Weapon_MachineGun", "Class_Soldat Class_Jaffa" }
            };
            foreach (KeyValuePair<string, string> pair in expected)
            {
                ArmoryOffer offer = rules.Find(pair.Key);
                Assert.IsNotNull(offer, pair.Key);
                Assert.IsTrue(offer.ForSale, pair.Key);
                foreach (string classId in new[] { "Class_Soldat", "Class_Scientifique", "Class_Archeologue", "Class_Jaffa" })
                {
                    Assert.AreEqual(pair.Value.Contains(classId), rules.IsWeaponAllowed(classId, offer), pair.Key + " / " + classId);
                }
            }
            StringAssert.Contains("un tir par tour, −20 % à 6 cases", rules.Find("Weapon_SniperRifle").Stats);
            StringAssert.Contains("+10 % à 6 cases, déplacement +1", rules.Find("Weapon_P90").Stats);
            StringAssert.Contains("destructrice d'armure", rules.Find("Weapon_MachineGun").Stats);
            StringAssert.Contains("déplacement −1", rules.Find("Weapon_MachineGun").Stats);
        }

        [Test]
        public void TheAllowedWeapons_FitOnOneLine()
        {
            ArmoryRules rules = Settings.ArmoryRules;
            Assert.AreEqual("Armes autorisées : toutes, sauf Lance Jaffa", CampaignArmory.FormatAllowedCategories(rules, "Class_Soldat"));
            Assert.AreEqual("Armes autorisées : Lance Jaffa, Fusil d'assaut, Fusil, Mitrailleuse", CampaignArmory.FormatAllowedCategories(rules, "Class_Jaffa"));
        }

        [Test]
        public void EachOne_HasABetterVersion_MadeFromIt()
        {
            ArmoryRules rules = Settings.ArmoryRules;
            foreach (string name in new[] { "P90", "SniperRifle", "Shotgun", "MachineGun" })
            {
                WeaponData basic = Load("Weapon_" + name), improved = Load("Weapon_Naquadah" + name);
                Assert.AreEqual(basic.Category, improved.Category, name);
                Assert.AreEqual(basic.ShotCost, improved.ShotCost, name);
                Assert.AreEqual(basic.MovementModifier, improved.MovementModifier, name);
                Assert.AreEqual(basic.SightMultiplier, improved.SightMultiplier, name);
                Assert.Greater(rules.Find("Weapon_Naquadah" + name).Power, rules.Find("Weapon_" + name).Power, name + " : MEILLEUR ÉQUIPEMENT la choisit");
                Assert.IsFalse(rules.Find("Weapon_Naquadah" + name).ForSale, name);
                WorkshopRecipe recipe = System.Array.Find(Settings.WorkshopRecipes, candidate => candidate != null && candidate.name == "Recipe_Naquadah" + name);
                Assert.IsNotNull(recipe, name);
                var serialized = new SerializedObject(recipe);
                Assert.AreSame(improved, serialized.FindProperty("weapon").objectReferenceValue, name);
                Assert.AreSame(basic, serialized.FindProperty("usedWeapon").objectReferenceValue, name);
            }
        }

        [Test]
        public void TheAmmoLine_SaysWhenAShotTakesTheWholeTurn()
        {
            Assert.AreEqual("Munitions : 3/3   ·   2 points par tir", TacticalHud.FormatAmmo(true, 3, 3, shotCost: 2));
            StringAssert.Contains("rechargez", TacticalHud.FormatAmmo(true, 0, 3, shotCost: 2));
        }
    }
}
