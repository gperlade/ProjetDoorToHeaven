using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Atelier (étape 47) dans les vraies scènes : commande depuis la base, puis équipement fabriqué porté en mission.</summary>
    public sealed class WorkshopPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Base_OrdersAndCancelsAProduction_FromTheWindow()
        {
            CampaignSession.End();
            yield return SceneManager.LoadSceneAsync("Base", LoadSceneMode.Single);
            yield return null;
            CampaignState state = CampaignSession.Current;
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Generator, 1, 0, 1));
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.Workshop, 1, 1, 1));
            state.trinium = 10;
            WorkshopRecipe plates = FindRecipe("Recipe_TriniumPlates");
            foreach (ResearchData required in plates.RequiredResearch)
            {
                state.research.Add(new ResearchProgress { id = required.name, completed = true });
            }

            var window = Object.FindAnyObjectByType<WorkshopHud>();
            Assert.IsFalse(window.IsOpen);
            GameObject.Find("WorkshopButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(window.IsOpen);
            Assert.IsTrue(Object.FindAnyObjectByType<BaseClock>().IsPaused);

            window.Select(plates);
            StringAssert.Contains("Plaques de trinium", AllTexts(GameObject.Find("WorkshopPanel")));
            long budget = state.budget;
            var order = GameObject.Find("WorkshopStartButton").GetComponent<Button>();
            Assert.IsTrue(order.interactable);
            order.onClick.Invoke();
            Assert.AreEqual(1, state.production.Count);
            Assert.AreEqual(budget - plates.Cost, state.budget);
            Assert.AreEqual(10 - plates.Trinium, state.trinium);
            StringAssert.Contains("Atelier : Plaques de trinium", GameObject.Find("ProjectsLabel").GetComponent<Text>().text);

            // ANNULER dans la file : tout est remboursé.
            Button cancel = null;
            foreach (Button button in GameObject.Find("WorkshopPanel").GetComponentsInChildren<Button>())
            {
                Text label = button.GetComponentInChildren<Text>();
                if (label != null && label.text == "ANNULER")
                {
                    cancel = button;
                }
            }
            Assert.IsNotNull(cancel);
            cancel.onClick.Invoke();
            Assert.AreEqual(0, state.production.Count);
            Assert.AreEqual(budget, state.budget);
            Assert.AreEqual(10, state.trinium);
            window.Close();
            Assert.IsFalse(window.IsOpen);
        }

        [UnityTest]
        public IEnumerator Mission_UsesTheAccessory_AndTheStunGrenade()
        {
            CampaignState state = BeginCampaign(MissionType.Elimination, 4280);
            state.soldiers[0].weaponId = "Weapon_KullDisruptor";
            state.soldiers[0].itemId = "Gear_TriniumPlates";
            state.soldiers[1].itemId = "Grenade_Stun";
            yield return StartMission(MissionType.Elimination, 4280);
            RemoveEnemies(3);
            List<Unit> enemies = Enemies();
            Assert.AreEqual(3, enemies.Count);
            List<Unit> squad = SquadUnits();
            Unit shooter = squad[0];
            Unit thrower = squad[1];
            if (shooter.GetComponent<UnitGrenades>().HasGrenade)
            {
                (shooter, thrower) = (thrower, shooter);
            }

            // L'accessoire donne son effet et ne se lance pas.
            Assert.AreEqual(2, UnitPerks.Get(shooter, PerkType.Health));
            Assert.IsFalse(shooter.GetComponent<UnitGrenades>().HasGrenade);
            Assert.AreEqual("Grenade étourdissante", thrower.GetComponent<UnitGrenades>().Data.DisplayName);

            SetType(enemies[0], "jaffa");
            SetType(enemies[1], EnemyTypeData.SuperSoldierKey);
            SetType(enemies[2], "jaffa");
            List<GridPosition> lane = FindOpenLane(9);
            Assert.IsTrue(shooter.PlaceAt(lane[0]));
            Assert.IsTrue(enemies[0].PlaceAt(lane[6]));
            Assert.IsTrue(enemies[1].PlaceAt(lane[7]));
            Assert.IsTrue(enemies[2].PlaceAt(lane[8]));

            // Perturbateur : 5 dégâts de plus contre un super-soldat, rien contre un jaffa.
            WeaponData weapon = shooter.GetComponent<Combatant>().Weapon;
            Assert.AreEqual(5, weapon.SuperSoldierBonus);
            var prediction = new ShotPrediction();
            prediction.Compute(grid, shooter, shooter.GetComponent<Combatant>(), enemies[0]);
            int ordinary = prediction.MaxDamage;
            prediction.Compute(grid, shooter, shooter.GetComponent<Combatant>(), enemies[1]);
            Assert.AreEqual(ordinary + 5, prediction.MaxDamage);

            // Grenade étourdissante : le jaffa perd son tour, le super-soldat résiste ; personne n'est mis hors de combat.
            var grenades = Object.FindAnyObjectByType<GrenadeThrower>();
            GrenadeExplosion explosion = null;
            grenades.Exploded += done => explosion = done;
            Time.timeScale = 20f;
            thrower.GetComponent<UnitActionPoints>().Refill();
            int health = enemies[0].GetComponent<Health>().Current;
            Assert.IsTrue(grenades.StartThrow(thrower, lane[7]));
            yield return WaitUntil(() => explosion != null && !grenades.IsThrowing, "pas d'explosion");
            Assert.IsTrue(explosion.IsStun);
            Assert.IsTrue(UnitStun.IsStunned(enemies[0]));
            Assert.IsFalse(UnitStun.IsStunned(enemies[1]));
            Assert.IsTrue(UnitStun.IsStunned(enemies[2]));
            Assert.AreEqual(health - explosion.Damage, enemies[0].GetComponent<Health>().Current);
            Assert.IsFalse(thrower.GetComponent<UnitGrenades>().HasGrenade);
        }

        private static string AllTexts(GameObject root)
        {
            var all = new System.Text.StringBuilder();
            foreach (Text text in root.GetComponentsInChildren<Text>())
            {
                all.AppendLine(text.text);
            }
            return all.ToString();
        }

        private static WorkshopRecipe FindRecipe(string id)
        {
            foreach (WorkshopRecipe recipe in Resources.FindObjectsOfTypeAll<WorkshopRecipe>())
            {
                if (recipe.name == id)
                {
                    return recipe;
                }
            }
            Assert.Fail("fabrication non chargée : " + id);
            return null;
        }
    }
}
