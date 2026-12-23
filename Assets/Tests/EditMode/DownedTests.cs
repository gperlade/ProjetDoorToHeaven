using System;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests des soldats à terre (étape 33) : compte à rebours de 3 tours, relever un personnage à 0 point,
    /// auteur du dernier coup (ennemis éliminés par soldat), texte de la vignette de l'escouade,
    /// placement du corps couché sur sa case (LyingPlacement), repères des soldats à terre.
    /// </summary>
    public sealed class DownedTests
    {
        private GameObject unitObject;
        private GameObject attackerObject;

        [TearDown]
        public void TearDown()
        {
            if (unitObject != null)
            {
                Object.DestroyImmediate(unitObject);
            }
            if (attackerObject != null)
            {
                Object.DestroyImmediate(attackerObject);
            }
        }

        // ------------------------------------------------------------------
        // BleedOutTimer
        // ------------------------------------------------------------------

        [Test]
        public void BleedOut_DiesAfterThreeTurns()
        {
            var timer = new BleedOutTimer();
            Assert.IsFalse(timer.IsBleeding);
            Assert.IsFalse(timer.Tick(), "Pas de compte à rebours : rien.");

            timer.Start(BleedOutTimer.DefaultTurns);
            Assert.IsTrue(timer.IsBleeding);
            Assert.AreEqual(3, timer.TurnsLeft);
            Assert.IsFalse(timer.Tick());
            Assert.AreEqual(2, timer.TurnsLeft);
            Assert.IsFalse(timer.Tick());
            Assert.AreEqual(1, timer.TurnsLeft);
            Assert.IsTrue(timer.Tick(), "3e fin de tour : il meurt.");
            Assert.IsFalse(timer.IsBleeding);
            Assert.AreEqual(0, timer.TurnsLeft);
            Assert.IsFalse(timer.Tick(), "Une seule mort.");
        }

        [Test]
        public void BleedOut_StopEndsTheCountdown()
        {
            var timer = new BleedOutTimer();
            timer.Start(3);
            timer.Tick();
            timer.Stop();

            Assert.IsFalse(timer.IsBleeding);
            Assert.AreEqual(0, timer.TurnsLeft);
            Assert.IsFalse(timer.Tick(), "Secouru : il ne meurt plus.");
            Assert.Throws<ArgumentOutOfRangeException>(() => timer.Start(0));
        }

        // ------------------------------------------------------------------
        // Relever (HitPoints.Revive, Health.Revive)
        // ------------------------------------------------------------------

        [Test]
        public void HitPointsRevive_OnlyFromZero_ClampedBetweenOneAndMax()
        {
            var hitPoints = new HitPoints(5);
            Assert.AreEqual(0, hitPoints.Revive(3), "Pas à 0 : rien.");
            Assert.AreEqual(5, hitPoints.Current);

            hitPoints.ApplyDamage(5);
            Assert.AreEqual(1, hitPoints.Revive(0), "Au moins 1 point (STABILISER).");
            Assert.IsFalse(hitPoints.IsDead);

            hitPoints.ApplyDamage(5);
            Assert.AreEqual(5, hitPoints.Revive(9), "Jamais plus que le maximum.");
        }

        [Test]
        public void HealthRevive_RaisesRevived_AndCanFallAgain()
        {
            unitObject = new GameObject("Downed_Test");
            Health health = unitObject.AddComponent<Health>();
            int died = 0;
            int revived = 0;
            health.Died += _ => died++;
            health.Revived += _ => revived++;

            Assert.AreEqual(0, health.Revive(2), "Debout : rien.");
            Assert.AreEqual(0, revived);

            health.TakeDamage(health.Max);
            Assert.AreEqual(1, died);
            Assert.AreEqual(3, health.Revive(3));
            Assert.AreEqual(1, revived);
            Assert.AreEqual(3, health.Current);

            health.TakeDamage(3);
            Assert.AreEqual(2, died, "Relevé, il peut retomber.");
        }

        [Test]
        public void TakeDamage_RemembersLastAttacker()
        {
            unitObject = new GameObject("Target_Test");
            Health health = unitObject.AddComponent<Health>();
            attackerObject = new GameObject("Shooter_Test");
            Unit shooter = attackerObject.AddComponent<Unit>();

            health.TakeDamage(1);
            Assert.IsNull(health.LastAttacker, "Dégâts sans auteur.");

            health.TakeDamage(1, shooter);
            Assert.AreSame(shooter, health.LastAttacker);

            health.TakeDamage(0, null);
            Assert.AreSame(shooter, health.LastAttacker, "Aucun dégât : l'auteur ne change pas.");
        }

        // ------------------------------------------------------------------
        // Texte
        // ------------------------------------------------------------------

        [Test]
        public void FormatDowned_ShowsTurnsLeft()
        {
            Assert.AreEqual("À TERRE\n3 tours", SquadListTile.FormatDowned(3));
            Assert.AreEqual("À TERRE\n1 tour", SquadListTile.FormatDowned(1));
            Assert.AreEqual("À TERRE", SquadListTile.FormatDowned(0));
            Assert.AreEqual("À TERRE\n2 tours", DownedMarkersView.FormatLabel(2), "Même texte au-dessus du corps.");
        }

        [Test]
        public void RingMesh_DoubleSided()
        {
            Mesh mesh = DownedMarkersView.BuildRingMesh(0.4f, 0.48f, 40);
            Assert.AreEqual(80, mesh.vertexCount);
            Assert.AreEqual(40 * 12, mesh.triangles.Length, "Dessus et dessous.");
            Assert.AreEqual(0.48f, mesh.bounds.extents.x, 0.001f);
            Assert.AreEqual(0f, mesh.bounds.extents.y, 0.001f, "Anneau plat.");
            Object.DestroyImmediate(mesh);
        }

        // ------------------------------------------------------------------
        // Corps couché (LyingPlacement)
        // ------------------------------------------------------------------

        /// <summary>Pose de fin de l'animation de mort des modèles du projet (tête, pieds, mains, bassin) : chute vers l'avant.</summary>
        private static readonly Vector3[] LyingPose =
        {
            new Vector3(-0.14f, 0.17f, 1.73f), new Vector3(0.05f, 0.05f, 0.41f),
            new Vector3(-0.61f, 0.04f, 1.93f), new Vector3(0.35f, 0.11f, 1.88f), new Vector3(-0.08f, 0.12f, 1.16f)
        };

        private static readonly GridPosition Center = new GridPosition(2, 2);

        /// <summary>Grille 5 × 5 écrite comme les plans (première ligne = nord) : '0' sol, 'T' arbre, '3' sol 0,3 m plus haut.</summary>
        private static TacticalGrid BuildGrid(params string[] rows)
        {
            var grid = new TacticalGrid(5, 5, 1f, Vector3.zero, 0.6f);
            for (int row = 0; row < 5; row++)
            {
                int z = 4 - row;
                for (int x = 0; x < 5; x++)
                {
                    char symbol = rows[row][x];
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, symbol == '3' ? 0.3f : 0f, symbol == 'T', CoverLevel.Full));
                }
            }
            return grid;
        }

        private static Vector3 WorldPoint(Vector3 feet, LyingPlacement.Result result, Vector3 local)
        {
            return feet + result.Offset + Quaternion.Euler(0f, result.Yaw, 0f) * local;
        }

        [Test]
        public void Lying_BodyCenteredOnItsCell_Diagonally()
        {
            TacticalGrid grid = BuildGrid("00000", "00000", "00000", "00000", "00000");
            Vector3 feet = grid.GridToWorld(Center);

            LyingPlacement.Result result = LyingPlacement.Choose(grid, feet, 0f, LyingPose);

            Vector3 head = WorldPoint(feet, result, LyingPose[0]);
            Vector3 feetPoint = WorldPoint(feet, result, LyingPose[1]);
            Assert.AreEqual(Center, grid.WorldToGrid(head), "Sans correction, la tête serait 1,7 m devant, sur la case voisine.");
            Assert.AreEqual(Center, grid.WorldToGrid(feetPoint));
            Vector3 middle = (head + feetPoint) * 0.5f;
            Assert.AreEqual(feet.x, middle.x, 0.01f, "Milieu du corps au centre de la case.");
            Assert.AreEqual(feet.z, middle.z, 0.01f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, result.Yaw)), 60f, "Il tourne peu par rapport à sa chute.");
            Assert.Less(result.Offset.y, 0.02f, "Sol plat : pas besoin de le soulever.");
        }

        [Test]
        public void Lying_NeverIntoObstacles()
        {
            // Soldat adossé à des arbres au nord et à l'ouest (il leur fait face) : il ne tombe pas dedans.
            TacticalGrid grid = BuildGrid("00000", "0TTT0", "0T000", "0T000", "00000");
            Vector3 feet = grid.GridToWorld(Center);

            LyingPlacement.Result result = LyingPlacement.Choose(grid, feet, 0f, LyingPose);

            foreach (Vector3 point in LyingPose)
            {
                Assert.IsTrue(grid.TryGetCell(grid.WorldToGrid(WorldPoint(feet, result, point)), out GridCell cell));
                Assert.IsFalse(cell.HasObstacle, "Aucune partie du corps dans un arbre.");
            }
        }

        [Test]
        public void Lying_LiftedAboveHigherGround()
        {
            // Case en creux : les mains dépassent sur des cases plus hautes de 0,3 m.
            TacticalGrid grid = BuildGrid("33333", "33333", "33033", "33333", "33333");
            Vector3 feet = grid.GridToWorld(Center);

            LyingPlacement.Result result = LyingPlacement.Choose(grid, feet, 0f, LyingPose);

            Assert.Greater(result.Offset.y, 0.2f, "Soulevé pour ne pas entrer dans le sol.");
            Assert.LessOrEqual(result.Offset.y, LyingPlacement.MaxLift);
            Assert.AreEqual(result.Yaw, LyingPlacement.Choose(null, feet, result.Yaw, LyingPose).Yaw, "Sans grille : orientation gardée.");
        }
    }
}
