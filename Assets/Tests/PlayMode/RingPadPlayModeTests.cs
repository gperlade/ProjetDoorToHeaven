using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Anneaux de transport de la carte (étape 97), en mode Play : place, échange, repos, sauvegarde.</summary>
    public sealed class RingPadPlayModeTests : MissionPlayModeTestBase
    {
        private IEnumerator StartRings(int seed)
        {
            yield return StartMission(MissionType.Elimination, seed, 3, plan => plan.rings = true);
            Assert.IsNotNull(builder.Rings);
            Assert.IsTrue(builder.Rings.IsSet, "la carte a deux places");
        }

        private static GridPosition Offset(GridPosition cell, int dx, int dz) => new GridPosition(cell.X + dx, cell.Z + dz, cell.Level);

        [UnityTest]
        public IEnumerator Rings_SwapEveryoneOnBothPads_ThenRest()
        {
            yield return StartRings(9601);
            TransportRings rings = builder.Rings;
            Unit user = SquadUnits()[0], friend = SquadUnits()[1];
            RemoveEnemies(1);
            Unit enemy = Enemies()[0];
            SetBehavior(new List<Unit> { enemy }, EnemyGroupBehavior.Assault);
            selection.Select(user);
            Assert.IsFalse(rings.CanInteract(user), "pas encore sur la plateforme");

            // Deux soldats sur la première, dont un à la place exacte de l'ennemi posté sur la seconde.
            Assert.IsTrue(user.PlaceAt(rings.First));
            Assert.IsTrue(friend.PlaceAt(Offset(rings.First, 1, -1)));
            Assert.IsTrue(enemy.PlaceAt(rings.Second));
            user.GetComponent<UnitActionPoints>().Refill();
            yield return null;
            Assert.AreEqual("ACTIVER LES ANNEAUX", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.AreEqual(rings.Second, user.GridPosition);
            Assert.AreEqual(Offset(rings.Second, 1, -1), friend.GridPosition);
            Assert.AreEqual(rings.First, enemy.GridPosition);
            Assert.AreSame(user, grid.GetCell(rings.Second).Occupant);
            Assert.AreSame(enemy, grid.GetCell(rings.First).Occupant);
            Assert.Less(Vector3.Distance(user.transform.position, grid.GridToWorld(rings.Second)), 0.1f);
            Assert.AreEqual(1, user.GetComponent<UnitActionPoints>().Current);
            Assert.IsTrue(Object.FindAnyObjectByType<EnemyAwareness>().IsEnemyAlerted(enemy), "emporté, il sait que nous sommes là");

            // Repos : rien au tour suivant, prêts au tour d'après.
            Assert.AreEqual(2, rings.TurnsLeft);
            Assert.IsFalse(rings.CanInteract(user));
            yield return null;
            StringAssert.Contains("prêts dans 2 tours", GameObject.Find("RingPadLabel_1").GetComponent<Text>().text);
            enemy.MarkEliminated();
        }

        [UnityTest]
        public IEnumerator Rings_AreFoundOnEveryKindOfMap()
        {
            int found = 0;
            string[] environments = { "forest", "desert", "snow" };
            for (int i = 0; i < environments.Length; i++)
            {
                string environment = environments[i];
                yield return StartMission(MissionType.Sabotage, 9610 + i, 4, plan => { plan.rings = true; plan.environmentId = environment; });
                found += builder.Rings.IsSet ? 1 : 0;
            }
            Assert.GreaterOrEqual(found, 2, "la plupart des cartes ont la place");
        }

        [UnityTest]
        public IEnumerator Rings_KeepTheirPlaceAndTheirRest_InASave()
        {
            yield return StartRings(9601);
            TransportRings rings = builder.Rings;
            Unit user = SquadUnits()[0];
            Assert.IsTrue(user.PlaceAt(rings.First));
            user.GetComponent<UnitActionPoints>().Refill();
            selection.Select(user);
            yield return null;
            Assert.IsTrue(interact.TryInteract());
            string saved = JsonUtility.ToJson(rings.Capture());
            GridPosition first = rings.First, second = rings.Second;

            yield return StartRings(9601);
            Assert.AreEqual(first, builder.Rings.First, "la même carte redonne les mêmes places");
            Assert.AreEqual(0, builder.Rings.TurnsLeft);
            builder.Rings.RestoreState(JsonUtility.FromJson<RingSnapshot>(saved));
            Assert.AreEqual(second, builder.Rings.Second);
            Assert.AreEqual(2, builder.Rings.TurnsLeft);
        }
    }
}
