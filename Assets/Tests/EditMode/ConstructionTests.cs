using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de la construction de la base (étape 28) : creusement, couloirs, salles, énergie, budget, salles uniques,
    /// avancement des chantiers avec le temps (base et mission), démolition, sauvegarde et textes.
    /// Base de départ, étage 1 (index 0) : caserne (2,1), armurerie (5,1), infirmerie (2,3), couloir sur la rangée 2.
    /// </summary>
    public sealed class ConstructionTests
    {
        private static readonly ConstructionPrices Prices = new ConstructionPrices(50000, 48, 25000, 24, 50, 6);

        private readonly List<Object> created = new List<Object>();
        private Dictionary<RoomType, RoomData> catalog;

        [SetUp]
        public void CreateCatalog()
        {
            catalog = new Dictionary<RoomType, RoomData>
            {
                [RoomType.Barracks] = Room(RoomType.Barracks, 8, -2, 150000, 5),
                [RoomType.Armory] = Room(RoomType.Armory, 0, -2, 120000, 4),
                [RoomType.Infirmary] = Room(RoomType.Infirmary, 2, -2, 180000, 6),
                [RoomType.Generator] = Room(RoomType.Generator, 0, 14, 200000, 6),
                [RoomType.GateRoom] = Room(RoomType.GateRoom, 0, -4, 0, 0),
                [RoomType.CommandCenter] = Room(RoomType.CommandCenter, 0, -1, 0, 0),
                [RoomType.Supercomputer] = Room(RoomType.Supercomputer, 0, -2, 160000, 5)
            };
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (Object asset in created)
            {
                Object.DestroyImmediate(asset);
            }
            created.Clear();
        }

        private RoomData Room(RoomType type, int capacity, int energy, long cost, int days)
        {
            var data = ScriptableObject.CreateInstance<RoomData>();
            data.Configure(type, type.ToString(), "Rôle.", capacity, "lits", energy, Color.gray, null);
            data.SetConstruction(cost, days);
            created.Add(data);
            return data;
        }

        private RoomData Find(RoomType type) => catalog[type];

        private static CampaignState NewState(long budget = 1000000)
        {
            return CampaignRules.CreateNew(budget, 2027, 1, 1, new List<(string, string)>());
        }

        /// <summary>Creuse un emplacement et attend la fin du chantier.</summary>
        private static void Excavate(CampaignState state, int floor, int column, int row)
        {
            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.TryDig(state, Prices, floor, column, row), $"Creuser ({column},{row})");
            CampaignRules.AdvanceHours(state, Prices.DigHours, null);
        }

        [Test]
        public void Dig_NeedsRockNextToOpenSpace()
        {
            CampaignState state = NewState();

            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.CheckDig(state, Prices, 0, 0, 1), "À côté du couloir.");
            Assert.AreEqual(ConstructionCheck.NotConnected, CampaignConstruction.CheckDig(state, Prices, 0, 0, 0), "Entouré de roche.");
            Assert.AreEqual(ConstructionCheck.NotRock, CampaignConstruction.CheckDig(state, Prices, 0, 2, 1), "La caserne.");
            Assert.AreEqual(ConstructionCheck.NotRock, CampaignConstruction.CheckDig(state, Prices, 0, 0, BaseLayout.CorridorRow), "Le couloir.");
            Assert.AreEqual(ConstructionCheck.OutsideBase, CampaignConstruction.CheckDig(state, Prices, 3, 0, 1), "4e étage : pas encore.");
            Assert.AreEqual(ConstructionCheck.OutsideBase, CampaignConstruction.CheckDig(state, Prices, 0, 8, 1), "Hors de la grille.");

            state.budget = 10000;
            Assert.AreEqual(ConstructionCheck.NotEnoughMoney, CampaignConstruction.CheckDig(state, Prices, 0, 0, 1));
        }

        [Test]
        public void Dig_CostsMoneyAndTakesTime()
        {
            CampaignState state = NewState();
            var completed = new List<BaseProject>();

            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.TryDig(state, Prices, 0, 0, 1));
            Assert.AreEqual(950000, state.budget, "Le prix est payé au lancement.");
            Assert.AreEqual(1, state.facility.projects.Count);
            Assert.AreEqual(ConstructionCheck.Busy, CampaignConstruction.CheckDig(state, Prices, 0, 0, 1), "Déjà en chantier.");

            CampaignRules.AdvanceHours(state, 47, completed);
            Assert.AreEqual(0, completed.Count, "Pas encore fini après 47 h.");
            Assert.AreEqual(BaseSlotKind.Rock, BaseLayout.GetSlotKind(state.facility, 0, 0, 1));

            CampaignRules.AdvanceHours(state, 1, completed);
            Assert.AreEqual(1, completed.Count);
            Assert.AreEqual(0, state.facility.projects.Count);
            Assert.AreEqual(BaseSlotKind.Excavated, BaseLayout.GetSlotKind(state.facility, 0, 0, 1));
            Assert.AreEqual(2, state.day, "2 jours ont passé.");
            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.CheckDig(state, Prices, 0, 0, 0), "À côté de l'emplacement creusé.");
        }

        [Test]
        public void Corridor_OnExcavatedSlotNextToCirculation()
        {
            CampaignState state = NewState();
            Assert.AreEqual(ConstructionCheck.NotExcavated, CampaignConstruction.CheckCorridor(state, Prices, 0, 0, 1), "Roche : creuser d'abord.");

            Excavate(state, 0, 0, 1);
            Excavate(state, 0, 0, 0);
            Assert.AreEqual(ConstructionCheck.NotNextToCorridor, CampaignConstruction.CheckCorridor(state, Prices, 0, 0, 0));

            long before = state.budget;
            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.TryCorridor(state, Prices, 0, 0, 1));
            Assert.AreEqual(before - 25000, state.budget);
            CampaignRules.AdvanceHours(state, Prices.CorridorHours, null);
            Assert.AreEqual(BaseSlotKind.Corridor, BaseLayout.GetSlotKind(state.facility, 0, 0, 1));
            Assert.IsFalse(state.facility.IsExcavated(0, 0, 1), "L'emplacement n'est plus « vide ».");
            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.CheckCorridor(state, Prices, 0, 0, 0), "Le nouveau couloir prolonge la circulation.");
        }

        [Test]
        public void Room_NeedsCorridorAndEnergy()
        {
            CampaignState state = NewState();
            Excavate(state, 0, 0, 1);
            Excavate(state, 0, 0, 0);

            Assert.AreEqual(ConstructionCheck.NotNextToCorridor,
                CampaignConstruction.CheckRoom(state, Find(RoomType.Generator), Find, 0, 0, 0), "Ne touche pas de couloir.");
            // Énergie de départ : 11 consommés sur 12. Une caserne (−2) dépasserait.
            Assert.AreEqual(ConstructionCheck.NotEnoughEnergy, CampaignConstruction.CheckRoom(state, Find(RoomType.Barracks), Find, 0, 0, 1));

            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.TryRoom(state, Find(RoomType.Generator), Find, 0, 0, 1), "Le générateur passe toujours.");
            Assert.AreEqual(1000000 - 2 * 50000 - 200000, state.budget, "Creusements (2 × 50 000) et générateur (200 000).");

            Excavate(state, 1, 0, 1);
            Assert.AreEqual(ConstructionCheck.NotEnoughEnergy, CampaignConstruction.CheckRoom(state, Find(RoomType.Barracks), Find, 1, 0, 1),
                "Le générateur en chantier ne produit pas encore.");

            CampaignRules.AdvanceHours(state, 6 * BaseConstruction.HoursPerDay, null);
            Assert.AreEqual(RoomType.Generator, BaseLayout.FindRoomAt(state.facility.rooms, 0, 0, 1).type);
            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.CheckRoom(state, Find(RoomType.Barracks), Find, 1, 0, 1));
        }

        [Test]
        public void Room_UniqueBudgetAndSameTypeTwice()
        {
            CampaignState state = NewState();
            Excavate(state, 0, 0, 1);
            Excavate(state, 0, 1, 1);

            Assert.AreEqual(ConstructionCheck.UniqueRoom, CampaignConstruction.CheckRoom(state, Find(RoomType.CommandCenter), Find, 0, 0, 1));

            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.TryRoom(state, Find(RoomType.Generator), Find, 0, 0, 1));
            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.CheckRoom(state, Find(RoomType.Generator), Find, 0, 1, 1),
                "La même salle peut être construite plusieurs fois.");

            state.budget = 1000;
            Assert.AreEqual(ConstructionCheck.NotEnoughMoney, CampaignConstruction.CheckRoom(state, Find(RoomType.Generator), Find, 0, 1, 1));
            Assert.AreEqual(ConstructionCheck.NotEnoughMoney, CampaignConstruction.TryRoom(state, Find(RoomType.Generator), Find, 0, 1, 1));
            Assert.AreEqual(1000, state.budget, "Un refus ne coûte rien.");
            Assert.AreEqual(1, state.facility.projects.Count);
        }

        [Test]
        public void Demolish_TakesSixHoursThenRefundsHalf()
        {
            CampaignState state = NewState();
            BaseRoomRecord barracks = BaseLayout.FindRoomAt(state.facility.rooms, 0, 2, 1);
            BaseRoomRecord gate = state.facility.rooms.Find(room => room.type == RoomType.GateRoom);
            var completed = new List<BaseProject>();

            Assert.AreEqual(ConstructionCheck.Protected, CampaignConstruction.TryDemolish(state, gate, Find(RoomType.GateRoom), Prices));
            Assert.AreEqual(0, state.facility.projects.Count);

            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.TryDemolish(state, barracks, Find(RoomType.Barracks), Prices));
            Assert.AreEqual(1000000, state.budget, "Rien n'est rendu au lancement.");
            Assert.AreEqual(7, state.facility.rooms.Count, "La salle reste en place pendant la démolition.");
            Assert.AreEqual(ConstructionCheck.Busy, CampaignConstruction.TryDemolish(state, barracks, Find(RoomType.Barracks), Prices), "Déjà en démolition.");
            Assert.AreEqual(ConstructionCheck.NotExcavated, CampaignConstruction.CheckCorridor(state, Prices, 0, 2, 1), "Emplacement encore occupé par la salle.");

            CampaignRules.AdvanceHours(state, 5, completed);
            Assert.AreEqual(0, completed.Count, "Pas finie après 5 h.");
            Assert.AreEqual(1000000, state.budget);

            CampaignRules.AdvanceHours(state, 1, completed);
            Assert.AreEqual(1, completed.Count);
            Assert.AreEqual(ProjectKind.Demolish, completed[0].kind);
            Assert.AreEqual(1075000, state.budget, "50 % de 150 000 $ rendus à la fin.");
            Assert.AreEqual(6, state.facility.rooms.Count);
            Assert.AreEqual(BaseSlotKind.Excavated, BaseLayout.GetSlotKind(state.facility, 0, 2, 1), "On peut reconstruire à la place.");
            Assert.AreEqual("6 h", BaseConstruction.FormatDuration(Prices.DemolishHours));
        }

        [Test]
        public void Room_SameTypeNeighbourGivesAccess()
        {
            CampaignState state = NewState();
            // Étage 1 : (2,0) touche la caserne (2,1), pas le couloir.
            Excavate(state, 0, 2, 0);
            Assert.AreEqual(ConstructionCheck.NotNextToCorridor, CampaignConstruction.CheckRoom(state, Find(RoomType.Armory), Find, 0, 2, 0),
                "Une armurerie ne communique pas avec la caserne.");
            Assert.AreEqual(ConstructionCheck.NotEnoughEnergy, CampaignConstruction.CheckRoom(state, Find(RoomType.Barracks), Find, 0, 2, 0),
                "Une caserne collée à la caserne a son accès (refusée ici seulement pour l'énergie).");

            // Une salle en chantier compte aussi : deux générateurs côte à côte, le second loin du couloir.
            Excavate(state, 0, 0, 1);
            Excavate(state, 0, 0, 0);
            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.TryRoom(state, Find(RoomType.Generator), Find, 0, 0, 1));
            Assert.AreEqual(ConstructionCheck.Ok, CampaignConstruction.CheckRoom(state, Find(RoomType.Generator), Find, 0, 0, 0));
            Assert.AreEqual(ConstructionCheck.NotNextToCorridor, CampaignConstruction.CheckRoom(state, Find(RoomType.Armory), Find, 0, 0, 0));
            Assert.AreEqual("Doit toucher un couloir ou une salle du même type", BaseConstruction.FormatCheck(ConstructionCheck.NotNextToCorridor));
        }

        [Test]
        public void Energy_ShortageDisablesRoomsInOrder()
        {
            List<BaseRoomRecord> rooms = BaseLayout.CreateStartingRooms();
            var disabled = new List<BaseRoomRecord>();

            BaseRules.GetDisabledRooms(rooms, Find, disabled);
            Assert.AreEqual(0, disabled.Count, "13 / 14 : tout fonctionne.");

            // Générateur à 10 : 13 consommés, il faut en couper 3 → infirmerie (−2) puis armurerie (−2).
            catalog[RoomType.Generator] = Room(RoomType.Generator, 0, 10, 200000, 6);
            BaseRules.GetDisabledRooms(rooms, Find, disabled);
            CollectionAssert.AreEqual(new[] { RoomType.Infirmary, RoomType.Armory }, disabled.ConvertAll(room => room.type));
            Assert.AreEqual(8, BaseRules.GetActiveCapacity(rooms, RoomType.Barracks, Find, disabled), "La caserne fonctionne encore.");

            // Générateur à 4 : infirmerie, armurerie, caserne, super-ordinateur (étape 35), commandement ; la porte reste.
            catalog[RoomType.Generator] = Room(RoomType.Generator, 0, 4, 200000, 6);
            BaseRules.GetDisabledRooms(rooms, Find, disabled);
            CollectionAssert.AreEqual(new[] { RoomType.Infirmary, RoomType.Armory, RoomType.Barracks, RoomType.Supercomputer, RoomType.CommandCenter },
                disabled.ConvertAll(room => room.type));
            Assert.AreEqual(0, BaseRules.GetActiveCapacity(rooms, RoomType.Barracks, Find, disabled), "Caserne désactivée : plus de lits.");
            Assert.IsTrue(BaseRules.HasActiveRoom(rooms, RoomType.GateRoom, disabled));

            // Sans générateur : tout s'arrête, la porte en dernier.
            rooms.RemoveAll(room => room.type == RoomType.Generator);
            BaseRules.GetDisabledRooms(rooms, Find, disabled);
            Assert.AreEqual(RoomType.GateRoom, disabled[disabled.Count - 1].type);
            Assert.IsFalse(BaseRules.HasActiveRoom(rooms, RoomType.GateRoom, disabled), "Plus de départ en mission.");
            Assert.AreEqual("<color=#FF7F6E>(6 salles désactivées)</color>", BaseRules.FormatShortage(disabled.Count));
        }

        [Test]
        public void Energy_LastBuiltRoomOfATypeStopsFirst()
        {
            List<BaseRoomRecord> rooms = BaseLayout.CreateStartingRooms();
            var extraBarracks = new BaseRoomRecord(RoomType.Barracks, 1, 0, 1);
            rooms.Add(extraBarracks);
            var disabled = new List<BaseRoomRecord>();

            // 15 consommés, générateur à 10 : infirmerie, armurerie, puis la caserne construite en dernier.
            catalog[RoomType.Generator] = Room(RoomType.Generator, 0, 10, 200000, 6);
            BaseRules.GetDisabledRooms(rooms, Find, disabled);
            Assert.AreEqual(3, disabled.Count);
            Assert.AreSame(extraBarracks, disabled[2]);
            Assert.AreEqual(8, BaseRules.GetActiveCapacity(rooms, RoomType.Barracks, Find, disabled), "La première caserne garde ses lits.");
        }

        [Test]
        public void Mission_SitesKeepProgressing()
        {
            CampaignState state = NewState();
            CampaignConstruction.TryDig(state, Prices, 0, 0, 1);

            var report = new MissionReport { victory = true, turns = 3 };
            CampaignRules.ApplyMissionResult(state, report, 2);
            Assert.AreEqual(2, state.day);
            Assert.AreEqual(BaseSlotKind.Excavated, BaseLayout.GetSlotKind(state.facility, 0, 0, 1), "Le creusement s'est terminé pendant la mission.");
        }

        [Test]
        public void Time_HoursRollIntoDays()
        {
            CampaignState state = NewState();
            CampaignRules.AdvanceHours(state, 30, null);
            Assert.AreEqual(1, state.day);
            Assert.AreEqual(6, state.hour);
            Assert.AreEqual("2 janvier 2027", CampaignRules.FormatDate(state.CurrentDate));
            Assert.AreEqual("6 h 00", CampaignRules.FormatTime(state.CurrentDate));
        }

        [Test]
        public void Save_KeepsSitesAndExcavatedSlots()
        {
            CampaignState state = NewState();
            Excavate(state, 0, 0, 1);
            CampaignConstruction.TryRoom(state, Find(RoomType.Generator), Find, 0, 0, 1);
            CampaignRules.AdvanceHours(state, 5, null);

            CampaignState copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            CampaignRules.EnsureBaseLayout(copy);
            Assert.AreEqual(1, copy.facility.projects.Count);
            Assert.AreEqual(ProjectKind.Room, copy.facility.projects[0].kind);
            Assert.AreEqual(RoomType.Generator, copy.facility.projects[0].roomType);
            Assert.AreEqual(6 * 24 - 5, copy.facility.projects[0].hoursRemaining);
            Assert.IsTrue(copy.facility.IsExcavated(0, 0, 1), "Encore creusé tant que la salle n'est pas finie.");
            Assert.AreEqual(state.hour, copy.hour);
        }

        [Test]
        public void Texts_DurationsAndLists()
        {
            Assert.AreEqual("2 j", BaseConstruction.FormatDuration(48));
            Assert.AreEqual("1 j 5 h", BaseConstruction.FormatDuration(29));
            Assert.AreEqual("5 h", BaseConstruction.FormatDuration(5));
            Assert.AreEqual("Doit toucher un couloir ou une salle du même type", BaseConstruction.FormatCheck(ConstructionCheck.NotNextToCorridor));
            Assert.AreEqual("Générateur — 200 000 $ — 6 j — énergie +12",
                BuildMenuHud.FormatRoomEntry(Room(RoomType.Generator, 0, 12, 200000, 6)).Replace("Generator", "Générateur"));

            var projects = new List<BaseProject> { new BaseProject { kind = ProjectKind.Dig, floor = 1, totalHours = 48, hoursRemaining = 29 } };
            Assert.AreEqual("Creusement — étage 2 — 1 j 5 h", ProjectsHud.FormatProjects(projects, project => "Creusement"));
            Assert.AreEqual("Aucun chantier.", ProjectsHud.FormatProjects(new List<BaseProject>(), null));
        }
    }
}
