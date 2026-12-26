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
