using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Spécialistes civils (étape 108) : postes, arrivées, vitesse des salles, textes et liste À FAIRE.</summary>
    public sealed class StaffTests
    {
        private const int Day = BaseConstruction.HoursPerDay;
        private CampaignSettings settings;
        private CampaignState state;
        private TechnologyRules technology;

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            technology = settings.TechnologyRules;
            state = CampaignRules.CreateNew(settings);
            state.budget = 1000000;
            state.soldiers.ForEach(soldier => soldier.classId = "Class_Soldier"); // personne n'aide les salles
            AddRoom(RoomType.Generator);
            AddRoom(RoomType.Generator);
        }

        private BaseRoomRecord AddRoom(RoomType type)
        {
            var room = new BaseRoomRecord(type, 3, 8, 8);
            state.facility.rooms.Add(room);
            return room;
        }

        private BaseRoomRecord Find(RoomType type) => state.facility.rooms.First(room => room.type == type);

        [Test]
        public void OneSpecialist_IsThereFromTheStart_AndHoldsOnePost()
        {
            BaseRoomRecord laboratory = AddRoom(RoomType.Laboratory), workshop = AddRoom(RoomType.Workshop);
            Assert.AreEqual(1, CampaignStaff.CountFree(state));
            Assert.IsFalse(CampaignStaff.Assign(state, Find(RoomType.Barracks), technology), "une caserne n'en a pas besoin");
            Assert.IsTrue(CampaignStaff.Assign(state, laboratory, technology));
            Assert.AreEqual(0, CampaignStaff.CountFree(state));
            Assert.IsFalse(CampaignStaff.Assign(state, workshop, technology), "plus personne de libre");
            Assert.IsTrue(CampaignStaff.Remove(state, laboratory, technology));
            Assert.IsTrue(CampaignStaff.Assign(state, workshop, technology));
            state.facility.rooms.Remove(workshop);
            Assert.AreEqual(1, CampaignStaff.CountFree(state), "une salle démolie libère son spécialiste");
        }

        [TestCase(RoomType.Laboratory)]
        [TestCase(RoomType.Workshop)]
        public void ARoom_WorksAQuarterFaster(RoomType type)
        {
            BaseRoomRecord room = AddRoom(type);
            int Rate() => type == RoomType.Workshop ? CampaignWorkshop.GetRate(state, technology)
                : CampaignResearch.GetRate(state, ResearchBranch.Laboratory, technology);
            int before = Rate();
            Assert.Greater(before, 0);
            CampaignStaff.Assign(state, room, technology);
            Assert.AreEqual(before + CampaignResearch.PointsPerHour * 25 / 100, Rate());
            state.facility.rooms.RemoveAll(other => other.type == RoomType.Generator);
            Assert.AreEqual(0, Rate(), "sans énergie, plus rien");
        }

        [Test]
        public void ExtraHours_AreTheSame_HourByHourOrAtOnce()
        {
            int total = 0;
            for (int hour = 101; hour <= 117; hour++)
            {
                total += CampaignStaff.GetExtraHours(hour, 1, 25);
            }
            Assert.AreEqual(CampaignStaff.GetExtraHours(117, 17, 25), total);
            Assert.AreEqual(25, CampaignStaff.GetExtraHours(200, 100, 25));
            Assert.AreEqual(0, CampaignStaff.GetExtraHours(200, 100, 0));
        }

        [Test]
        public void Addresses_AreFoundFaster()
        {
            Find(RoomType.Supercomputer).x = 0; // loin du générateur de départ (étape 141) : seul le spécialiste compte ici
            int before = CampaignDiscovery.GetRemainingHours(state, settings.DiscoveryRules);
            Assert.IsTrue(CampaignStaff.Assign(state, Find(RoomType.Supercomputer), technology));
            int after = CampaignDiscovery.GetRemainingHours(state, settings.DiscoveryRules);
            Assert.AreEqual((before * 100 + 124) / 125, after);
            state.day = 40;
            state.discoveryPoints = 0;
            CampaignDiscovery.Progress(state, 4 * Day, settings.DiscoveryRules);
            Assert.AreEqual(5 * Day, state.discoveryPoints);
        }

        [Test]
        public void AWoundedSoldier_InABed_HealsFaster()
        {
            MedicalRules medical = settings.MedicalRules;
            SoldierRecord wounded = state.soldiers[0];
            CampaignMedical.ApplyWound(wounded, 5, medical); // 10 jours
            Assert.AreEqual(10 * Day, CampaignMedical.GetRemainingHours(wounded, true, medical, CampaignMedical.GetBedSpeed(state, medical)));
            if (state.facility.rooms.All(room => room.type != RoomType.Infirmary))
            {
                AddRoom(RoomType.Infirmary);
            }
            Assert.IsTrue(CampaignStaff.Assign(state, Find(RoomType.Infirmary), technology));
            Assert.AreEqual(25, CampaignMedical.GetBedSpeed(state, medical));
            Assert.AreEqual(8 * Day, CampaignMedical.GetRemainingHours(wounded, true, medical, 25));
            StringAssert.Contains("8 j", CampaignMedical.FormatHealingLines(state, medical));
            CampaignMedical.Progress(state, 8 * Day - 1, medical);
            Assert.AreEqual(SoldierStatus.Wounded, wounded.status);
            CampaignMedical.Progress(state, 1, medical);
            Assert.LessOrEqual(wounded.woundPoints, medical.NoBedSlowdown, "guéri en 8 jours, à une heure près");
        }

        [Test]
        public void AGenerator_GivesMoreEnergy()
        {
            BaseRoomRecord generator = Find(RoomType.Generator);
            int before = generator.extraEnergy;
            CampaignStaff.Assign(state, generator, technology);
            Assert.AreEqual(before + 3, generator.extraEnergy);
            CampaignStaff.Remove(state, generator, technology);
            Assert.AreEqual(before, generator.extraEnergy);
        }

        [Test]
        public void AnInterrogation_IsShorter()
        {
            BaseRoomRecord post = AddRoom(RoomType.SecurityPost);
            state.enemyPrisoners.Add(new EnemyPrisoner { typeKey = "jaffa", typeName = "Guerrier jaffa", hoursLeft = 10 * Day });
            CampaignStaff.Assign(state, post, technology);
            StringAssert.Contains("8 j", CampaignInterrogation.FormatProgressLine(state, settings.StoryRules, technology));
            state.day = 40;
            CampaignInterrogation.Progress(state, 4 * Day, settings.StoryRules, technology);
            Assert.AreEqual(5 * Day, state.enemyPrisoners[0].hoursLeft);
        }

        [Test]
        public void OneHire_PerMonth_IsPaid()
        {
            StaffRules rules = settings.StaffRules;
            long budget = state.budget;
            Assert.AreEqual(StaffCheck.Ok, CampaignStaff.TryHire(state, rules));
            Assert.AreEqual(budget - rules.HireCost, state.budget);
            Assert.AreEqual(2, CampaignStaff.CountFree(state));
            Assert.AreEqual(StaffCheck.AlreadyThisMonth, CampaignStaff.TryHire(state, rules));
            state.day += 31;
            state.budget = rules.HireCost - 1;
            Assert.AreEqual(StaffCheck.NotEnoughMoney, CampaignStaff.TryHire(state, rules));
            state.budget = rules.HireCost;
            state.staff.count = rules.MaxCount;
            Assert.AreEqual(StaffCheck.MaxReached, CampaignStaff.TryHire(state, rules));
            Assert.AreEqual(rules.HireCost, state.budget);
        }

        [Test]
        public void AConfidentGovernment_SendsOne()
        {
            StaffRules rules = settings.StaffRules;
            state.storyNews.Clear();
            state.confidence = rules.ReportConfidence - 1;
            CampaignStaff.OnMonthlyReports(state, 1, rules);
            Assert.AreEqual(1, state.staff.count);
            state.confidence = rules.ReportConfidence;
            CampaignStaff.OnMonthlyReports(state, 0, rules);
            Assert.AreEqual(1, state.staff.count, "pas de bilan");
            CampaignStaff.OnMonthlyReports(state, 1, rules);
            Assert.AreEqual(2, state.staff.count);
            StoryNews news = state.storyNews.Single();
            Assert.AreEqual("UN SPÉCIALISTE EN RENFORT", StoryText.FormatNewsTitle(news, settings.StoryRules));
            StringAssert.Contains("dont 2 sans poste", StoryText.FormatNewsBody(news, state, settings.StoryRules));
        }

        [TestCase(7, false)]
        [TestCase(8, true)]
        public void AWellEvacuatedVillage_BringsOne(int saved, bool joined)
        {
            state.distress = new DistressCall { address = new DiscoveredAddress { designation = "G1A-100" }, hoursLeft = 50, raid = true };
            var report = new MissionReport { missionType = DoorToHeaven.Maps.MissionType.Evacuation, destination = "G1A-100", victory = true, villagersSaved = saved, villagersTotal = 12 };
            CampaignDistress.ApplyMission(state, report, settings.StoryRules, new System.Random(1));
            Assert.AreEqual(joined, report.specialistJoined);
            Assert.AreEqual(joined ? 2 : 1, state.staff.count);
            Assert.AreEqual(joined, CampaignDistress.FormatReport(report).Contains("spécialiste"));
        }

        [Test]
        public void TheAgenda_AndTheButton_SayWhatToDo()
        {
            var items = new List<AgendaItem>();
            CampaignAgenda.Collect(state, settings, items);
            Assert.AreEqual("1 spécialiste sans poste", items.Single(item => item.Target == AgendaTarget.Staff).Text);
            BaseRoomRecord laboratory = AddRoom(RoomType.Laboratory);
            ResearchData project = technology.Projects.First(data => CampaignResearch.Check(state, data, technology) == ResearchCheck.Ok
                && data.Branch == ResearchBranch.Laboratory);
            CampaignResearch.TryStart(state, project, technology);
            Assert.AreSame(laboratory, CampaignStaff.SuggestRoom(state, technology), "la salle au travail d'abord");

            Assert.AreEqual("AFFECTER UN SPÉCIALISTE", CampaignStaff.FormatButton(state, laboratory, settings.StaffRules, out bool usable));
            Assert.IsTrue(usable);
            CampaignStaff.Assign(state, laboratory, technology);
            Assert.AreEqual("RETIRER LE SPÉCIALISTE", CampaignStaff.FormatButton(state, laboratory, settings.StaffRules, out _));
            StringAssert.StartsWith("ENGAGER", CampaignStaff.FormatButton(state, Find(RoomType.Generator), settings.StaffRules, out _));
            state.budget = 0;
            CampaignStaff.FormatButton(state, Find(RoomType.Generator), settings.StaffRules, out usable);
            Assert.IsFalse(usable);
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsFalse(items.Any(item => item.Target == AgendaTarget.Staff));
        }
    }
}
