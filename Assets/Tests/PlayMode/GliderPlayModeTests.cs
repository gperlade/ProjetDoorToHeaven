using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Planeur de la mort (étape 68), en mode Play : bande annoncée un tour à l'avance, dégâts à ceux qui y restent.</summary>
    public sealed class GliderPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator Glider_MarksAStrip_ThenHitsOnlyTheSoldiersStillInside()
        {
            BeginCampaign(MissionType.Elimination, 4290);
            yield return StartMission(MissionType.Elimination, 4290);
            RemoveEnemies(1);
            Unit guard = Enemies()[0];
            SetType(guard, "unas"); // au contact seulement : il ne peut blesser personne de loin
            var glider = Object.FindAnyObjectByType<GliderController>();
            var awareness = Object.FindAnyObjectByType<EnemyAwareness>();
            Assert.IsNotNull(glider);
            Assert.AreEqual(0, glider.PassesLeft, "menace de niveau 1 : pas de planeur");
            glider.SetPasses(1, 3, 2, 12, Object.FindAnyObjectByType<GrenadeThrower>());
            var announced = new List<bool>();
            glider.Announced += announced.Add;

            // Sans alerte, il ne vient pas.
            yield return EndTurn();
            Assert.IsFalse(glider.IsIncoming);
            Assert.IsEmpty(announced);

            // Alerte : la bande est marquée là où est l'escouade, sans blesser personne.
            Unit first = SquadUnits()[0];
            Unit second = SquadUnits()[1];
            awareness.AlertGroupOf(guard, "essai");
            guard.GetComponent<UnitStun>().TryStun();
            yield return EndTurn();
            yield return null;
            Assert.IsTrue(glider.IsIncoming);
            CollectionAssert.AreEqual(new[] { true }, announced);
            Assert.IsTrue(glider.IsExposed(first) || glider.IsExposed(second));
            Assert.IsTrue(GameObject.Find("DeathGlider").GetComponent<MeshRenderer>().enabled);
            StringAssert.Contains("Planeur en approche", GameObject.Find("ObjectivePanel/BodyLabel").GetComponent<UnityEngine.UI.Text>().text);

            // La bande est gardée par la sauvegarde en mission.
            RectInt strip = glider.Strip;
            GliderSnapshot saved = glider.Capture();
            glider.SetPasses(0, 3, 2, 12, Object.FindAnyObjectByType<GrenadeThrower>());
            Assert.IsFalse(glider.IsIncoming);
            glider.RestoreState(saved);
            Assert.IsTrue(glider.IsIncoming);
            Assert.AreEqual(strip, glider.Strip);

            // Un soldat et un ennemi restent dans la bande, l'autre soldat en sort.
            List<GridPosition> inside = FreeCells(glider, true);
            Assert.IsTrue(first.PlaceAt(inside[0]));
            Assert.IsTrue(guard.PlaceAt(inside[inside.Count - 1]));
            Assert.IsTrue(second.PlaceAt(FreeCells(glider, false)[0]));
            Assert.IsTrue(glider.IsExposed(first));
            Assert.IsFalse(glider.IsExposed(second));
            int firstHealth = first.GetComponent<Health>().Current;
            int secondHealth = second.GetComponent<Health>().Current;
            int guardHealth = guard.GetComponent<Health>().Current;
            guard.GetComponent<UnitStun>().TryStun();
            yield return EndTurn();
            yield return null;
            CollectionAssert.AreEqual(new[] { true, false }, announced);
            Assert.Less(first.GetComponent<Health>().Current, firstHealth, "resté dans la bande");
            Assert.AreEqual(secondHealth, second.GetComponent<Health>().Current, "sorti de la bande");
            Assert.AreEqual(guardHealth, guard.GetComponent<Health>().Current, "le planeur épargne les siens");
            Assert.IsFalse(glider.IsIncoming);
            Assert.AreEqual(0, glider.PassesLeft);
            Assert.IsFalse(GameObject.Find("DeathGlider").GetComponent<MeshRenderer>().enabled);
        }

        [UnityTest]
        public IEnumerator Watchers_ShootItDown_BeforeItFires()
        {
            BeginCampaign(MissionType.Elimination, 4290);
            yield return StartMission(MissionType.Elimination, 4290);
            RemoveEnemies(1);
            Unit guard = Enemies()[0];
            SetType(guard, "unas");
            var glider = Object.FindAnyObjectByType<GliderController>();
            glider.SetPasses(3, 3, 0, 12, Object.FindAnyObjectByType<GrenadeThrower>());
            glider.SetHull(2, 0, new Vector2Int(3, 4)); // une balle suffit
            var crashes = new List<Vector3>();
            var volleys = new List<int>();
            glider.Crashed += crashes.Add;
            glider.FiredUpon += (damage, hull) => volleys.Add(hull);
            Object.FindAnyObjectByType<EnemyAwareness>().AlertGroupOf(guard, "essai");
            guard.GetComponent<UnitStun>().TryStun();
            yield return EndTurn();
            yield return null;
            Assert.IsTrue(glider.IsIncoming);

            // Deux soldats restent dans la bande : l'un en vigilance, l'autre non. Un troisième attend sous un toit s'il y en a un.
            List<GridPosition> inside = FreeCells(glider, true);
            Unit watcher = SquadUnits()[0], other = SquadUnits()[1];
            Assert.IsTrue(watcher.PlaceAt(inside[0]));
            Assert.IsTrue(other.PlaceAt(inside[1]));
            Assert.IsFalse(glider.CanFireAtGlider(watcher), "pas en vigilance");
            watcher.GetComponent<UnitOverwatch>().Activate(Vector3.forward);
            Assert.IsTrue(glider.CanFireAtGlider(watcher), "la direction du cône ne compte pas : il lève son arme");
            Assert.IsFalse(glider.CanFireAtGlider(other));
            int chance = glider.GetHitChance(watcher);
            Assert.That(chance, Is.InRange(5, 95));
            watcher.GetComponent<Combatant>().SetAimBonus(100);
            Object.FindAnyObjectByType<ShotController>().SetRandomSource(new LowRolls());
            int health = watcher.GetComponent<Health>().Current, otherHealth = other.GetComponent<Health>().Current;
            int ammo = watcher.GetComponent<UnitAmmo>().Current;
            guard.GetComponent<UnitStun>().TryStun();
            yield return EndTurn();
            yield return null;
            CollectionAssert.AreEqual(new[] { 0 }, volleys);
            Assert.AreEqual(1, crashes.Count);
            Assert.IsTrue(glider.IsShotDown);
            Assert.AreEqual(0, glider.PassesLeft, "il ne revient plus");
            Assert.AreEqual(ammo - 1, watcher.GetComponent<UnitAmmo>().Current);
            Assert.AreEqual(health, watcher.GetComponent<Health>().Current, "abattu avant d'avoir tiré");
            Assert.AreEqual(otherHealth, other.GetComponent<Health>().Current);

            // La sauvegarde en mission s'en souvient.
            GliderSnapshot saved = glider.Capture();
            Assert.IsTrue(saved.shotDown);

            // Zone sécurisée : l'épave est récupérée.
            Down(guard);
            CampaignState state = CampaignSession.Current;
            yield return WaitUntil(() => state.lastMission != null && state.lastMission.turns > 0, "pas de rapport");
            Assert.IsTrue(state.lastMission.victory);
            Assert.IsTrue(state.lastMission.gliderWreck);
            Assert.GreaterOrEqual(state.lastMission.naquadah, 3);
            Assert.GreaterOrEqual(state.lastMission.trinium, 4);
        }

        /// <summary>Tirages toujours au plus bas : tout tir touche.</summary>
        private sealed class LowRolls : IRandomSource
        {
            public int Range(int minInclusive, int maxExclusive) => minInclusive;
        }

        private List<GridPosition> FreeCells(GliderController glider, bool inStrip)
        {
            var cells = new List<GridPosition>();
            for (int z = 0; z < grid.Depth; z++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    var position = new GridPosition(x, z);
                    if (glider.Strip.Contains(new Vector2Int(x, z)) == inStrip && !builder.Layout.IsUnderRoof(x, z)
                        && grid.TryGetCell(position, out GridCell cell) && cell.IsWalkable && !cell.IsOccupied)
                    {
                        cells.Add(position);
                    }
                }
            }
            return cells;
        }
    }
}
