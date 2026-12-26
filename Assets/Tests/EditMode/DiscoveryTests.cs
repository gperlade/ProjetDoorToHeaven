using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de la découverte des adresses (étape 35) : super-ordinateur de départ, une adresse tous les 10 jours avec un
    /// super-ordinateur, plus vite avec plusieurs, calcul arrêté faute d'énergie, adresses nouvelles et valides,
    /// adresses trouvées pendant une mission, ancienne sauvegarde, liste de la porte, textes, réglages et données du projet.
    /// </summary>
    public sealed class DiscoveryTests
    {
        private readonly List<Object> created = new List<Object>();
        private Dictionary<RoomType, RoomData> catalog;

        [SetUp]
        public void CreateCatalog()
        {
            catalog = new Dictionary<RoomType, RoomData>
            {
                [RoomType.Barracks] = Room(RoomType.Barracks, -2),
                [RoomType.Armory] = Room(RoomType.Armory, -2),
                [RoomType.Infirmary] = Room(RoomType.Infirmary, -2),
                [RoomType.Generator] = Room(RoomType.Generator, 14),
                [RoomType.GateRoom] = Room(RoomType.GateRoom, -4),
                [RoomType.CommandCenter] = Room(RoomType.CommandCenter, -1),
                [RoomType.Supercomputer] = Room(RoomType.Supercomputer, -2)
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

        private RoomData Room(RoomType type, int energy)
        {
            var data = ScriptableObject.CreateInstance<RoomData>();
            data.Configure(type, type.ToString(), "Rôle.", 0, string.Empty, energy, Color.gray, null);
            created.Add(data);
            return data;
        }

        private DiscoveryRules Rules(IReadOnlyList<IGateDestination> fixedDestinations = null) =>
            new DiscoveryRules(240, type => catalog[type], null, null, fixedDestinations);

        private static CampaignState NewState()
        {
            return CampaignRules.CreateNew(1000000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Soldier") });
        }

        [Test]
        public void OneComputer_AnAddressEveryTenDays()
        {
            CampaignState state = NewState();
            DiscoveryRules rules = Rules();
            var found = new List<DiscoveredAddress>();
            Assert.AreEqual(1, CampaignDiscovery.CountActiveComputers(state, rules), "La base de départ a un super-ordinateur.");

            CampaignRules.AdvanceHours(state, 239, null, null, null, null, null, rules, found);
            Assert.AreEqual(0, found.Count, "Pas encore : il faut 240 heures.");
            Assert.AreEqual(1, CampaignDiscovery.GetRemainingHours(state, rules));

            CampaignRules.AdvanceHours(state, 1, null, null, null, null, null, rules, found);
            Assert.AreEqual(1, found.Count, "10 jours : une adresse.");
            Assert.AreEqual(1, state.discoveredAddresses.Count, "Elle est gardée dans la partie.");
            Assert.AreEqual(0, state.discoveryPoints, "La jauge repart de zéro.");
            Assert.AreEqual(240, CampaignDiscovery.GetRemainingHours(state, rules));

            DiscoveredAddress address = found[0];
            Assert.IsTrue(GateGlyphs.IsValidDesignation(address.designation), address.designation);
            Assert.AreEqual(GateAddressCheck.Ok, GateGlyphs.CheckAddress(address.address));
            StringAssert.EndsWith(".", address.description);
            Assert.AreEqual(10, address.discoveredDay);
        }

        [Test]
        public void HealthyHelpers_SpeedUpTheComputers()
        {
            CampaignState state = CampaignRules.CreateNew(1000000, 2027, 1, 1,
                new List<(string, string)> { ("Alpha", "Scientist"), ("Bravo", "Archaeologist"), ("Charlie", "Soldier") });
            DiscoveryRules rules = Rules();
            Assert.AreEqual(240, CampaignDiscovery.GetHoursPerAddress(state, rules), "sans réglage, personne n'aide");
            rules.HelperClassIds = new[] { "Scientist", "Archaeologist" };
            rules.HelperBonusPercent = 10;
            Assert.AreEqual(20, CampaignDiscovery.GetHelpPercent(state, rules));
            Assert.AreEqual(200, CampaignDiscovery.GetHoursPerAddress(state, rules));
            StringAssert.Contains("+20 %", CampaignDiscovery.FormatRoomStatus(state, rules));
            state.soldiers[1].status = SoldierStatus.Away;
            Assert.AreEqual(10, CampaignDiscovery.GetHelpPercent(state, rules), "en expédition, il n'aide plus");
            rules.MaxHelpers = 0;
            Assert.AreEqual(240, CampaignDiscovery.GetHoursPerAddress(state, rules));
            StringAssert.DoesNotContain("vitesse", CampaignDiscovery.FormatRoomStatus(state, rules));
        }

        [Test]
        public void ProjectSettings_GiveEachClassItsRoom()
        {
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            CollectionAssert.AreEquivalent(new[] { "Class_Scientifique", "Class_Archeologue" }, settings.DiscoveryRules.HelperClassIds);
            Assert.AreEqual("Class_Jaffa", settings.TechnologyRules.TrainerClassId);
        }

        [Test]
        public void MoreComputers_FasterAndRemainingTime()
        {
            CampaignState state = NewState();
            DiscoveryRules rules = Rules();
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Supercomputer, 1, 0, 1));
            Assert.AreEqual(2, CampaignDiscovery.CountActiveComputers(state, rules));
            Assert.AreEqual(120, CampaignDiscovery.GetRemainingHours(state, rules), "2 super-ordinateurs : 2 fois plus vite.");
            Assert.AreEqual("Recherche d'adresse (2 super-ordinateurs) — 5 j", CampaignDiscovery.FormatProgressLine(state, rules));

            var found = new List<DiscoveredAddress>();
            CampaignDiscovery.Progress(state, 240, rules, found, new System.Random(1));
            Assert.AreEqual(2, found.Count, "10 jours avec 2 super-ordinateurs : 2 adresses.");
            Assert.AreNotEqual(found[0].designation, found[1].designation);
        }

        [Test]
        public void NoEnergy_CalculationStopsButIsKept()
        {
            CampaignState state = NewState();
            DiscoveryRules rules = Rules();
            CampaignDiscovery.Progress(state, 100, rules);
            Assert.AreEqual(100, state.discoveryPoints);
            Assert.AreEqual("Recherche d'adresse — 5 j 20 h", CampaignDiscovery.FormatProgressLine(state, rules));

            // Générateur à 6 : 13 consommés ; infirmerie, armurerie, caserne, puis le super-ordinateur s'arrêtent.
            catalog[RoomType.Generator] = Room(RoomType.Generator, 6);
            Assert.AreEqual(0, CampaignDiscovery.CountActiveComputers(state, rules));
            CampaignDiscovery.Progress(state, 500, rules);
            Assert.AreEqual(100, state.discoveryPoints, "Calcul arrêté, mais pas perdu.");
            Assert.AreEqual(-1, CampaignDiscovery.GetRemainingHours(state, rules));
            Assert.AreEqual("Recherche d'adresse : arrêtée (super-ordinateur désactivé)", CampaignDiscovery.FormatProgressLine(state, rules));
            StringAssert.Contains("calcul arrêté", CampaignDiscovery.FormatRoomStatus(state, rules));

            state.facility.rooms.RemoveAll(room => room.type == RoomType.Supercomputer);
            Assert.AreEqual(string.Empty, CampaignDiscovery.FormatProgressLine(state, rules), "Sans super-ordinateur : pas de ligne.");
        }

        [Test]
        public void Addresses_NewAndValid()
        {
            var known = ScriptableObject.CreateInstance<GateDestination>();
            known.Configure("G3X-219", "Connue.", new[] { 30, 12, 25, 4, 33, 17 }, string.Empty);
            created.Add(known);
            CampaignState state = NewState();
            DiscoveryRules rules = Rules(new IGateDestination[] { known });
            var random = new System.Random(7);
            var designations = new HashSet<string> { "G3X-219" };

            for (int i = 0; i < 60; i++)
            {
                DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, rules, random);
                state.discoveredAddresses.Add(address);
                Assert.IsTrue(designations.Add(address.designation), "Désignation déjà connue : " + address.designation);
                Assert.IsTrue(GateGlyphs.IsValidDesignation(address.designation), address.designation);
                Assert.AreEqual(GateAddressCheck.Ok, GateGlyphs.CheckAddress(address.address), address.designation);
                Assert.IsNotEmpty(address.description);
            }
        }

        [Test]
        public void Mission_AddressFoundDuringTheMissionIsReported()
        {
            CampaignState state = NewState();
            DiscoveryRules rules = Rules();
            var report = new MissionReport { victory = true, turns = 5 };
            report.sentSoldierIds.Add(state.soldiers[0].id);

            CampaignRules.ApplyMissionResult(state, report, 10, null, null, null, rules);
            Assert.AreEqual(1, report.discoveredAddresses.Count, "10 jours de mission : une adresse trouvée.");
            Assert.AreEqual(state.discoveredAddresses[0].designation, report.discoveredAddresses[0]);
            StringAssert.Contains($"Nouvelle adresse : {report.discoveredAddresses[0]} (fenêtre de la porte)",
                MissionReportText.FormatBody(state, report, null));
        }

        [Test]
        public void OldSave_GetsTheStartingComputerOnce()
        {
            CampaignState state = NewState();
            state.facility.rooms.RemoveAll(room => room.type == RoomType.Supercomputer);
            CampaignState old = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            old.discoveryInitialized = false; // sauvegarde d'avant l'étape 35

            CampaignDiscovery.EnsureDiscovery(old);
            BaseRoomRecord computer = old.facility.rooms.Find(room => room.type == RoomType.Supercomputer);
            Assert.IsNotNull(computer, "Le super-ordinateur de départ est donné.");
            Assert.AreEqual(BaseLayout.StartingSupercomputerFloor, computer.floor);
            Assert.AreEqual(BaseLayout.StartingSupercomputerColumn, computer.x);

            old.facility.rooms.Remove(computer);
            CampaignDiscovery.EnsureDiscovery(old);
            Assert.IsFalse(old.facility.rooms.Exists(room => room.type == RoomType.Supercomputer), "Donné une seule fois (démoli ensuite : pas rendu).");

            // Emplacement déjà pris par une autre salle : rien n'est ajouté.
            CampaignState busy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            busy.discoveryInitialized = false;
            busy.facility.rooms.Add(new BaseRoomRecord(RoomType.Barracks, BaseLayout.StartingSupercomputerFloor,
                BaseLayout.StartingSupercomputerColumn, BaseLayout.StartingSupercomputerRow));
            CampaignDiscovery.EnsureDiscovery(busy);
            Assert.IsFalse(busy.facility.rooms.Exists(room => room.type == RoomType.Supercomputer));
        }

        [Test]
        public void GateList_FixedThenDiscovered_AndSaved()
        {
            var known = ScriptableObject.CreateInstance<GateDestination>();
            known.Configure("G3X-219", "Connue.", new[] { 30, 12, 25, 4, 33, 17 }, string.Empty);
            created.Add(known);
            CampaignState state = NewState();
            CampaignDiscovery.Progress(state, 240, Rules(), null, new System.Random(3));

            CampaignState copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            Assert.AreEqual(1, copy.discoveredAddresses.Count, "Les adresses découvertes sont sauvegardées.");
            CollectionAssert.AreEqual(state.discoveredAddresses[0].address, copy.discoveredAddresses[0].address);

            var list = new List<IGateDestination>();
            CampaignDiscovery.GetAvailableDestinations(new IGateDestination[] { known }, copy, list);
            Assert.AreEqual(2, list.Count);
            Assert.AreSame(known, list[0], "Les destinations fixes d'abord.");
            Assert.AreEqual(copy.discoveredAddresses[0].designation, list[1].Designation);
        }

        [Test]
        public void Texts_FoundAndRoomStatus()
        {
            CampaignState state = NewState();
            DiscoveryRules rules = Rules();
            string status = CampaignDiscovery.FormatRoomStatus(state, rules);
            StringAssert.Contains("Prochaine adresse : dans 10 j", status);
            StringAssert.Contains("Super-ordinateurs actifs : 1", status);
            StringAssert.Contains("Adresses découvertes : 0", status);

            var one = new List<DiscoveredAddress> { new DiscoveredAddress { designation = "G4K-731" } };
            Assert.AreEqual("Nouvelle adresse : G4K-731", CampaignDiscovery.FormatFound(one));
            one.Add(new DiscoveredAddress { designation = "G7B-402" });
            Assert.AreEqual("Nouvelles adresses : G4K-731, G7B-402", CampaignDiscovery.FormatFound(one));

            Assert.AreEqual("SUPER-\nORDINATEUR", BaseRules.FormatRoomLabel("Super-ordinateur", 1), "Nom coupé sur une salle d'une case.");
            Assert.AreEqual("SALLE DE COMMANDEMENT", BaseRules.FormatRoomLabel("Salle de commandement", 2));
            Assert.AreEqual("CASERNE", BaseRules.FormatRoomLabel("Caserne", 1));
        }

        [Test]
        public void Settings_DefaultsAndMissionScene()
        {
            var settings = ScriptableObject.CreateInstance<CampaignSettings>();
            created.Add(settings);
            Assert.AreEqual(240, settings.DiscoveryRules.HoursPerAddress);
            Assert.IsTrue(new DoorToHeaven.Core.GameOptions().pauseOnAddressFound, "Pause à la découverte (réglable plus tard dans le menu des options).");
            Assert.IsNotEmpty(settings.DiscoveryRules.Environments);
            Assert.AreEqual(settings.MissionScene, settings.GetMissionScene(new DiscoveredAddress { designation = "G4K-731" }),
                "Une adresse découverte mène à la carte des réglages.");
        }

        [Test]
        public void Data_SupercomputerRoomAndGenerator()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.IsNotNull(settings, "Réglages de la campagne introuvables.");
            RoomData computer = settings.FindRoom(RoomType.Supercomputer);
            Assert.IsNotNull(computer, "La fiche du super-ordinateur est dans les réglages.");
            Assert.AreEqual(-2, computer.Energy);
            Assert.Greater(computer.BuildCost, 0, "Il se construit, comme le générateur.");
            Assert.IsFalse(computer.IsUnique, "On peut en construire plusieurs.");

            BaseRules.GetEnergy(BaseLayout.CreateStartingRooms(), settings.FindRoom, out int produced, out int consumed);
            Assert.LessOrEqual(consumed, produced, "La base de départ, avec son super-ordinateur, a assez d'énergie.");
        }
    }
}
