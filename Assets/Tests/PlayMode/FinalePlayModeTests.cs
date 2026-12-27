using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Le dernier assaut en mission (étape 165) : bouclier saboté, un groupe de moins, soldats mieux protégés, aucun renfort.</summary>
    public sealed class FinalePlayModeTests : MissionPlayModeTestBase
    {
        private const FinaleHelp All = FinaleHelp.Tokra | FinaleHelp.FreeJaffa | FinaleHelp.Asgard | FinaleHelp.Worlds;

        private int enemies;
        private int shield;
        private int armor;
        private int grenades;

        private IEnumerator Board(FinaleHelp help)
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4242);
            foreach (SoldierRecord soldier in state.soldiers)
            {
                soldier.armorId = "Armor_Reinforced";
                soldier.itemId = "Grenade";
            }
            MissionPlan plan = state.missionPlan; // en campagne, la scène lit le plan de la partie
            plan.threatLevel = 8;
            plan.environmentId = EnvironmentChoice.Ship;
            plan.siteGuards = new[] { "montu", "kull", "elite" };
            plan.finaleHelp = help;
            plan.shipCover = true;
            yield return StartMission(MissionType.Elimination, 4242);
            Assert.AreEqual(0, Object.FindAnyObjectByType<DoorToHeaven.AI.ReinforcementController>().WaveCount);
            enemies = Enemies().Count;
            Unit montu = Enemies().Find(enemy => enemy.GetComponent<UnitEnemyType>().Data.Key == "montu");
            Assert.IsNotNull(montu);
            shield = montu.GetComponent<UnitEnergyShield>().Current;
            Unit first = Object.FindAnyObjectByType<CampaignMissionBridge>().FindUnit(1);
            armor = first.GetComponent<UnitArmor>().Max;
            grenades = first.GetComponent<UnitGrenades>().Remaining;
        }

        [UnityTest]
        public IEnumerator EveryFriend_ChangesTheLastMission()
        {
            yield return Board(FinaleHelp.None);
            (int aloneEnemies, int aloneShield, int aloneArmor, int aloneGrenades) = (enemies, shield, armor, grenades);
            Assert.Greater(aloneShield, 1);
            yield return Board(All);
            Assert.Less(enemies, aloneEnemies);
            Assert.AreEqual((aloneShield + 1) / 2, shield);
            Assert.AreEqual(aloneArmor + 1, armor);
            Assert.AreEqual(aloneGrenades + 1, grenades);
        }
    }
}
