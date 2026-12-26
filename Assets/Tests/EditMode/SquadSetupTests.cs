using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using NUnit.Framework;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Préparation rapide de l'équipe (étape 92) : compléter, relever les fatigués, meilleur équipement que la base possède.
    /// Catalogue : fusil (2–4) et fusil au naquadah (3–5), pistolet (2–3) et zat (particulier), gilet (1) et trinium (2), grenade.
    /// </summary>
    public sealed class SquadSetupTests
    {
        private const string Rifle = "Rifle", GoodRifle = "GoodRifle", Pistol = "Pistol", GoodPistol = "GoodPistol", Zat = "Zat";
        private const string Vest = "Vest", GoodVest = "GoodVest", Grenade = "Grenade";
        private static readonly FatigueRules Fatigue = new FatigueRules();

        private static ArmoryRules Rules() => new ArmoryRules(new List<ArmoryOffer>
            {
                new ArmoryOffer(Rifle, EquipmentSlot.Weapon, "Fusil", 100, 0, WeaponCategory.Rifle, string.Empty, 70),
                new ArmoryOffer(GoodRifle, EquipmentSlot.Weapon, "Fusil au naquadah", 0, 0, WeaponCategory.Rifle, string.Empty, 95),
                new ArmoryOffer(Pistol, EquipmentSlot.Weapon, "Pistolet", 100, 0, WeaponCategory.Sidearm, string.Empty, 60),
                new ArmoryOffer(GoodPistol, EquipmentSlot.Weapon, "Pistolet au naquadah", 0, 0, WeaponCategory.Sidearm, string.Empty, 85),
                new ArmoryOffer(Zat, EquipmentSlot.Weapon, "Zat", 0, 0, WeaponCategory.Sidearm, string.Empty),
                new ArmoryOffer(Vest, EquipmentSlot.Armor, "Gilet", 100, 0, default, string.Empty, 1),
                new ArmoryOffer(GoodVest, EquipmentSlot.Armor, "Gilet au trinium", 0, 0, default, string.Empty, 2),
                new ArmoryOffer(Grenade, EquipmentSlot.Item, "Grenade", 100, 0, default, string.Empty)
            },
            classId => new[] { WeaponCategory.Rifle, WeaponCategory.Sidearm }, classId => Rifle, classId => string.Empty, Grenade, 3, classId => Pistol);

        /// <summary>Équipe de 3 : Alpha et Bravo (Soldats) y sont, la troisième place est libre. Charlie (Soldat), Delta (Médecin), Echo (Soldat) attendent.</summary>
        private static CampaignState NewState()
        {
            CampaignState state = CampaignRules.CreateNew(1000, 2027, 1, 1, new List<(string, string)>
            {
                ("Alpha", "Soldat"), ("Bravo", "Soldat"), ("Charlie", "Soldat"), ("Delta", "Médecin"), ("Echo", "Soldat")
            });
            CampaignArmory.EnsureArmory(state, Rules());
            CampaignArmory.EnsureSquad(state, 3);
            CampaignArmory.ClearSlot(state, 2);
            foreach (SoldierRecord soldier in state.soldiers)
            {
                soldier.itemId = Grenade;
            }
            return state;
        }

        private static SoldierRecord Find(CampaignState state, string name) => state.soldiers.Find(soldier => soldier.name == name);

        private static void Tire(CampaignState state, string name, int days) => Find(state, name).fatigueHours = days * BaseConstruction.HoursPerDay;

        private static string Squad(CampaignState state)
        {
            var names = new List<string>();
            foreach (int id in state.squadSlots)
            {
                names.Add(id == 0 ? "-" : state.FindSoldier(id).name);
            }
            return string.Join(" ", names);
        }

        [Test]
        public void AFreeSlot_GoesToAMissingClass_ThenToTheRank()
        {
            CampaignState state = NewState();
            Assert.AreEqual(SquadHelp.Complete, CampaignSquadSetup.GetHelp(state, Fatigue));
            CampaignSquadSetup.Apply(state, Fatigue);
            Assert.AreEqual("Alpha Bravo Delta", Squad(state), "Le seul Médecin d'abord, à grade égal.");

            state = NewState();
            Find(state, "Echo").rank = 2;
            List<SquadChange> changes = CampaignSquadSetup.Apply(state, Fatigue);
            Assert.AreEqual("Alpha Bravo Echo", Squad(state), "Deux grades de plus comptent davantage.");
            Assert.AreEqual("Dans l'équipe : Echo.", CampaignSquadSetup.FormatChanges(changes));
            Assert.AreEqual(SquadHelp.None, CampaignSquadSetup.GetHelp(state, Fatigue), "Équipe pleine et reposée : rien à faire.");
        }

        [Test]
        public void TiredSoldiers_ComeLast_AndExhaustedOnesStayAtTheBase()
        {
            CampaignState state = NewState();
            Tire(state, "Delta", 12);
            Tire(state, "Charlie", 20);
            CampaignSquadSetup.Apply(state, Fatigue);
            Assert.AreEqual("Alpha Bravo Echo", Squad(state));

            state = NewState();
            foreach (string name in new[] { "Charlie", "Delta", "Echo" })
            {
                Tire(state, name, 20);
            }
            Assert.AreEqual(SquadHelp.None, CampaignSquadSetup.GetHelp(state, Fatigue));
            Assert.AreEqual(SquadHelp.Complete, CampaignSquadSetup.GetHelp(state, Fatigue, true), "Défense de la base : tout le monde se bat.");
        }

        [Test]
        public void WhenTheSquadIsFull_RestedSoldiersReplaceTheTiredOnes()
        {
            CampaignState state = NewState();
            CampaignArmory.AssignToSlot(state, 2, Find(state, "Charlie").id);
            Assert.AreEqual(SquadHelp.None, CampaignSquadSetup.GetHelp(state, Fatigue));
            Tire(state, "Alpha", 10);
            Tire(state, "Bravo", 20);
            Tire(state, "Echo", 9);
            Assert.AreEqual(SquadHelp.Relieve, CampaignSquadSetup.GetHelp(state, Fatigue));

            List<SquadChange> changes = CampaignSquadSetup.Apply(state, Fatigue);
            Assert.AreEqual("Alpha Delta Charlie", Squad(state), "Un seul soldat reposé : il prend la place du plus fatigué.");
            Assert.AreEqual("Relève : Delta pour Bravo.", CampaignSquadSetup.FormatChanges(changes));
            Assert.AreEqual(SquadHelp.None, CampaignSquadSetup.GetHelp(state, Fatigue));
        }

        [Test]
        public void AWoundedSoldier_IsNeverChosen()
        {
            CampaignState state = NewState();
            foreach (string name in new[] { "Charlie", "Delta", "Echo" })
            {
                Find(state, name).status = SoldierStatus.Wounded;
            }
            Assert.AreEqual(SquadHelp.None, CampaignSquadSetup.GetHelp(state, Fatigue));
            Assert.IsEmpty(CampaignSquadSetup.Apply(state, Fatigue));
        }

        [Test]
        public void TheBestGear_ComesFromTheStock_ThenFromThoseWhoStay()
        {
            CampaignState state = NewState();
            ArmoryRules rules = Rules();
            Assert.IsFalse(CampaignSquadSetup.HasBetterGear(state, rules));
            CampaignArmory.AddStock(state, GoodRifle, 1);
            CampaignArmory.AddStock(state, Vest, 1);
            Find(state, "Echo").armorId = GoodVest;
            Assert.IsTrue(CampaignSquadSetup.HasBetterGear(state, rules));

            int changed = CampaignSquadSetup.EquipBest(state, rules, true, out int borrowed);
            SoldierRecord alpha = Find(state, "Alpha"), bravo = Find(state, "Bravo"), echo = Find(state, "Echo");
            Assert.AreEqual(GoodRifle, alpha.weaponId);
            Assert.AreEqual(GoodVest, alpha.armorId);
            Assert.AreEqual(string.Empty, echo.armorId, "L'échange : Alpha n'avait pas d'armure.");
            Assert.AreEqual(Rifle, bravo.weaponId);
            Assert.AreEqual(Vest, bravo.armorId);
            Assert.AreEqual(1, CampaignArmory.GetStock(state, Rifle), "L'ancien fusil retourne en stock.");
            Assert.AreEqual(3, changed);
            Assert.AreEqual(1, borrowed);
            Assert.AreEqual("3 objets changés, dont 1 échangé avec un soldat qui reste à la base.", CampaignSquadSetup.FormatGear(changed, borrowed));
            Assert.IsFalse(CampaignSquadSetup.HasBetterGear(state, rules));
        }

        [Test]
        public void ASpecialWeapon_IsKept_AndNothingChangesWithoutTheArmory()
        {
            CampaignState state = NewState();
            ArmoryRules rules = Rules();
            Find(state, "Alpha").sidearmId = Zat;
            Find(state, "Bravo").itemId = string.Empty;
            CampaignArmory.AddStock(state, GoodPistol, 2);
            CampaignArmory.AddStock(state, Grenade, 1);
            Assert.AreEqual(0, CampaignSquadSetup.EquipBest(state, rules, false, out _), "Pas d'armurerie active.");

            Assert.AreEqual(2, CampaignSquadSetup.EquipBest(state, rules, true, out int borrowed));
            Assert.AreEqual(0, borrowed);
            Assert.AreEqual(Zat, Find(state, "Alpha").sidearmId, "Le zat n'est pas remplacé.");
            Assert.AreEqual(GoodPistol, Find(state, "Bravo").sidearmId);
            Assert.AreEqual(Grenade, Find(state, "Bravo").itemId);
        }

        [Test]
        public void ASoldierInExpedition_KeepsTheirGear()
        {
            CampaignState state = NewState();
            Find(state, "Echo").armorId = GoodVest;
            Find(state, "Echo").status = SoldierStatus.Away;
            Assert.IsFalse(CampaignSquadSetup.HasBetterGear(state, Rules()));
        }
    }
}
