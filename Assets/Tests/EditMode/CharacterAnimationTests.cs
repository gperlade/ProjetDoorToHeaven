using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests du choix d'animation des personnages (UnitAnimator) : posture jouée et orientation vers la couverture.
    /// Grilles écrites comme les plans : première ligne = nord ; '0' = sol, 'R' = rocher (partielle), 'T' = arbre (totale).
    /// </summary>
    public sealed class CharacterAnimationTests
    {
        private static readonly GridPosition Center = new GridPosition(2, 2);

        private static TacticalGrid BuildGrid(params string[] rows)
        {
            int depth = rows.Length;
            int width = rows[0].Length;
            var grid = new TacticalGrid(width, depth, 1f, Vector3.zero, 0.6f);
            for (int row = 0; row < depth; row++)
            {
                int z = depth - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    char symbol = rows[row][x];
                    bool hasObstacle = symbol == 'R' || symbol == 'T';
                    CoverLevel cover = symbol == 'R' ? CoverLevel.Partial : CoverLevel.Full;
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, 0f, hasObstacle, cover));
                }
            }
            return grid;
        }

        [Test]
        public void MoveState_WalkRunAndCover()
        {
            Assert.AreEqual(UnitMoveState.Walk, UnitAnimator.GetMoveState(true, false, false), "Déplacement à 1 point : marche.");
            Assert.AreEqual(UnitMoveState.Run, UnitAnimator.GetMoveState(true, true, false), "Déplacement à 2 points : course.");
            Assert.AreEqual(UnitMoveState.Run, UnitAnimator.GetMoveState(true, true, true), "La couverture ne compte pas pendant la course.");
            Assert.AreEqual(UnitMoveState.Idle, UnitAnimator.GetMoveState(false, false, false), "À découvert : debout.");
            Assert.AreEqual(UnitMoveState.CoverIdle, UnitAnimator.GetMoveState(false, false, true), "À couvert : accroupi.");
        }

        [Test]
        public void CoverDirection_NoneInOpenGround()
        {
            TacticalGrid open = BuildGrid("00000", "00000", "00000", "00000", "00000");

            Assert.IsFalse(UnitAnimator.TryGetCoverDirection(open, Center, out _));
            Assert.IsFalse(UnitAnimator.TryGetCoverDirection(null, Center, out _), "Sans grille : pas de couverture.");
        }

        [Test]
        public void CoverDirection_FacesTheBestCover()
        {
            TacticalGrid rockNorth = BuildGrid("00000", "00R00", "00000", "00000", "00000");
            TacticalGrid rockNorthTreeEast = BuildGrid("00000", "00R00", "000T0", "00000", "00000");

            Assert.IsTrue(UnitAnimator.TryGetCoverDirection(rockNorth, Center, out GridPosition north));
            Assert.AreEqual(new GridPosition(0, 1), north, "Rocher au nord : le personnage regarde le nord.");

            Assert.IsTrue(UnitAnimator.TryGetCoverDirection(rockNorthTreeEast, Center, out GridPosition east));
            Assert.AreEqual(new GridPosition(1, 0), east, "L'arbre (totale) l'emporte sur le rocher (partielle).");
        }
    }
}
