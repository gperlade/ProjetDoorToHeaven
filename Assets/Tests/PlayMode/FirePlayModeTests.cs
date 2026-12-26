using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Grenade incendiaire en mode Play (étape 124) : explosion, feu qui barre le passage, brûlures, sortie des flammes.</summary>
    public sealed class FirePlayModeTests : MissionPlayModeTestBase
    {
        private static GrenadeData Incendiary() => AssetDatabase.LoadAssetAtPath<GrenadeData>("Assets/Data/Items/Grenade_Incendiary.asset");

        private IEnumerator Throw(Unit soldier, GridPosition target)
        {
            soldier.GetComponent<UnitGrenades>().SetLoadout(Incendiary());
            soldier.GetComponent<UnitActionPoints>().Refill();
            var thrower = Object.FindAnyObjectByType<GrenadeThrower>();
            Assert.IsTrue(thrower.StartThrow(soldier, target));
            yield return WaitUntil(() => !thrower.IsThrowing, "lancer sans fin");
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin");
        }

        [UnityTest]
        public IEnumerator Fire_BurnsWhoStaysInIt_AndEnemiesWalkOut()
        {
            yield return StartMission(MissionType.Recovery, 4244, 2);
            RemoveEnemies(2);
            Unit stunned = Enemies()[0], walker = Enemies()[1];
            SetType(stunned, "jaffa");
            SetType(walker, "jaffa");
            List<GridPosition> lane = FindOpenLane(9);
            Unit soldier = SquadUnits()[0];
            Assert.IsTrue(soldier.PlaceAt(lane[0]));
            yield return Throw(soldier, lane[6]);
            Assert.AreEqual(1, FieldDevices.Active.Devices.Count);
            Assert.IsTrue(grid.IsBurning(lane[6]) && grid.IsBurning(lane[7]) && !grid.IsBurning(lane[4]));
            Assert.AreEqual("FEU · 2 tours", GameObject.Find("FieldDeviceLabel_1").GetComponent<UnityEngine.UI.Text>().text);
            Assert.AreEqual(1, Object.FindAnyObjectByType<FieldDeviceView>().ShownCount);

            // La zone de déplacement du soldat s'arrête aux flammes.
            var moves = Object.FindAnyObjectByType<UnitMoveController>();
            selection.Select(soldier);
            yield return null;
            yield return null;
            Assert.IsTrue(moves.CurrentArea.IsReachable(lane[4]));
            Assert.IsFalse(moves.CurrentArea.IsReachable(lane[5]), "case en feu");

            // Deux ennemis dans les flammes : l'un est assommé et y reste, l'autre en sort.
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            foreach (Unit enemy in new[] { stunned, walker })
            {
                enemy.GetComponent<Health>().SetMaxHealth(20);
                awareness.AlertForTests(awareness.GetGroupId(enemy), true);
            }
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin");
            Assert.IsTrue(stunned.PlaceAt(lane[6]) && walker.PlaceAt(lane[5]));
            Assert.IsTrue(stunned.GetComponent<UnitStun>().TryStun());
            int armor = UnitArmor.GetCurrent(walker);
            var burned = new List<Unit>();
            System.Action<Unit, int> onBurned = (unit, lost) => { burned.Add(unit); Assert.AreEqual(2, lost); };
            FieldDevices.Burned += onBurned;
            yield return EndTurn();
            FieldDevices.Burned -= onBurned;
            CollectionAssert.AreEquivalent(new[] { stunned, walker }, burned);
            Assert.LessOrEqual(walker.GetComponent<Health>().Current, 18);
            Assert.AreEqual(armor, UnitArmor.GetCurrent(walker), "l'armure n'y fait rien");
            Assert.IsTrue(grid.IsBurning(stunned.GridPosition), "assommé, il reste dans les flammes");
            Assert.IsFalse(grid.IsBurning(walker.GridPosition), "il est sorti");

            yield return EndTurn();
            Assert.LessOrEqual(stunned.GetComponent<Health>().Current, 16, "brûlé deux fois");
            Assert.IsEmpty(FieldDevices.Active.Devices);
            Assert.IsFalse(grid.IsBurning(lane[6]), "le feu est éteint");
        }

        [UnityTest]
        public IEnumerator Soldier_BurnsAtTheStartOfHisTurn_AndMachinesDoNot()
        {
            yield return StartMission(MissionType.Recovery, 4244, 2);
            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            SetType(enemy, "canon");
            List<GridPosition> lane = FindOpenLane(9);
            Unit soldier = SquadUnits()[0], friend = SquadUnits()[1];
            friend.GetComponent<Health>().SetMaxHealth(20);
            Assert.IsTrue(soldier.PlaceAt(lane[0]) && friend.PlaceAt(lane[7]));
            FieldDevices.Active.Deploy(soldier, lane[6], Incendiary());
            Assert.IsTrue(enemy.PlaceAt(lane[5]));
            enemy.GetComponent<Health>().SetMaxHealth(20);
            int machine = enemy.GetComponent<Health>().Current;
            var burned = new List<Unit>();
            System.Action<Unit, int> onBurned = (unit, lost) => burned.Add(unit);
            FieldDevices.Burned += onBurned;
            yield return EndTurn();
            FieldDevices.Burned -= onBurned;
            Assert.AreEqual(machine, enemy.GetComponent<Health>().Current, "une machine ne brûle pas");
            CollectionAssert.AreEqual(new[] { friend }, burned);
            Assert.LessOrEqual(friend.GetComponent<Health>().Current, 18, "le feu, et peut-être un tir du canon");

            // Il peut en sortir, à travers les flammes s'il le faut.
            var moves = Object.FindAnyObjectByType<UnitMoveController>();
            selection.Select(friend);
            yield return null;
            yield return null;
            Assert.IsTrue(moves.CurrentArea.IsReachable(lane[8]));
        }

        [UnityTest]
        public IEnumerator Containers_BlowUpInTheFire_AndTheAimAnnouncesIt()
        {
            BeginCampaign(MissionType.Elimination, 4291);
            yield return StartMission(MissionType.Elimination, 4291, 1, plan => plan.site = SiteKind.EarthOutpost);
            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            SetType(enemy, "jaffa");
            enemy.GetComponent<Health>().SetMaxHealth(20);
            List<GridPosition> lane = FindOpenLane(9);
            Unit soldier = SquadUnits()[0];
            GameObject prefab = AssetDatabase.LoadAssetAtPath<StructureKitData>("Assets/Data/Maps/StructureKit.asset").GetProp(MapLayout.BarrelSymbol, SiteKind.EarthOutpost);
            ExplosiveCover drum = Object.Instantiate(prefab, grid.GridToWorld(lane[6]), Quaternion.identity).GetComponent<ExplosiveCover>();
            drum.Configure("Fût d'essai", 4, 1, 50);
            Object.FindAnyObjectByType<GridManager>().RescanCell(lane[6]);
            Assert.IsTrue(soldier.PlaceAt(lane[0]) && enemy.PlaceAt(lane[7]));

            var thrower = Object.FindAnyObjectByType<GrenadeThrower>();
            var victims = new List<Unit>();
            var covers = new List<DestructibleCover>();
            thrower.PreviewChain(lane[5], 1, 2, new List<GridPosition>(), victims, covers, true);
            CollectionAssert.AreEquivalent(new[] { enemy }, victims, "touché par le fût, pas par la grenade");
            CollectionAssert.Contains(covers, drum.GetComponent<DestructibleCover>());

            int before = enemy.GetComponent<Health>().Current + UnitArmor.GetCurrent(enemy);
            yield return Throw(soldier, lane[5]);
            Assert.IsTrue(drum == null, "le fût a sauté");
            Assert.AreEqual(before - 4, enemy.GetComponent<Health>().Current + UnitArmor.GetCurrent(enemy));
        }
    }
}
