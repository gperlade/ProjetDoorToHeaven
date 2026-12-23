using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Tests du plan de la base : salles de départ, emplacements, placement, énergie et lits, anciennes sauvegardes, textes.</summary>
    public sealed class BaseLayoutTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void Cleanup()
        {
            foreach (Object asset in created)
            {
                Object.DestroyImmediate(asset);
            }
            created.Clear();
        }

        private RoomData Room(RoomType type, string name, int capacity, string label, int energy)
        {
            var data = ScriptableObject.CreateInstance<RoomData>();
            data.Configure(type, name, "Rôle de la salle.", capacity, label, energy, Color.gray, null);
            created.Add(data);
            return data;
        }

        [Test]
        public void StartingRooms_FitWithoutOverlap()
        {
            List<BaseRoomRecord> starting = BaseLayout.CreateStartingRooms();
            var placed = new List<BaseRoomRecord>();
            foreach (BaseRoomRecord room in starting)
            {
                Assert.IsTrue(BaseLayout.CanPlace(placed, room.type, room.floor, BaseLayout.StartingFloorCount, room.x, room.z),
                    $"{room.type} (étage {room.floor + 1}) doit pouvoir être placée.");
                placed.Add(room);
            }
            Assert.AreEqual(7, starting.Count);
            BaseRoomRecord computer = starting.Find(room => room.type == RoomType.Supercomputer);
            BaseRoomRecord generator = starting.Find(room => room.type == RoomType.Generator);
            Assert.AreEqual(generator.floor, computer.floor, "Le super-ordinateur de départ est à l'étage du générateur (étape 35).");
            Assert.AreEqual(1, Mathf.Abs(generator.x - computer.x) + Mathf.Abs(generator.z - computer.z), "Juste à côté du générateur.");
            Assert.AreEqual(2, starting.Find(room => room.type == RoomType.GateRoom).floor, "La porte est au dernier étage.");
            Assert.AreEqual(2, starting.Find(room => room.type == RoomType.CommandCenter).floor, "Le commandement est à côté de la porte.");
        }

        [Test]
        public void SlotKinds_CorridorElevatorStairsAndRooms()
        {
            List<BaseRoomRecord> rooms = BaseLayout.CreateStartingRooms();

            Assert.AreEqual(BaseSlotKind.Corridor, BaseLayout.GetSlotKind(rooms, 0, 0, BaseLayout.CorridorRow));
            Assert.AreEqual(BaseSlotKind.Elevator, BaseLayout.GetSlotKind(rooms, 1, BaseLayout.ElevatorColumn, BaseLayout.CorridorRow));
            Assert.AreEqual(BaseSlotKind.Stairs, BaseLayout.GetSlotKind(rooms, 2, BaseLayout.StairsColumn, BaseLayout.CorridorRow));
            Assert.AreEqual(BaseSlotKind.Room, BaseLayout.GetSlotKind(rooms, 2, 2, 4), "La salle de la porte (2 × 2) couvre aussi ce coin.");
            Assert.AreEqual(RoomType.GateRoom, BaseLayout.FindRoomAt(rooms, 2, 2, 4).type);
            Assert.AreEqual(RoomType.CommandCenter, BaseLayout.FindRoomAt(rooms, 2, 4, 3).type, "Le commandement (2 × 1) couvre 2 colonnes.");
            Assert.AreEqual(BaseSlotKind.Rock, BaseLayout.GetSlotKind(rooms, 1, 0, 0));
            Assert.IsNull(BaseLayout.FindRoomAt(rooms, 0, 2, 4), "Autre étage : rien.");
        }

        [Test]
        public void CanPlace_RefusesCorridorOverlapAndOutside()
        {
            List<BaseRoomRecord> rooms = BaseLayout.CreateStartingRooms();

            Assert.IsFalse(BaseLayout.CanPlace(rooms, RoomType.Armory, 1, 3, 0, BaseLayout.CorridorRow), "Couloir.");
            Assert.IsFalse(BaseLayout.CanPlace(rooms, RoomType.Armory, 0, 3, 2, 1), "Déjà la caserne.");
            Assert.IsFalse(BaseLayout.CanPlace(rooms, RoomType.GateRoom, 1, 3, 7, 3), "Dépasse de la grille.");
            Assert.IsFalse(BaseLayout.CanPlace(rooms, RoomType.GateRoom, 1, 3, 0, 1), "Une salle 2 × 2 en rangée 1 mordrait sur le couloir.");
            Assert.IsFalse(BaseLayout.CanPlace(rooms, RoomType.Armory, 3, 3, 0, 0), "Étage pas encore creusé.");
            Assert.IsTrue(BaseLayout.CanPlace(rooms, RoomType.GateRoom, 1, 3, 0, 0), "Rangées 0 et 1 libres à l'étage 2.");
        }

        [Test]
        public void EnergyAndBeds_FromRoomData()
        {
            var catalog = new Dictionary<RoomType, RoomData>
            {
                [RoomType.Barracks] = Room(RoomType.Barracks, "Caserne", 8, "lits", -2),
                [RoomType.Armory] = Room(RoomType.Armory, "Armurerie", 0, string.Empty, -2),
                [RoomType.Infirmary] = Room(RoomType.Infirmary, "Infirmerie", 2, "lits", -2),
                [RoomType.Generator] = Room(RoomType.Generator, "Générateur", 0, string.Empty, 14),
                [RoomType.GateRoom] = Room(RoomType.GateRoom, "Salle de la porte", 0, string.Empty, -4),
                [RoomType.CommandCenter] = Room(RoomType.CommandCenter, "Salle de commandement", 0, string.Empty, -1),
                [RoomType.Supercomputer] = Room(RoomType.Supercomputer, "Super-ordinateur", 0, string.Empty, -2)
            };
            List<BaseRoomRecord> rooms = BaseLayout.CreateStartingRooms();

            BaseRules.GetEnergy(rooms, type => catalog[type], out int produced, out int consumed);
            Assert.AreEqual("Énergie : 13 / 14", BaseRules.FormatEnergy(produced, consumed));
            int beds = BaseRules.GetCapacity(rooms, RoomType.Barracks, type => catalog[type]);
            Assert.AreEqual("Lits : 6 / 8", BaseRules.FormatBeds(6, beds));

            string details = BaseRules.FormatRoomDetails(catalog[RoomType.Barracks], rooms[0]);
            StringAssert.Contains("Taille : 1 × 1", details);
            StringAssert.Contains("Étage : 1", details);
            StringAssert.Contains("Capacité : 8 lits", details);
            StringAssert.Contains("Énergie consommée : 2", details);
            StringAssert.Contains("Énergie produite : 14", BaseRules.FormatRoomDetails(catalog[RoomType.Generator], rooms[3]));
            StringAssert.Contains("Taille : 2 × 2", BaseRules.FormatRoomDetails(catalog[RoomType.GateRoom], rooms[4]));
        }

        [Test]
        public void OldSave_GetsStartingBase()
        {
            // Sauvegarde de l'étape 26 : pas encore de salles ni d'étages.
            CampaignState old = JsonUtility.FromJson<CampaignState>("{\"version\":1,\"startYear\":2027,\"startMonth\":1,\"startDay\":1,\"budget\":1000000}");
            Assert.IsTrue(old.rooms == null || old.rooms.Count == 0);

            CampaignRules.EnsureBaseLayout(old);
            Assert.AreEqual(BaseLayout.StartingFloorCount, old.facility.floorCount);
            Assert.AreEqual(7, old.facility.rooms.Count);

            old.facility.rooms.RemoveAt(1);
            CampaignRules.EnsureBaseLayout(old);
            Assert.AreEqual(6, old.facility.rooms.Count, "Une base qui a déjà des salles n'est pas modifiée.");

            CampaignState copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(old));
            Assert.AreEqual(6, copy.facility.rooms.Count);
            Assert.AreEqual(RoomType.Infirmary, copy.facility.rooms[1].type, "Les salles sont sauvegardées.");
        }

        [Test]
        public void Step27Save_RoomsMovedIntoFacility()
        {
            // Sauvegarde de l'étape 27 : salles et étages rangés directement dans la campagne.
            CampaignState old = JsonUtility.FromJson<CampaignState>(
                "{\"version\":1,\"startYear\":2027,\"startMonth\":1,\"startDay\":1,\"budget\":900000,\"floorCount\":3," +
                "\"rooms\":[{\"type\":0,\"floor\":0,\"x\":2,\"z\":1},{\"type\":3,\"floor\":1,\"x\":5,\"z\":3}]}");

            CampaignRules.EnsureBaseLayout(old);
            Assert.AreEqual(3, old.facility.floorCount);
            Assert.AreEqual(2, old.facility.rooms.Count, "Les salles de la sauvegarde sont reprises, pas remplacées.");
            Assert.AreEqual(RoomType.Generator, old.facility.rooms[1].type);
            Assert.AreEqual(0, old.rooms.Count, "L'ancien format est vidé.");

            CampaignRules.EnsureBaseLayout(old);
            Assert.AreEqual(2, old.facility.rooms.Count, "Reprise une seule fois.");
        }

        [Test]
        public void Floors_TextAndLimits()
        {
            Assert.AreEqual("ÉTAGE 1 / 3", BaseLayout.FormatFloor(0, 3));
            Assert.AreEqual("ÉTAGE 3 / 3", BaseLayout.FormatFloor(2, 3));
            Assert.AreEqual(0, BaseLayout.ClampFloor(-1, 3));
            Assert.AreEqual(2, BaseLayout.ClampFloor(5, 3));
            Assert.AreEqual(new Vector2Int(2, 1), BaseLayout.GetRoomSize(RoomType.CommandCenter));
        }
    }
}
