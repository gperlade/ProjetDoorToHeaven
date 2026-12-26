using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using NUnit.Framework;

namespace DoorToHeaven.Tests
{
    /// <summary>Bilan de fin de campagne (étape 111) : chiffres, distinctions et mémorial relus dans la partie.</summary>
    public sealed class EpilogueTests
    {
        [Test]
        public void Campaign_ShowsTheNumbers()
        {
            CampaignState state = CreateState();
            string text = CampaignEpilogue.FormatCampaign(state, key => key == "zat" ? "Garde au zat" : key);
            StringAssert.Contains("Difficulté : Légende, mode Ironman", text);
            StringAssert.Contains("Durée : 40 jours, jusqu'au 10 février 2027", text);
            StringAssert.Contains("Missions : 3 réussies sur 5 (60 %)", text);
            StringAssert.Contains("Élimination : 2 sur 3", text);
            StringAssert.Contains("Évacuation : 1 sur 1", text);
            StringAssert.Contains("Défense de la base : 0 sur 1", text);
            StringAssert.DoesNotContain("Sabotage", text, "aucune mission de ce type");
            StringAssert.Contains("Mondes visités : 3", text, "ni la base, ni deux fois le même");
            StringAssert.Contains("Villageois évacués : 9", text);
            StringAssert.Contains("Projets de recherche menés à bien : 1", text);
            StringAssert.DoesNotContain("Ashraks", text, "aucun vaincu");
            StringAssert.Contains("21 ennemis éliminés", text);
            Assert.Less(text.IndexOf("jaffa : 12", System.StringComparison.Ordinal), text.IndexOf("Garde au zat : 3", System.StringComparison.Ordinal));
        }

        [Test]
        public void Honours_NameTheBestSoldiers_AndTheKeyMissions()
        {
            CampaignState state = CreateState();
            string text = CampaignEpilogue.FormatHonours(state, null);
            StringAssert.Contains("<b>Meilleur tireur</b>\nBravo\n14 ennemis éliminés, au mémorial", text);
            StringAssert.Contains("<b>Le plus aguerri</b>\nAlpha\n5 missions\n", text);
            StringAssert.Contains("<b>Inséparables</b>\nAlpha et Bravo", text);
            StringAssert.Contains("2 missions réussies d'affilée", text);
            StringAssert.Contains("Élimination, G3X-219 (14 tours)", text);
            StringAssert.Contains("Défense de la base (1 mort, 1 prisonnier)", text);
            StringAssert.DoesNotContain("A surmonté", text);

            StringAssert.StartsWith("Aucune mission", CampaignEpilogue.FormatHonours(new CampaignState(), null));
        }

        [Test]
        public void Memorial_ListsTheFallen_HighestRankFirst_AndStopsBeforeTheBottom()
        {
            CampaignState state = CreateState();
            string text = CampaignEpilogue.FormatMemorial(state, null);
            StringAssert.StartsWith("<b>1 mort au combat</b>", text);
            StringAssert.Contains("Bravo", text);
            StringAssert.Contains("4 missions — 5 février 2027", text);
            StringAssert.Contains("Toujours aux mains de l'ennemi</b>\nCharlie", text);

            for (int i = 0; i < 20; i++)
            {
                state.soldiers.Add(new SoldierRecord { id = 100 + i, name = "Mort " + i, status = SoldierStatus.Dead, rank = i == 19 ? 5 : 0 });
            }
            text = CampaignEpilogue.FormatMemorial(state, null);
            Assert.Less(text.IndexOf("Mort 19", System.StringComparison.Ordinal), text.IndexOf("Bravo", System.StringComparison.Ordinal));
            StringAssert.Contains($"… et {21 - CampaignEpilogue.MaxFallen} autres", text);
            StringAssert.Contains("Morts au combat : 21", StoryText.FormatStatistics(state), "la fenêtre de fin ne déborde plus");

            StringAssert.StartsWith("Aucun mort au combat", CampaignEpilogue.FormatMemorial(new CampaignState(), null));
        }

        [Test]
        public void MissionLog_KeepsTheVillagers()
        {
            var state = new CampaignState();
            CampaignHistory.Record(state, new MissionReport { missionType = MissionType.Evacuation, victory = true, villagersSaved = 7 }, 3);
            Assert.AreEqual(7, state.missionLog[0].villagersSaved);
        }

        private static CampaignState CreateState()
        {
            var state = new CampaignState
            {
                startYear = 2027, startMonth = 1, startDay = 1, day = 40, missionsWon = 3, missionsLost = 2,
                difficulty = CampaignDifficulty.Legend, ironman = true
            };
            state.soldiers.Add(new SoldierRecord { id = 1, name = "Alpha", kills = 7, missions = 5 });
            state.soldiers.Add(new SoldierRecord { id = 2, name = "Bravo", kills = 14, missions = 4, status = SoldierStatus.Dead });
            state.soldiers.Add(new SoldierRecord { id = 3, name = "Charlie", missions = 1, status = SoldierStatus.Captured });
            state.bonds.Add(new SoldierBond { first = 1, second = 2, points = 30, paired = true });
            state.defeatedEnemies.Add(new DefeatedEnemy { typeKey = "zat", count = 3 });
            state.defeatedEnemies.Add(new DefeatedEnemy { typeKey = "jaffa", count = 12 });
            state.research.Add(new ResearchProgress { id = "a", completed = true });
            state.research.Add(new ResearchProgress { id = "b" });
            state.missionLog = new List<MissionLogEntry>
            {
                Entry(3, "G3X-219", MissionType.Elimination, true, 14),
                Entry(9, "G4C-100", MissionType.Elimination, true, 8),
                Entry(15, "G3X-219", MissionType.Elimination, false, 6),
                Entry(22, "G9A-300", MissionType.Evacuation, true, 9),
                Entry(35, string.Empty, MissionType.BaseDefense, false, 12)
            };
            state.missionLog[3].villagersSaved = 9;
            state.missionLog[4].deadIds.Add(2);
            state.missionLog[4].capturedIds.Add(3);
            return state;
        }

        private static MissionLogEntry Entry(int day, string destination, MissionType type, bool victory, int turns)
        {
            return new MissionLogEntry { day = day, destination = destination, type = type, victory = victory, turns = turns };
        }
    }
}
