using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Tenues spéciales et lance-roquettes en mission (étape 163).</summary>
    public sealed class SpecialArmorPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheAssaultArmor_SlowsDown_AndCarriesTwoRockets()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4242);
            state.soldiers[0].armorId = "Armor_Assault";
            state.soldiers[0].itemId = "Grenade_Rocket";
            state.soldiers[1].armorId = "Armor_Scout";
            yield return StartMission(MissionType.Elimination, 4242);
            var bridge = Object.FindAnyObjectByType<CampaignMissionBridge>();
            Unit assault = bridge.FindUnit(1), scout = bridge.FindUnit(2);
            Assert.AreEqual(-1, UnitPerks.Get(assault, PerkType.Mobility));
            Assert.AreEqual(1, UnitPerks.Get(scout, PerkType.Mobility));
            Assert.AreEqual(3, UnitPerks.Get(scout, PerkType.Stealth));
            Assert.AreEqual(4, assault.GetComponent<UnitArmor>().Max);
            var grenades = assault.GetComponent<UnitGrenades>();
            Assert.AreEqual(2, grenades.Remaining);
            StringAssert.Contains("Armure d'assaut", assault.GetComponent<UnitPerks>().Gear);

            // Une roquette part à 15 cases, bien plus loin qu'une grenade.
            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            List<GridPosition> lane = FindOpenLane(16);
            Assert.IsTrue(assault.PlaceAt(lane[0]));
            Assert.IsTrue(enemy.PlaceAt(lane[15]));
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            assault.GetComponent<UnitActionPoints>().Refill();
            yield return null;
            var thrower = Object.FindAnyObjectByType<GrenadeThrower>();
            GrenadeExplosion blast = null;
            thrower.Exploded += explosion => blast ??= explosion;
            Assert.IsTrue(thrower.StartThrow(assault, enemy.GridPosition));
            yield return WaitUntil(() => blast != null && !thrower.IsThrowing, "roquette");
            Assert.AreEqual(5, blast.Damage);
            CollectionAssert.Contains(blast.Victims, enemy);
            Assert.AreEqual(1, grenades.Remaining);
        }

        [UnityTest]
        public IEnumerator TheScout_PassesCloser_ThanTheOthers()
        {
            yield return StartMission(MissionType.Elimination, 5170, 1, plan => plan.site = SiteKind.None);
            RemoveEnemies(1);
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            List<GridPosition> lane = FindOpenLane(18);
            Unit guard = Enemies()[0], scout = SquadUnits()[0];
            Assert.IsTrue(guard.PlaceAt(lane[17]));
            Assert.IsTrue(scout.PlaceAt(lane[8]));
            UnitPerks perks = scout.TryGetComponent(out UnitPerks existing) ? existing : scout.gameObject.AddComponent<UnitPerks>();
            perks.Configure(new[] { new SkillModifier(PerkType.Stealth, 3) }, null, string.Empty);
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            yield return null;

            var noticed = new HashSet<GridPosition>();
            awareness.CollectNoticedCells(lane, noticed);
            Assert.IsTrue(noticed.Contains(lane[8]), "9 cases : un autre soldat serait vu");
            awareness.CollectNoticedCells(lane, noticed, scout);
            Assert.IsFalse(noticed.Contains(lane[8]), "9 cases : pas l'éclaireur");
            Assert.IsTrue(noticed.Contains(lane[12]), "5 cases");
            Assert.IsFalse(awareness.CheckForVisibleSoldiers(), "9 cases : il ne remarque rien");
            Assert.IsTrue(SquadConcealment.Active.IsConcealed);

            Assert.IsTrue(scout.PlaceAt(lane[12]));
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            Assert.IsTrue(awareness.CheckForVisibleSoldiers(), "5 cases : trop près");
        }
    }
}
