using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de la recherche et de l'entraînement (étape 46) : conditions et prix, avancement selon les salles et les Scientifiques,
    /// projet mis de côté, effets sur la campagne, matériaux rapportés, sauvegarde, textes et données du projet.
    /// </summary>
    public sealed class ResearchTests
    {
        private readonly List<Object> created = new List<Object>();
        private Dictionary<RoomType, RoomData> catalog;
        private ResearchData study;
        private ResearchData ammunition;
        private ResearchData medicine;
        private ResearchData squad;

        [SetUp]
        public void SetUp()
        {
            catalog = new Dictionary<RoomType, RoomData>
            {
                [RoomType.Barracks] = Room(RoomType.Barracks, -2),
                [RoomType.Armory] = Room(RoomType.Armory, -2),
                [RoomType.Infirmary] = Room(RoomType.Infirmary, -2),
                [RoomType.Generator] = Room(RoomType.Generator, 30),
                [RoomType.GateRoom] = Room(RoomType.GateRoom, -4),
                [RoomType.CommandCenter] = Room(RoomType.CommandCenter, -1),
                [RoomType.Supercomputer] = Room(RoomType.Supercomputer, -2),
                [RoomType.Laboratory] = Room(RoomType.Laboratory, -3),
                [RoomType.TrainingCenter] = Room(RoomType.TrainingCenter, -1)
            };
            study = Project("Study", ResearchBranch.Laboratory, 20000, 4, 0, 2);
            study.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.RecoveredMaterials, 25) });
            ammunition = Project("Ammunition", ResearchBranch.Laboratory, 30000, 0, 5, 1);
            ammunition.ConfigureConditions(0, null, study);
            ammunition.ConfigureEffects(null, new SkillModifier(PerkType.Damage, 1));
            medicine = Project("Medicine", ResearchBranch.Laboratory, 10000, 0, 0, 1);
            medicine.ConfigureEffects(new[]
            {
                new ResearchEffect(ResearchEffectType.HealingSpeed, 50), new ResearchEffect(ResearchEffectType.DiscoverySpeed, 50)
            });
            squad = Project("Squad", ResearchBranch.Training, 75000, 0, 0, 1);
            squad.ConfigureConditions(2, null);
            squad.ConfigureEffects(new[]
            {
                new ResearchEffect(ResearchEffectType.SquadSize, 1), new ResearchEffect(ResearchEffectType.Experience, 25),
                new ResearchEffect(ResearchEffectType.RecruitRank, 1)
            });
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

        private ResearchData Project(string id, ResearchBranch branch, long cost, int naquadah, int trinium, int days)
        {
            var data = ScriptableObject.CreateInstance<ResearchData>();
            data.name = id;
            data.Configure(branch, id, "Description.", cost, naquadah, trinium, days);
            created.Add(data);
            return data;
        }

        private TechnologyRules Rules() => new TechnologyRules(new[] { study, ammunition, medicine, squad }, type => catalog[type], "Scientist", 10, 5,
            ProgressionRules.CreateDefault());

        /// <summary>Base de départ avec un laboratoire et un centre d'entraînement, et des matériaux.</summary>
        private static CampaignState NewState(bool withRooms = true)
        {
            CampaignState state = CampaignRules.CreateNew(1000000, 2027, 1, 1, new List<(string, string)> { ("Alpha", "Soldier"), ("Bravo", "Soldier") });
            state.naquadah = 10;
            state.trinium = 10;
            if (withRooms)
            {
                state.facility.rooms.Add(new BaseRoomRecord(RoomType.Laboratory, 1, 0, 1));
                state.facility.rooms.Add(new BaseRoomRecord(RoomType.TrainingCenter, 1, 1, 1));
            }
            return state;
        }

        [Test]
        public void Start_PaysOnce_AndNeedsTheRoomTheMoneyAndTheMaterials()
        {
            TechnologyRules rules = Rules();
            Assert.AreEqual(ResearchCheck.NoRoom, CampaignResearch.Check(NewState(false), study, rules));

            CampaignState state = NewState();
            Assert.AreEqual(ResearchCheck.MissingPrerequisite, CampaignResearch.Check(state, ammunition, rules));
            state.naquadah = 3;
            Assert.AreEqual(ResearchCheck.NotEnoughMaterials, CampaignResearch.Check(state, study, rules));
            state.naquadah = 10;
            state.budget = 19999;
            Assert.AreEqual(ResearchCheck.NotEnoughBudget, CampaignResearch.TryStart(state, study, rules));
            Assert.AreEqual(19999, state.budget, "Rien n'est pris si le lancement est refusé.");

            state.budget = 100000;
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.TryStart(state, study, rules));
            Assert.AreEqual(80000, state.budget);
            Assert.AreEqual(6, state.naquadah);
            Assert.AreEqual(ResearchCheck.InProgress, CampaignResearch.Check(state, study, rules));
            Assert.AreSame(study, CampaignResearch.GetActive(state, ResearchBranch.Laboratory, rules));
        }

        [Test]
        public void Progress_FinishesAfterItsDays_AndOpensTheNextProject()
        {
            CampaignState state = NewState();
            TechnologyRules rules = Rules();
            CampaignResearch.TryStart(state, study, rules);
            var finished = new TechnologyResults();
            CampaignRules.AdvanceHours(state, 47, null, technology: rules, finished: finished);
            Assert.IsTrue(finished.IsEmpty);
            Assert.AreEqual(1, CampaignResearch.GetRemainingHours(state, study, rules));
            CampaignRules.AdvanceHours(state, 1, null, technology: rules, finished: finished);
            CollectionAssert.AreEqual(new[] { study }, finished.Researched);
            Assert.IsTrue(CampaignResearch.IsCompleted(state, study));
            Assert.IsNull(CampaignResearch.GetActive(state, ResearchBranch.Laboratory, rules));
            Assert.AreEqual(25, state.bonuses.recoveredMaterials);
            Assert.AreEqual(ResearchCheck.Completed, CampaignResearch.Check(state, study, rules));
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.Check(state, ammunition, rules));
        }

        [Test]
        public void Speed_DependsOnTheRoomsAndTheScientists_AndStopsWithoutEnergy()
        {
            CampaignState state = NewState();
            TechnologyRules rules = Rules();
            CampaignResearch.TryStart(state, study, rules);
            Assert.AreEqual(48, CampaignResearch.GetRemainingHours(state, study, rules));
            state.soldiers[0].classId = "Scientist";
            state.soldiers[1].classId = "Scientist";
            Assert.AreEqual(120, CampaignResearch.GetRate(state, ResearchBranch.Laboratory, rules));
            Assert.AreEqual(40, CampaignResearch.GetRemainingHours(state, study, rules));
            state.soldiers[1].status = SoldierStatus.Wounded;
            Assert.AreEqual(110, CampaignResearch.GetRate(state, ResearchBranch.Laboratory, rules), "Un blessé n'aide pas.");
            Assert.AreEqual(100, CampaignResearch.GetRate(state, ResearchBranch.Training, rules), "Les Scientifiques n'aident pas l'entraînement.");
            var trainers = new TechnologyRules(rules.Projects, type => catalog[type], "Scientist", 10, 5, trainerClassId: "Jaffa");
            Assert.AreEqual(100, CampaignResearch.GetRate(state, ResearchBranch.Training, trainers));
            state.soldiers[0].classId = "Jaffa";
            Assert.AreEqual(110, CampaignResearch.GetRate(state, ResearchBranch.Training, trainers), "Les Jaffas, oui (étape 75).");
            Assert.AreEqual(100, CampaignResearch.GetRate(state, ResearchBranch.Laboratory, trainers));
            state.soldiers[0].classId = "Scientist";
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Laboratory, 0, 0, 1));
            Assert.AreEqual(220, CampaignResearch.GetRate(state, ResearchBranch.Laboratory, rules));

            // Énergie insuffisante : l'entraînement et les laboratoires s'arrêtent avant l'infirmerie ; rien n'est perdu.
            catalog[RoomType.Generator] = Room(RoomType.Generator, 13);
            CampaignRules.AdvanceHours(state, 10, null, technology: rules);
            Assert.AreEqual(0, CampaignResearch.FindProgress(state, "Study").points);
            Assert.AreEqual(-1, CampaignResearch.GetRemainingHours(state, study, rules));
            Assert.AreEqual("Recherche : Study — arrêté", ResearchText.FormatProgressLines(state, rules));
        }

        [Test]
        public void SwitchingProjects_KeepsTheWork_AndDoesNotPayTwice()
        {
            CampaignState state = NewState();
            TechnologyRules rules = Rules();
            CampaignResearch.TryStart(state, study, rules);
            CampaignRules.AdvanceHours(state, 30, null, technology: rules);
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.TryStart(state, medicine, rules));
            Assert.AreEqual(970000, state.budget);
            CampaignRules.AdvanceHours(state, 10, null, technology: rules);
            Assert.AreEqual(18, CampaignResearch.GetRemainingHours(state, study, rules));
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.TryStart(state, study, rules));
            Assert.AreEqual(970000, state.budget);
            Assert.AreEqual(6, state.naquadah);
            Assert.AreEqual(14, CampaignResearch.GetRemainingHours(state, medicine, rules));
        }

        [Test]
        public void Training_NeedsARank_AndGivesALargerSquadTrainedRecruitsAndMoreExperience()
        {
            CampaignState state = NewState();
            TechnologyRules rules = Rules();
            Assert.AreEqual(ResearchCheck.RankTooLow, CampaignResearch.Check(state, squad, rules));
            state.soldiers[0].rank = 2;
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.TryStart(state, squad, rules));
            Assert.AreEqual(4, CampaignResearch.GetSquadSize(state, 4));
            state.incomingRecruits.Add(new IncomingRecruit { name = "Recrue", classId = "Soldier", hoursRemaining = 48 });
            CampaignRules.AdvanceHours(state, 24, null, technology: rules);
            Assert.AreEqual(5, CampaignResearch.GetSquadSize(state, 4));
            Assert.AreEqual(5, rules.GetMaxSquadSize(4));
            CampaignArmory.EnsureSquad(state, CampaignResearch.GetSquadSize(state, 4));
            Assert.AreEqual(5, state.squadSlots.Count);

            CampaignRules.AdvanceHours(state, 24, null, technology: rules);
            SoldierRecord recruit = state.soldiers[state.soldiers.Count - 1];
            Assert.AreEqual("Recrue", recruit.name);
            Assert.AreEqual(1, recruit.rank);
            Assert.AreEqual(1, CampaignProgression.GetPendingChoices(recruit), "Sa compétence reste à choisir.");

            var result = new SoldierMissionResult { kills = 1 };
            CampaignProgression.AwardMission(state.soldiers[1], result, true, rules.Progression, state.bonuses.experience);
            Assert.AreEqual(25, result.xpGained, "20 points, et 25 % en plus.");
        }

        [Test]
        public void Bonuses_ShortenTheCareAndTheAddressSearch()
        {
            CampaignState state = NewState();
            TechnologyRules rules = Rules();
            CampaignResearch.TryStart(state, medicine, rules);
            CampaignRules.AdvanceHours(state, 24, null, technology: rules);
            var discovery = new DiscoveryRules(240, type => catalog[type], null, null, null);
            Assert.AreEqual(160, CampaignDiscovery.GetHoursPerAddress(state, discovery));
            MedicalRules medical = MedicalRules.Default;
            CampaignMedical.ApplyWound(state.soldiers[0], 3, medical, state.bonuses.healingSpeed);
            CampaignMedical.ApplyWound(state.soldiers[1], 3, medical);
            Assert.AreEqual(state.soldiers[1].woundPoints * 2 / 3, state.soldiers[0].woundPoints);
        }

        [Test]
        public void Sample_IsTakenFromTheArmory()
        {
            var zat = ScriptableObject.CreateInstance<WeaponData>();
            zat.name = "Zat";
            created.Add(zat);
            medicine.ConfigureConditions(0, zat);
            CampaignState state = NewState();
            TechnologyRules rules = Rules();
            Assert.AreEqual(ResearchCheck.MissingSample, CampaignResearch.Check(state, medicine, rules));
            CampaignArmory.AddStock(state, "Zat", 2);
            Assert.AreEqual(ResearchCheck.Ok, CampaignResearch.TryStart(state, medicine, rules));
            Assert.AreEqual(1, CampaignArmory.GetStock(state, "Zat"));
        }

        [Test]
        public void Materials_ComeBackOnlyWithAVictory_WithTheResearchBonus()
        {
            CampaignState state = NewState();
            state.bonuses.recoveredMaterials = 25;
            var defeat = new MissionReport { victory = false, naquadah = 5, trinium = 5 };
            defeat.sentSoldierIds.Add(1);
            CampaignRules.ApplyMissionResult(state, defeat, 0);
            Assert.AreEqual(10, state.naquadah);
            Assert.AreEqual(0, defeat.naquadah);

            var victory = new MissionReport { victory = true, naquadah = 5, trinium = 0 };
            victory.sentSoldierIds.Add(1);
            CampaignRules.ApplyMissionResult(state, victory, 0);
            Assert.AreEqual(7, victory.naquadah, "5 et 25 %, arrondi au supérieur.");
            Assert.AreEqual(17, state.naquadah);
            Assert.AreEqual(10, state.trinium);
            StringAssert.Contains("Matériaux récupérés : 7 naquadah", MissionReportText.FormatBody(state, victory, null));
        }

        [Test]
        public void Mission_AdvancesTheResearch_AndTheReportSaysSo()
        {
            CampaignState state = NewState();
            TechnologyRules rules = Rules();
            CampaignResearch.TryStart(state, medicine, rules);
            var report = new MissionReport { victory = true };
            report.sentSoldierIds.Add(1);
            CampaignRules.ApplyMissionResult(state, report, 1, technology: rules);
            CollectionAssert.AreEqual(new[] { "Medicine" }, report.finishedProjects);
            StringAssert.Contains("Terminé à la base : Medicine", MissionReportText.FormatBody(state, report, null));
        }

        [Test]
        public void SquadModifiers_ComeFromCompletedProjectsOnly_AndSurviveASave()
        {
            CampaignState state = NewState();
            TechnologyRules rules = Rules();
            CampaignResearch.TryStart(state, study, rules);
            CampaignRules.AdvanceHours(state, 48, null, technology: rules);
            CampaignResearch.TryStart(state, ammunition, rules);
            var modifiers = new List<SkillModifier>();
            CampaignResearch.CollectSquadModifiers(state, rules, modifiers);
            Assert.AreEqual(0, modifiers.Count);
            CampaignRules.AdvanceHours(state, 10, null, technology: rules);

            CampaignState copy = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));
            copy.bonuses = null;
            CampaignResearch.RefreshBonuses(copy, rules);
            Assert.AreEqual(25, copy.bonuses.recoveredMaterials);
            Assert.AreEqual(14, CampaignResearch.GetRemainingHours(copy, ammunition, rules));
            CampaignRules.AdvanceHours(copy, 14, null, technology: rules);
            CampaignResearch.CollectSquadModifiers(copy, rules, modifiers);
            Assert.AreEqual(1, SkillTreeRules.Sum(modifiers, PerkType.Damage));
        }

        [Test]
        public void OldSave_WithoutResearch_StillWorks()
        {
            CampaignState old = JsonUtility.FromJson<CampaignState>("{\"startYear\":2027,\"startMonth\":1,\"startDay\":1,\"budget\":1000}");
            TechnologyRules rules = Rules();
            CampaignResearch.RefreshBonuses(old, rules);
            Assert.AreEqual(4, CampaignResearch.GetSquadSize(old, 4));
            Assert.AreEqual(ResearchCheck.NoRoom, CampaignResearch.Check(old, study, rules));
            CampaignRules.AdvanceHours(old, 24, null, technology: rules);
            Assert.AreEqual(string.Empty, ResearchText.FormatProgressLines(old, rules));
        }

        [Test]
        public void Texts_ShowEffectsPriceAndMissingConditions()
        {
            CampaignState state = NewState();
            TechnologyRules rules = Rules();
            Assert.AreEqual("20 000 $, 4 naquadah — 2 j", ResearchText.FormatStatus(state, study, rules));
            Assert.AreEqual("+25 % de matériaux récupérés en mission\nOuvre : Ammunition", ResearchText.FormatEffects(study, rules));
            Assert.AreEqual("Tous les soldats : +1 dégât", ResearchText.FormatEffects(ammunition, rules));
            StringAssert.Contains("<color=#FF7F6E>Recherche « Study » terminée</color>", ResearchText.FormatDetails(state, ammunition, rules));
            StringAssert.Contains("Un soldat au grade de Caporal (Garde du temple chez les Jaffa)", ResearchText.FormatDetails(state, squad, rules));
            CampaignResearch.TryStart(state, study, rules);
            Assert.AreEqual("en cours — 2 j", ResearchText.FormatStatus(state, study, rules));
            Assert.AreEqual("Recherche : Study — 2 j", ResearchText.FormatProgressLines(state, rules));
        }

        [Test]
        public void ProjectData_IsComplete()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            TechnologyRules rules = settings.TechnologyRules;
            Assert.AreEqual(14, new List<ResearchData>(rules.Projects).FindAll(project => project.Branch == ResearchBranch.Laboratory && !project.IsBreakthrough).Count);
            Assert.AreEqual(6, new List<ResearchData>(rules.Projects).FindAll(project => project.Branch == ResearchBranch.Training).Count);
            Assert.AreEqual("Class_Scientifique", rules.ResearcherClassId);
            Assert.AreEqual(6, rules.GetMaxSquadSize(settings.MissionSquadSize));
            foreach (ResearchData project in rules.Projects)
            {
                Assert.IsNotEmpty(project.Description, project.Id);
                Assert.IsNotEmpty(ResearchText.FormatEffects(project, rules), project.Id);
                foreach (ResearchData required in project.Prerequisites)
                {
                    Assert.IsNotNull(rules.Find(required.Id), project.Id);
                }
            }
            foreach (RoomType type in new[] { RoomType.Laboratory, RoomType.TrainingCenter })
            {
                RoomData room = settings.FindRoom(type);
                Assert.IsNotNull(room, type.ToString());
                Assert.Greater(room.BuildCost, 0);
                Assert.IsNotNull(room.InteriorPrefab);
            }
            Assert.AreEqual(4, AssetDatabase.LoadAssetAtPath<EnemyTypeData>("Assets/Data/Enemies/EnemyType_Goauld.asset").Naquadah);
            Assert.AreEqual(0, AssetDatabase.LoadAssetAtPath<EnemyTypeData>("Assets/Data/Enemies/EnemyType_Unas.asset").Trinium);
        }
    }
}
