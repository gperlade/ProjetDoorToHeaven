using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Salles voisines (étape 141) : qui touche qui, effets sur chaque salle, textes de la fiche et de la pose.</summary>
    public sealed class RoomNeighborsTests
    {
        private CampaignSettings settings;
        private CampaignState state;
        private TechnologyRules technology;

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            technology = settings.TechnologyRules;
            state = CampaignRules.CreateNew(settings);
            state.soldiers.ForEach(soldier => soldier.classId = "Class_Soldier"); // personne n'aide les salles
            // De l'énergie pour tout le monde, sans voisins : chacun à son étage.
            for (int floor = 10; floor < 14; floor++)
            {
                Add(RoomType.Generator, floor, 0, 0);
            }
        }

        private BaseRoomRecord Add(RoomType type, int floor, int column, int row)
        {
            var room = new BaseRoomRecord(type, floor, column, row);
            state.facility.rooms.Add(room);
            return room;
        }

        [Test]
        public void RoomsTouch_ByASide_OnTheSameFloor()
        {
            var room = new BaseRoomRecord(RoomType.Laboratory, 1, 4, 3);
            bool Touch(RoomType type, int floor, int column, int row)
            {
                var other = new BaseRoomRecord(type, floor, column, row);
                Assert.AreEqual(RoomNeighbors.Touch(room, other), RoomNeighbors.Touch(other, room), "dans les deux sens");
                return RoomNeighbors.Touch(room, other);
            }
            Assert.IsTrue(Touch(RoomType.Armory, 1, 5, 3));
            Assert.IsTrue(Touch(RoomType.Armory, 1, 4, 4));
            Assert.IsFalse(Touch(RoomType.Armory, 1, 5, 4), "un coin ne suffit pas");
            Assert.IsFalse(Touch(RoomType.Armory, 0, 4, 3), "un autre étage non plus");
            Assert.IsFalse(Touch(RoomType.Armory, 1, 6, 3));
            Assert.IsTrue(Touch(RoomType.GateRoom, 1, 2, 3), "une grande salle touche par toute sa longueur");
            Assert.IsTrue(Touch(RoomType.CommandCenter, 1, 2, 3));
            Assert.IsFalse(Touch(RoomType.CommandCenter, 1, 1, 3));
            Assert.IsFalse(RoomNeighbors.Touch(room, room));
        }

        [TestCase(RoomType.Laboratory, RoomType.Supercomputer)]
        [TestCase(RoomType.Workshop, RoomType.Armory)]
        [TestCase(RoomType.TrainingCenter, RoomType.Barracks)]
        public void AWellPlacedRoom_WorksTenPercentFaster(RoomType type, RoomType partner)
        {
            BaseRoomRecord room = Add(type, 5, 2, 1);
            int Rate() => type == RoomType.Workshop ? CampaignWorkshop.GetRate(state, technology)
                : CampaignResearch.GetRate(state, type == RoomType.Laboratory ? ResearchBranch.Laboratory : ResearchBranch.Training, technology);
            int before = Rate();
            Assert.Greater(before, 0);
            BaseRoomRecord neighbor = Add(partner, 5, 4, 1);
            Assert.AreEqual(before, Rate(), "une case les sépare");
            neighbor.x = 3;
            Assert.AreEqual(before + CampaignResearch.PointsPerHour * settings.StaffRules.NeighborPercent / 100, Rate());
            StringAssert.Contains(">Salle voisine : ", RoomNeighbors.FormatRoomStatus(state, room, settings.StaffRules, settings.FindRoom));
        }

        [Test]
        public void ANeighborWithoutEnergy_HelpsNobody()
        {
            BaseRoomRecord room = Add(RoomType.Workshop, 5, 2, 1);
            Add(RoomType.Armory, 5, 3, 1);
            Assert.AreEqual(1, RoomNeighbors.CountActive(state, RoomType.Workshop, settings.FindRoom));
            state.facility.rooms.RemoveAll(other => other.type == RoomType.Generator);
            Assert.AreEqual(0, RoomNeighbors.CountActive(state, RoomType.Workshop, settings.FindRoom));
            StringAssert.StartsWith("Salle voisine éteinte : armurerie", RoomNeighbors.FormatRoomStatus(state, room, settings.StaffRules, settings.FindRoom));
        }

        [Test]
        public void Generators_SideBySide_ProduceMore()
        {
            BaseRoomRecord first = state.facility.rooms.First(room => room.type == RoomType.Generator), second = Add(RoomType.Generator, first.floor, first.x - 1, first.z);
            BaseRoomRecord alone = state.facility.rooms.First(room => room.type == RoomType.Generator && room.floor == 12);
            CampaignResearch.RefreshGenerators(state, technology);
            Assert.AreEqual(settings.StaffRules.NeighborEnergy, first.extraEnergy);
            Assert.AreEqual(settings.StaffRules.NeighborEnergy, second.extraEnergy);
            Assert.AreEqual(0, alone.extraEnergy);
            first.specialist = true;
            CampaignResearch.RefreshGenerators(state, technology);
            Assert.AreEqual(settings.StaffRules.NeighborEnergy + settings.StaffRules.GeneratorEnergy, first.extraEnergy);
        }

        [Test]
        public void TheStartingComputer_IsWellPlaced_AndBeds_HealFaster()
        {
            Assert.AreEqual(1, RoomNeighbors.CountActive(state, RoomType.Supercomputer, settings.FindRoom), "à côté du générateur de départ");
            Assert.AreEqual(0, CampaignMedical.GetBedSpeed(state, settings.MedicalRules));
            BaseRoomRecord infirmary = state.facility.rooms.First(room => room.type == RoomType.Infirmary);
            Add(RoomType.Barracks, infirmary.floor, infirmary.x + 1, infirmary.z);
            Assert.AreEqual(settings.StaffRules.NeighborPercent, CampaignMedical.GetBedSpeed(state, settings.MedicalRules));
        }

        [Test]
        public void Placing_ShowsTheGain_ForTheRoom_AndForItsNeighbors()
        {
            BaseRoomRecord infirmary = state.facility.rooms.First(room => room.type == RoomType.Infirmary);
            BaseRoomRecord computer = state.facility.rooms.First(room => room.type == RoomType.Supercomputer);
            string Place(RoomType type, BaseRoomRecord besides) => RoomNeighbors.FormatPlacement(state.facility, type, besides.floor, besides.x + 1, besides.z,
                settings.StaffRules, settings.FindRoom);
            Assert.AreEqual("+10 % de vitesse à côté d'un super-ordinateur", Place(RoomType.Laboratory, computer));
            Assert.AreEqual("Infirmerie : +10 % de soins au lit", Place(RoomType.Barracks, infirmary));
            Assert.IsEmpty(Place(RoomType.Laboratory, infirmary));
            Assert.IsEmpty(Place(RoomType.Generator, computer), "il a déjà son générateur");
            // Un chantier compte déjà ; une salle en démolition ne compte plus.
            state.facility.projects.Add(new BaseProject { kind = ProjectKind.Room, roomType = RoomType.Armory, floor = 5, x = 2, z = 1 });
            Assert.IsNotEmpty(RoomNeighbors.FormatPlacement(state.facility, RoomType.Workshop, 5, 3, 1, settings.StaffRules, settings.FindRoom));
            state.facility.projects.Add(new BaseProject { kind = ProjectKind.Demolish, roomType = RoomType.Supercomputer, floor = computer.floor, x = computer.x, z = computer.z });
            Assert.IsEmpty(Place(RoomType.Laboratory, computer));
        }

        [Test]
        public void ZeroInTheSettings_HidesEverything()
        {
            var none = new StaffRules { NeighborPercent = 0, NeighborEnergy = 0 };
            Assert.IsEmpty(RoomNeighbors.FormatAdvice(RoomType.Laboratory, none));
            Assert.IsEmpty(RoomNeighbors.FormatAdvice(RoomType.Generator, none));
            Assert.IsEmpty(RoomNeighbors.FormatAdvice(RoomType.Barracks, settings.StaffRules), "une caserne aide, mais ne gagne rien");
            Assert.AreEqual("Mieux à côté de la salle de commandement : +10 % de vitesse", RoomNeighbors.FormatAdvice(RoomType.SecurityPost, settings.StaffRules));
            BaseRoomRecord computer = state.facility.rooms.First(room => room.type == RoomType.Supercomputer);
            Assert.IsEmpty(RoomNeighbors.FormatRoomStatus(state, computer, none, settings.FindRoom));
        }
    }
}
