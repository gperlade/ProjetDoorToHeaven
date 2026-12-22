using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de la préparation de l'équipe et de l'armurerie (étape 31) : équipement de départ, stock, catégories d'armes par classe,
    /// achats, emplacements de l'équipe, statut « blessé », grenade consommée, équipement perdu (mort) ou rendu (renvoi), textes.
    /// Catalogue de test : fusil d'assaut 40 000 $ (stock 1), fusil 25 000 $ (2), arme de poing 10 000 $ (2), lance jaffa (pas en vente),
    /// gilet tactique 30 000 $ (1), armure jaffa (pas en vente), grenade 5 000 $ (4). Équipe de 4.
    /// </summary>
    public sealed class ArmoryTests
    {
        private const string AssaultRifle = "Weapon_AssaultRifle";
        private const string Rifle = "Weapon_StandardRifle";
        private const string Sidearm = "Weapon_Sidearm";
        private const string Staff = "Weapon_JaffaStaff";
        private const string Vest = "Armor_TacticalVest";
        private const string JaffaArmor = "Armor_Jaffa";
        private const string Grenade = "Grenade";

        private static ArmoryRules Rules()
        {
            var offers = new List<ArmoryOffer>
            {
                new ArmoryOffer(AssaultRifle, EquipmentSlot.Weapon, "Fusil d'assaut", 40000, 1, WeaponCategory.AssaultRifle, "3–5 dégâts, portée 20"),
                new ArmoryOffer(Rifle, EquipmentSlot.Weapon, "Fusil standard", 25000, 2, WeaponCategory.Rifle, "2–4 dégâts, portée 20"),
                new ArmoryOffer(Sidearm, EquipmentSlot.Weapon, "Arme de poing", 10000, 2, WeaponCategory.Sidearm, "2–3 dégâts, portée 12"),
                new ArmoryOffer(Staff, EquipmentSlot.Weapon, "Lance jaffa", 0, 0, WeaponCategory.StaffWeapon, "4–6 dégâts, portée 15"),
                new ArmoryOffer(Vest, EquipmentSlot.Armor, "Gilet tactique", 30000, 1, default, "armure 1"),
                new ArmoryOffer(JaffaArmor, EquipmentSlot.Armor, "Armure jaffa", 0, 0, default, "armure 2"),
                new ArmoryOffer(Grenade, EquipmentSlot.Item, "Grenade", 5000, 4, default, string.Empty)
            };
            var allowed = new Dictionary<string, WeaponCategory[]>
            {
                { "Class_Soldat", new[] { WeaponCategory.AssaultRifle, WeaponCategory.Rifle, WeaponCategory.Sidearm } },
                { "Class_Scientifique", new[] { WeaponCategory.Rifle, WeaponCategory.Sidearm } },
                { "Class_Archeologue", new[] { WeaponCategory.Sidearm, WeaponCategory.Rifle } },
                { "Class_Jaffa", new[] { WeaponCategory.StaffWeapon, WeaponCategory.AssaultRifle, WeaponCategory.Rifle } }
            };
            var weapons = new Dictionary<string, string>
            {
                { "Class_Soldat", AssaultRifle }, { "Class_Scientifique", Rifle }, { "Class_Archeologue", Sidearm }, { "Class_Jaffa", Staff }
            };
            var armors = new Dictionary<string, string> { { "Class_Soldat", Vest }, { "Class_Jaffa", JaffaArmor } };
            return new ArmoryRules(offers,
                classId => allowed.TryGetValue(classId, out WeaponCategory[] list) ? list : Array.Empty<WeaponCategory>(),
                classId => weapons.TryGetValue(classId, out string weapon) ? weapon : string.Empty,
                classId => armors.TryGetValue(classId, out string armor) ? armor : string.Empty,
                Grenade, 4);
        }

        /// <summary>Alpha (Soldat), Bravo (Scientifique), Charlie (Jaffa), Delta (Archéologue), Echo (Soldat), Foxtrot (Scientifique).</summary>
        private static CampaignState NewState(long budget = 1000000)
        {
            var soldiers = new List<(string, string)>
            {
                ("Alpha", "Class_Soldat"), ("Bravo", "Class_Scientifique"), ("Charlie", "Class_Jaffa"),
                ("Delta", "Class_Archeologue"), ("Echo", "Class_Soldat"), ("Foxtrot", "Class_Scientifique")
            };
            CampaignState state = CampaignRules.CreateNew(budget, 2027, 1, 1, soldiers);
            CampaignArmory.EnsureArmory(state, Rules());
            CampaignArmory.EnsureSquad(state, 4);
            return state;
        }

        [Test]
        public void NewCampaign_StartingSoldiersAreEquippedForFree()
        {
            CampaignState state = NewState();

            SoldierRecord alpha = state.soldiers[0];
            Assert.AreEqual(AssaultRifle, alpha.weaponId);
            Assert.AreEqual(Vest, alpha.armorId);
            Assert.AreEqual(Grenade, alpha.itemId);
            Assert.AreEqual(Rifle, state.soldiers[1].weaponId);
            Assert.AreEqual(string.Empty, state.soldiers[1].armorId, "Le Scientifique n'a pas d'armure de classe.");
            Assert.AreEqual(Staff, state.soldiers[2].weaponId);
            Assert.AreEqual(JaffaArmor, state.soldiers[2].armorId);

            Assert.AreEqual(1, CampaignArmory.GetStock(state, AssaultRifle), "L'équipement de départ ne sort pas du stock.");
            Assert.AreEqual(2, CampaignArmory.GetStock(state, Rifle));
            Assert.AreEqual(4, CampaignArmory.GetStock(state, Grenade));
            Assert.AreEqual(0, CampaignArmory.GetStock(state, Staff));
            Assert.IsTrue(state.armoryInitialized);
        }

        [Test]
        public void EnsureArmory_RunsOnceAndOnlyGivesAWeaponToRecruits()
        {
            CampaignState state = NewState();
            CampaignArmory.TryEquip(state, state.soldiers[0].id, EquipmentSlot.Item, string.Empty, Rules(), true);
            SoldierRecord recruit = CampaignRules.AddSoldier(state, "Golf", "Class_Soldat");

            CampaignArmory.EnsureArmory(state, Rules());

            Assert.AreEqual(5, CampaignArmory.GetStock(state, Grenade), "Le stock de départ n'est pas ajouté une deuxième fois.");
            Assert.AreEqual(string.Empty, state.soldiers[0].itemId, "Un objet retiré n'est pas rendu.");
            Assert.AreEqual(AssaultRifle, recruit.weaponId, "La recrue reçoit l'arme de sa classe…");
            Assert.AreEqual(string.Empty, recruit.armorId, "… mais ni armure…");
            Assert.AreEqual(string.Empty, recruit.itemId, "… ni objet.");
        }

        [Test]
        public void EnsureArmory_OldSaveIsEquippedAndGetsTheStartingStock()
        {
            var soldiers = new List<(string, string)> { ("Alpha", "Class_Soldat"), ("Bravo", "Class_Jaffa") };
            CampaignState state = CampaignRules.CreateNew(500000, 2027, 1, 1, soldiers);
            state.armory = null; // sauvegarde d'avant l'étape 31
            state.squadSlots = null;

            CampaignArmory.EnsureArmory(state, Rules());
            CampaignArmory.EnsureSquad(state, 4);

            Assert.AreEqual(AssaultRifle, state.soldiers[0].weaponId);
            Assert.AreEqual(Grenade, state.soldiers[1].itemId);
            Assert.AreEqual(2, CampaignArmory.GetStock(state, Sidearm));
            CollectionAssert.AreEqual(new[] { state.soldiers[0].id, state.soldiers[1].id, 0, 0 }, state.squadSlots);
        }

        [Test]
        public void Equip_RespectsTheClassWeaponCategories()
        {
            CampaignState state = NewState();
            ArmoryRules rules = Rules();
            int bravo = state.soldiers[1].id;   // Scientifique : fusil, arme de poing
            int charlie = state.soldiers[2].id; // Jaffa : lance, fusil d'assaut, fusil

            Assert.AreEqual(EquipCheck.CategoryNotAllowed, CampaignArmory.TryEquip(state, bravo, EquipmentSlot.Weapon, AssaultRifle, rules, true));
            Assert.AreEqual(Rifle, state.soldiers[1].weaponId);
            Assert.AreEqual(EquipCheck.CategoryNotAllowed, CampaignArmory.CheckEquip(state, charlie, EquipmentSlot.Weapon, Sidearm, rules, true));
            Assert.AreEqual(EquipCheck.Ok, CampaignArmory.CheckEquip(state, charlie, EquipmentSlot.Weapon, AssaultRifle, rules, true));
            Assert.AreEqual(EquipCheck.UnknownItem, CampaignArmory.CheckEquip(state, bravo, EquipmentSlot.Weapon, Vest, rules, true),
                "Une armure ne va pas dans l'emplacement d'arme.");
            Assert.IsTrue(rules.IsWeaponAllowed("Class_Jaffa", rules.Find(Staff)));
            Assert.IsFalse(rules.IsWeaponAllowed("Class_Inconnue", rules.Find(Rifle)), "Classe sans liste : aucune arme.");
        }

        [Test]
        public void Equip_MovesItemsBetweenTheSoldierAndTheStock()
        {
            CampaignState state = NewState();
            ArmoryRules rules = Rules();
            int bravo = state.soldiers[1].id;

            Assert.AreEqual(EquipCheck.Ok, CampaignArmory.TryEquip(state, bravo, EquipmentSlot.Weapon, Sidearm, rules, true));
            Assert.AreEqual(Sidearm, state.soldiers[1].weaponId);
            Assert.AreEqual(1, CampaignArmory.GetStock(state, Sidearm));
            Assert.AreEqual(3, CampaignArmory.GetStock(state, Rifle), "L'ancienne arme retourne en stock.");

            Assert.AreEqual(EquipCheck.Ok, CampaignArmory.TryEquip(state, bravo, EquipmentSlot.Armor, Vest, rules, true));
            Assert.AreEqual(0, CampaignArmory.GetStock(state, Vest));
            int foxtrot = state.soldiers[5].id;
            Assert.AreEqual(EquipCheck.NotInStock, CampaignArmory.TryEquip(state, foxtrot, EquipmentSlot.Armor, Vest, rules, true));
            Assert.AreEqual(EquipCheck.AlreadyEquipped, CampaignArmory.CheckEquip(state, bravo, EquipmentSlot.Armor, Vest, rules, true));

            Assert.AreEqual(EquipCheck.Ok, CampaignArmory.TryEquip(state, bravo, EquipmentSlot.Armor, string.Empty, rules, true), "Retirer l'armure.");
            Assert.AreEqual(1, CampaignArmory.GetStock(state, Vest));
            Assert.AreEqual(EquipCheck.AlreadyEquipped, CampaignArmory.CheckEquip(state, bravo, EquipmentSlot.Armor, string.Empty, rules, true));
            Assert.AreEqual(EquipCheck.WeaponRequired, CampaignArmory.CheckEquip(state, bravo, EquipmentSlot.Weapon, string.Empty, rules, true));
        }

        [Test]
        public void Equip_AndBuy_NeedAnActiveArmory()
        {
            CampaignState state = NewState();
            ArmoryRules rules = Rules();
            long budget = state.budget;

            Assert.AreEqual(EquipCheck.NoArmory, CampaignArmory.TryEquip(state, state.soldiers[1].id, EquipmentSlot.Weapon, Sidearm, rules, false));
            Assert.AreEqual(BuyCheck.NoArmory, CampaignArmory.TryBuy(state, Rifle, rules, false));
            Assert.AreEqual(Rifle, state.soldiers[1].weaponId);
            Assert.AreEqual(budget, state.budget);
        }

        [Test]
        public void Buy_CostsTheBudgetAndAddsToTheStock()
        {
            CampaignState state = NewState(45000);
            ArmoryRules rules = Rules();

            Assert.AreEqual(BuyCheck.Ok, CampaignArmory.TryBuy(state, AssaultRifle, rules, true));
            Assert.AreEqual(5000, state.budget);
            Assert.AreEqual(2, CampaignArmory.GetStock(state, AssaultRifle));
            Assert.AreEqual(BuyCheck.NotEnoughBudget, CampaignArmory.TryBuy(state, Sidearm, rules, true));
            Assert.AreEqual(BuyCheck.NotForSale, CampaignArmory.TryBuy(state, Staff, rules, true));
            Assert.AreEqual(BuyCheck.UnknownItem, CampaignArmory.TryBuy(state, "Weapon_Inconnue", rules, true));
            Assert.AreEqual(BuyCheck.Ok, CampaignArmory.TryBuy(state, Grenade, rules, true));
            Assert.AreEqual(0, state.budget);
            Assert.AreEqual(5, CampaignArmory.GetStock(state, Grenade));
        }

        [Test]
        public void Squad_SlotsAreFilledOnceThenEditable()
        {
            CampaignState state = NewState();
            int[] ids = state.soldiers.ConvertAll(soldier => soldier.id).ToArray();
            CollectionAssert.AreEqual(new[] { ids[0], ids[1], ids[2], ids[3] }, state.squadSlots, "Au départ : les 4 premiers soldats.");

            Assert.IsTrue(CampaignArmory.AssignToSlot(state, 1, ids[4]), "Echo remplace Bravo.");
            Assert.IsTrue(CampaignArmory.AssignToSlot(state, 3, ids[0]), "Alpha change d'emplacement et libère le sien.");
            CollectionAssert.AreEqual(new[] { 0, ids[4], ids[2], ids[0] }, state.squadSlots);
            CampaignArmory.ClearSlot(state, 2);
            CollectionAssert.AreEqual(new[] { ids[4], ids[0] }, CampaignArmory.GetSquad(state));
            Assert.AreEqual(3, CampaignArmory.FindSlot(state, ids[0]));
            Assert.AreEqual(-1, CampaignArmory.FindSlot(state, ids[1]));

            CampaignArmory.EnsureSquad(state, 4);
            CollectionAssert.AreEqual(new[] { 0, ids[4], 0, ids[0] }, state.squadSlots, "Les choix du joueur sont gardés.");
            Assert.IsFalse(CampaignArmory.AssignToSlot(state, 4, ids[1]), "Emplacement hors de l'équipe.");
        }

        [Test]
        public void Squad_DeadWoundedAndDismissedSoldiersLeaveTheirSlot()
        {
            CampaignState state = NewState();
            int[] ids = state.soldiers.ConvertAll(soldier => soldier.id).ToArray();
            state.soldiers[0].status = SoldierStatus.Dead;
            state.soldiers[1].status = SoldierStatus.Wounded;
            CampaignRecruitment.Dismiss(state, ids[2]);

            CampaignArmory.EnsureSquad(state, 4);

            CollectionAssert.AreEqual(new[] { 0, 0, 0, ids[3] }, state.squadSlots);
            Assert.IsFalse(CampaignArmory.AssignToSlot(state, 0, ids[1]), "Un blessé ne peut pas partir.");
            CollectionAssert.AreEqual(new[] { ids[3], ids[4] }, CampaignRules.ChooseMissionSquad(state, 2), "Ni morts ni blessés.");
            Assert.IsTrue(CampaignArmory.HasAvailableSoldier(state));
            foreach (SoldierRecord soldier in state.soldiers)
            {
                soldier.status = soldier.IsAlive ? SoldierStatus.Wounded : soldier.status;
            }
            Assert.IsFalse(CampaignArmory.HasAvailableSoldier(state));
        }

        [Test]
        public void Dismiss_ReturnsTheEquipmentToTheArmory()
        {
            CampaignState state = NewState();

            Assert.IsTrue(CampaignRecruitment.Dismiss(state, state.soldiers[0].id));

            Assert.AreEqual(2, CampaignArmory.GetStock(state, AssaultRifle));
            Assert.AreEqual(2, CampaignArmory.GetStock(state, Vest));
            Assert.AreEqual(5, CampaignArmory.GetStock(state, Grenade));
            Assert.AreEqual(0, state.squadSlots[0], "Son emplacement est libéré.");
        }

        [Test]
        public void MissionResult_GrenadeIsUsedUpAndTheDeadLoseTheirEquipment()
        {
            CampaignState state = NewState();
            int alpha = state.soldiers[0].id;
            int bravo = state.soldiers[1].id;
            int charlie = state.soldiers[2].id;
            var report = new MissionReport { victory = true, turns = 5 };
            report.sentSoldierIds.AddRange(new[] { alpha, bravo, charlie });
            report.deadSoldierIds.Add(charlie);
            report.grenadeUserIds.Add(alpha);

            CampaignRules.ApplyMissionResult(state, report, 1);

            Assert.AreEqual(string.Empty, state.soldiers[0].itemId, "Grenade lancée : l'objet est consommé.");
            Assert.AreEqual(AssaultRifle, state.soldiers[0].weaponId, "L'arme et l'armure restent sur le soldat.");
            Assert.AreEqual(Vest, state.soldiers[0].armorId);
            Assert.AreEqual(Grenade, state.soldiers[1].itemId, "Pas de grenade lancée : il la garde.");
            Assert.AreEqual(string.Empty, state.soldiers[2].weaponId, "Équipement perdu avec le soldat.");
            Assert.AreEqual(string.Empty, state.soldiers[2].armorId);
            Assert.AreEqual(4, CampaignArmory.GetStock(state, Grenade), "Rien ne revient au stock.");

            CampaignArmory.EnsureArmory(state, Rules());
            Assert.AreEqual(string.Empty, state.soldiers[2].weaponId, "Un mort ne reçoit pas d'arme.");
        }

        [Test]
        public void UnitGrenades_LoadoutWithoutItemMeansNoGrenade()
        {
            var soldier = new GameObject("Soldier");
            var data = ScriptableObject.CreateInstance<GrenadeData>();
            try
            {
                UnitGrenades grenades = soldier.AddComponent<UnitGrenades>();
                grenades.SetLoadout(null);
                Assert.AreEqual(0, grenades.Remaining);
                Assert.IsFalse(grenades.TrySpend());
                Assert.IsFalse(grenades.HasThrown);

                grenades.SetLoadout(data);
                Assert.AreEqual(1, grenades.Remaining);
                Assert.IsTrue(grenades.TrySpend());
                Assert.IsTrue(grenades.HasThrown);
            }
            finally
            {
                Object.DestroyImmediate(soldier);
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void Texts_DescribeEquipmentOffersAndRules()
        {
            CampaignState state = NewState();
            ArmoryRules rules = Rules();
            SoldierRecord bravo = state.soldiers[1];

            Assert.AreEqual("Fusil standard · sans armure · Grenade", CampaignArmory.FormatEquipment(bravo, rules));
            Assert.AreEqual("Arme : Fusil standard (2–4 dégâts, portée 20)", CampaignArmory.FormatSlotLine(bravo, EquipmentSlot.Weapon, rules));
            Assert.AreEqual("Armure : aucune", CampaignArmory.FormatSlotLine(bravo, EquipmentSlot.Armor, rules));
            Assert.AreEqual("Objet : Grenade", CampaignArmory.FormatSlotLine(bravo, EquipmentSlot.Item, rules));
            StringAssert.StartsWith("Fusil standard — 25", CampaignArmory.FormatOffer(state, rules.Find(Rifle)));
            StringAssert.EndsWith("— en stock : 2\n2–4 dégâts, portée 20", CampaignArmory.FormatOffer(state, rules.Find(Rifle)));
            Assert.AreEqual("Lance jaffa — pas en vente — en stock : 0\n4–6 dégâts, portée 15", CampaignArmory.FormatOffer(state, rules.Find(Staff)));
            Assert.AreEqual("Grenade — 5 000 $ — en stock : 4", CampaignArmory.FormatOffer(state, rules.Find(Grenade)));
            Assert.AreEqual("Armes autorisées : Fusil, Arme de poing", CampaignArmory.FormatAllowedCategories(rules, "Class_Scientifique"));
            Assert.AreEqual("Lance Jaffa", WeaponCategories.GetName(WeaponCategory.StaffWeapon));
            Assert.AreEqual(string.Empty, CampaignArmory.FormatCheck(EquipCheck.Ok));
            StringAssert.Contains("non autorisée", CampaignArmory.FormatCheck(EquipCheck.CategoryNotAllowed));
            Assert.AreEqual("Pas en vente.", CampaignArmory.FormatCheck(BuyCheck.NotForSale));

            bravo.status = SoldierStatus.Wounded;
            StringAssert.EndsWith("— blessé", CampaignRecruitment.FormatSoldier(bravo, classId => classId));
        }
    }
}
