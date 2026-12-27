using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Liste « À FAIRE » de la base (étape 95) : ce qui y entre, ce qui en sort, l'ordre.</summary>
    public sealed class AgendaTests
    {
        private const int Day = BaseConstruction.HoursPerDay;
        private readonly List<AgendaItem> items = new List<AgendaItem>();
        private CampaignSettings settings;
        private CampaignState state;

        [SetUp]
        public void SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            state = CampaignRules.CreateNew(settings);
            CampaignStory.EnsureStory(state, settings.StoryRules);
            CampaignRecruitment.EnsureCandidates(state, settings.RecruitmentRules);
            state.budget = 1000000;
            state.staff.count = 0; // étape 108
            // Une base calme : assez d'énergie, une caserne, aucune salle à occuper.
            state.facility.rooms.RemoveAll(room => room.type == RoomType.Laboratory || room.type == RoomType.TrainingCenter || room.type == RoomType.Workshop);
        }

        private bool Has(AgendaTarget target)
        {
            CampaignAgenda.Collect(state, settings, items);
            return items.Any(item => item.Target == target);
        }

        private void AddRoom(RoomType type)
        {
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Generator, 3, 8, 8));
            state.facility.rooms.Add(new BaseRoomRecord(type, 3, 4, 4));
        }

        [TestCase(RoomType.Laboratory, ResearchBranch.Laboratory, AgendaTarget.Laboratory)]
        [TestCase(RoomType.TrainingCenter, ResearchBranch.Training, AgendaTarget.Training)]
        public void AnIdleRoom_IsListed_UntilAProjectStarts(RoomType room, ResearchBranch branch, AgendaTarget target)
        {
            Assert.IsFalse(Has(target), "pas de salle");
            AddRoom(room);
            state.soldiers[0].rank = 1; // les programmes d'entraînement demandent un soldat gradé
            Assert.IsTrue(Has(target), "salle à l'arrêt");
            ResearchData project = settings.TechnologyRules.Projects.First(data => data.Branch == branch
                && CampaignResearch.Check(state, data, settings.TechnologyRules) == ResearchCheck.Ok);
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.TryStart(state, project, settings.TechnologyRules));
            Assert.IsFalse(Has(target), "projet en cours");
        }

        [Test]
        public void ARoom_WithNothingAffordable_IsNotListed()
        {
            AddRoom(RoomType.Laboratory);
            state.budget = 0;
            Assert.IsFalse(Has(AgendaTarget.Laboratory));
        }

        [Test]
        public void Personnel_ListsPromotions_AndTooFewReadySoldiers()
        {
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsFalse(items.Any(item => item.Text.Contains("promotion")));
            state.soldiers[0].rank = 1;
            state.soldiers[0].skills.Clear();
            CampaignAgenda.Collect(state, settings, items);
            Assert.AreEqual(1, items.Count(item => item.Text == "1 promotion à choisir"));

            state.soldiers[0].rank = 0;
            state.soldiers.RemoveRange(2, state.soldiers.Count - 2);
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsTrue(items.Any(item => item.Text == "2 soldats prêts : recruter"));
            state.budget = 0;
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsFalse(items.Any(item => item.Text.Contains("recruter")), "impossible de payer une recrue : la ligne n'aiderait pas");
        }

        [Test]
        public void AnAddressAboutToVanish_ComesFirst_AndGivesItsDesignation()
        {
            state.soldiers[0].rank = 1;
            state.soldiers[0].skills.Clear();
            state.captives.Add(new CapturedSoldier { soldierId = 99, hoursLeft = 5 * Day, address = new DiscoveredAddress { designation = "P4X-111" } });
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsFalse(items.Any(item => item.IsUrgent), "encore cinq jours : rien ne presse");
            state.captives[0].hoursLeft = 2 * Day;
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsTrue(items[0].IsUrgent);
            Assert.AreEqual(AgendaTarget.Gate, items[0].Target);
            Assert.AreEqual("P4X-111", items[0].Designation);
            StringAssert.StartsWith("Soldat prisonnier : encore 2 j", items[0].Text);
        }

        [Test]
        public void AnAlkeshAbove_AsksForAFighter_ThenForTheInterception()
        {
            CampaignAirspace.Sight(state, settings.StoryRules.Airspace, new System.Random(1));
            Assert.IsFalse(Has(AgendaTarget.Interception), "aucun F-302, et rien pour en construire");
            Assert.IsFalse(items.Any(item => item.Text.Contains("F-302")));

            WorkshopRecipe fighter = settings.TechnologyRules.Recipes.First(recipe => recipe.IsFighter);
            AddRoom(RoomType.Workshop);
            state.research.AddRange(settings.TechnologyRules.Projects.Select(project => new ResearchProgress { id = project.Id, completed = true }));
            state.naquadah = state.trinium = 500;
            Assert.AreEqual(ProductionCheck.Ok, CampaignWorkshop.Check(state, fighter, settings.TechnologyRules));
            Assert.IsTrue(Has(AgendaTarget.Workshop));
            StringAssert.Contains("construire un F-302", items[0].Text);
            Assert.IsTrue(items[0].IsUrgent);
            state.airspace.scoutHours = fighter.Days * Day - 1;
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsFalse(items.Any(item => item.Text.Contains("construire un F-302")), "il ne serait pas fini à temps");

            CampaignAirspace.AddFighter(state);
            Assert.IsTrue(Has(AgendaTarget.Interception));
            Assert.AreEqual(AgendaTarget.Interception, items[0].Target);
            state.airspace.fighters[0].repairHours = 5;
            Assert.IsFalse(Has(AgendaTarget.Interception), "en réparation");
        }

        [Test]
        public void ABaseUnderAttack_OrAFinishedCampaign_HasAnEmptyList()
        {
            AddRoom(RoomType.Laboratory);
            Assert.IsTrue(Has(AgendaTarget.Laboratory));
            state.baseAttack.underAttack = true;
            CampaignAgenda.Collect(state, settings, items);
            Assert.IsEmpty(items);
            CampaignAgenda.Collect(null, settings, items);
            Assert.IsEmpty(items);
        }
    }
}
