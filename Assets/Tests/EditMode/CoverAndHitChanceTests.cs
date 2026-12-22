using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de la couverture (CoverEvaluator) et de la chance de toucher (HitChanceCalculator).
    ///
    /// Les grilles s'écrivent comme les plans de cartes : la première ligne est le nord.
    ///   '0' à '3' = niveau de la case (1 m par niveau)
    ///   'r'       = rampe (surface à 0,5 m)
    ///   'R'       = rocher (couverture partielle), 'T' = arbre (couverture totale)
    /// Dans la plupart des tests, la cible est au centre (2, 2) d'une grille de 5 × 5.
    /// </summary>
    public sealed class CoverAndHitChanceTests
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
                    float height = symbol == 'r' ? 0.5f : char.IsDigit(symbol) ? symbol - '0' : 0f;
                    bool hasObstacle = symbol == 'R' || symbol == 'T';
                    CoverLevel cover = symbol == 'R' ? CoverLevel.Partial : CoverLevel.Full;
                    grid.SetCell(new GridCell(new GridPosition(x, z), true, height, hasObstacle, cover));
                }
            }
            return grid;
        }

        /// <summary>Couverture de la cible au centre, face à un tireur décalé de (dx, dz) par rapport à elle.</summary>
        private static CoverLevel CoverFrom(TacticalGrid grid, int dx, int dz)
        {
            return CoverEvaluator.GetCover(grid, Center, new GridPosition(Center.X + dx, Center.Z + dz));
        }

        // ------------------------------------------------------------------
        // Couverture
        // ------------------------------------------------------------------

        [Test]
        public void OpenGround_GivesNoCover()
        {
            TacticalGrid grid = BuildGrid("00000", "00000", "00000", "00000", "00000");

            Assert.AreEqual(CoverLevel.None, CoverFrom(grid, 0, 8));
            Assert.AreEqual(CoverLevel.None, CoverFrom(grid, 5, -5));
        }

        [Test]
        public void RockBetweenTargetAndShooter_GivesPartialCover()
        {
            TacticalGrid grid = BuildGrid("00000", "00R00", "00000", "00000", "00000");

            Assert.AreEqual(CoverLevel.Partial, CoverFrom(grid, 0, 8));
        }

        [Test]
        public void TreeBetweenTargetAndShooter_GivesFullCover()
        {
            TacticalGrid grid = BuildGrid("00000", "00T00", "00000", "00000", "00000");

            Assert.AreEqual(CoverLevel.Full, CoverFrom(grid, 0, 8));
        }

        [Test]
        public void ShooterBehindTheTarget_IgnoresTheCover()
        {
            TacticalGrid grid = BuildGrid("00000", "00T00", "00000", "00000", "00000");

            Assert.AreEqual(CoverLevel.None, CoverFrom(grid, 0, -8));
        }

        [Test]
        public void Flanking_IgnoresTheCover()
        {
            // Arbre au nord ; tireur pile à l'est : il a pris la cible de flanc.
            TacticalGrid grid = BuildGrid("00000", "00T00", "00000", "00000", "00000");

            Assert.AreEqual(CoverLevel.None, CoverFrom(grid, 8, 0));
        }

        [Test]
        public void Cone_ProtectsUpTo60DegreesFromTheCoverSide()
        {
            TacticalGrid grid = BuildGrid("00000", "00R00", "00000", "00000", "00000");

            Assert.AreEqual(CoverLevel.Partial, CoverFrom(grid, 1, 2), "Environ 27° : protégé.");
            Assert.AreEqual(CoverLevel.Partial, CoverFrom(grid, 3, 2), "Environ 56° : encore protégé.");
            Assert.AreEqual(CoverLevel.None, CoverFrom(grid, 4, 2), "Environ 63° : de flanc.");
        }

        [Test]
        public void HigherBlock_GivesCoverDependingOnItsHeightAboveTheTarget()
        {
            Assert.AreEqual(CoverLevel.Partial, CoverFrom(BuildGrid("00000", "00100", "00000", "00000", "00000"), 0, 8), "1 niveau au-dessus.");
            Assert.AreEqual(CoverLevel.Full, CoverFrom(BuildGrid("00000", "00200", "00000", "00000", "00000"), 0, 8), "2 niveaux au-dessus.");
            Assert.AreEqual(CoverLevel.Partial, CoverFrom(BuildGrid("00000", "00300", "00200", "00000", "00000"), 0, 8),
                "La hauteur se compare à celle de la cible (niveau 2 face à un bloc de niveau 3).");
        }

        [Test]
        public void RampOrLowerGround_GivesNoCover()
        {
            Assert.AreEqual(CoverLevel.None, CoverFrom(BuildGrid("00000", "00r00", "00000", "00000", "00000"), 0, 8), "Une rampe (0,5 m) ne protège pas.");
            Assert.AreEqual(CoverLevel.None, CoverFrom(BuildGrid("11111", "11011", "11111", "11111", "11111"), 0, 8), "Un creux ne protège pas.");
        }

        [Test]
        public void SeveralSides_TheBestCoverCounts()
        {
            // Rocher au nord, arbre à l'est ; tireur au nord-est (45°) : les deux côtés lui font face.
            TacticalGrid grid = BuildGrid("00000", "00R00", "000T0", "00000", "00000");

            Assert.AreEqual(CoverLevel.Full, CoverFrom(grid, 4, 4));
            Assert.AreEqual(CoverLevel.Partial, CoverFrom(grid, -1, 6), "Depuis le nord-ouest, seul le rocher protège.");
        }

        [Test]
        public void ShooterStandingOnTheCoverBlock_GetsNoCoverPenalty()
        {
            // Bloc de niveau 1 au nord de la cible, et le tireur se tient dessus, juste à côté d'elle.
            TacticalGrid grid = BuildGrid("00000", "00100", "00000", "00000", "00000");

            Assert.AreEqual(CoverLevel.None, CoverFrom(grid, 0, 1));
        }

        // ------------------------------------------------------------------
        // Chance de toucher
        // ------------------------------------------------------------------

        [Test]
        public void HitChance_AppliesEachRule()
        {
            Assert.AreEqual(70, HitChanceCalculator.Calculate(70, CoverLevel.None, 0f), "À découvert.");
            Assert.AreEqual(50, HitChanceCalculator.Calculate(70, CoverLevel.Partial, 0f), "Couverture partielle : −20.");
            Assert.AreEqual(30, HitChanceCalculator.Calculate(70, CoverLevel.Full, 0f), "Couverture totale : −40.");
            Assert.AreEqual(80, HitChanceCalculator.Calculate(70, CoverLevel.None, 1f), "Un niveau plus haut : +10.");
            Assert.AreEqual(40, HitChanceCalculator.Calculate(70, CoverLevel.Full, 2f), "Couverture totale et hauteur.");
        }

        [Test]
        public void HitChance_HeightBonusNeedsAFullLevel()
        {
            Assert.AreEqual(70, HitChanceCalculator.Calculate(70, CoverLevel.None, 0.5f), "Depuis une rampe : pas de bonus.");
            Assert.AreEqual(70, HitChanceCalculator.Calculate(70, CoverLevel.None, -1f), "Plus bas que la cible : pas de malus.");
        }

        [Test]
        public void HitChance_StaysBetween5And95()
        {
            Assert.AreEqual(95, HitChanceCalculator.Calculate(100, CoverLevel.None, 1f));
            Assert.AreEqual(5, HitChanceCalculator.Calculate(10, CoverLevel.Full, 0f));
        }

        [Test]
        public void HitChance_HunkerAddsOneCoverStepOnlyWhenCovered()
        {
            Assert.AreEqual(30, HitChanceCalculator.Calculate(70, CoverLevel.Partial, 0f, null, 0, HitChanceCalculator.HunkerBonus), "Partielle à l'abri : −40.");
            Assert.AreEqual(10, HitChanceCalculator.Calculate(70, CoverLevel.Full, 0f, null, 0, HitChanceCalculator.HunkerBonus), "Totale à l'abri : −60.");
            Assert.AreEqual(70, HitChanceCalculator.Calculate(70, CoverLevel.None, 0f, null, 0, HitChanceCalculator.HunkerBonus), "Pris de flanc : aucun bonus.");
        }

        [Test]
        public void HitChance_HunkerAppearsInTheDetail()
        {
            var modifiers = new List<HitModifier>();

            HitChanceCalculator.Calculate(70, CoverLevel.Full, 0f, modifiers, 0, HitChanceCalculator.HunkerBonus);

            Assert.AreEqual(3, modifiers.Count);
            Assert.AreEqual(HitChanceCalculator.HunkerLabel, modifiers[2].Label);
            Assert.AreEqual(-HitChanceCalculator.HunkerBonus, modifiers[2].Value);
        }

        [Test]
        public void HitChance_HunkerUsesTheGivenBonus()
        {
            Assert.AreEqual(25, HitChanceCalculator.Calculate(70, CoverLevel.Partial, 0f, null, 0, 25), "Partielle (−20) et abri réglé à 25.");
            Assert.AreEqual(50, HitChanceCalculator.Calculate(70, CoverLevel.Partial, 0f, null, 0, 0), "Bonus nul : pas d'abri.");
        }

        [Test]
        public void HunkerSettings_DefaultMatchesTheValidatedBonus()
        {
            var settings = ScriptableObject.CreateInstance<HunkerSettings>();
            try
            {
                Assert.AreEqual(HitChanceCalculator.HunkerBonus, settings.DefenseBonus);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void UnitHunker_UsesSettingsAndNotifiesStatusChanges()
        {
            var soldier = new GameObject("Soldier");
            var settings = ScriptableObject.CreateInstance<HunkerSettings>();
            try
            {
                UnitHunker hunker = soldier.AddComponent<UnitHunker>();
                Assert.AreEqual(HitChanceCalculator.HunkerBonus, hunker.DefenseBonus, "Sans réglages : valeur par défaut.");

                hunker.Configure(settings);
                Assert.AreSame(settings, hunker.Settings, "Réglages branchés.");
                Assert.AreEqual(settings.DefenseBonus, hunker.DefenseBonus, "Avec réglages : valeur du fichier.");

                int notifications = 0;
                IUnitStatus status = hunker;
                status.StatusChanged += changed => notifications++;

                hunker.Activate();
                hunker.Activate(); // déjà à l'abri : pas de nouvel avertissement
                Assert.IsTrue(status.IsActive);
                hunker.End();

                Assert.IsFalse(status.IsActive);
                Assert.AreEqual(2, notifications, "Un avertissement au début et un à la fin.");
            }
            finally
            {
                Object.DestroyImmediate(soldier);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Cover_HasAnyCoverAndFlank()
        {
            TacticalGrid open = BuildGrid("00000", "00000", "00000", "00000", "00000");
            TacticalGrid rockNorth = BuildGrid("00000", "00R00", "00000", "00000", "00000");

            Assert.IsFalse(CoverEvaluator.HasAnyCover(open, Center), "Terrain découvert.");
            Assert.IsTrue(CoverEvaluator.HasAnyCover(rockNorth, Center), "Rocher au nord.");

            Assert.IsFalse(CoverEvaluator.IsFlanked(open, Center, new GridPosition(2, -6)), "Sans couverture : à découvert, pas pris de flanc.");
            Assert.IsFalse(CoverEvaluator.IsFlanked(rockNorth, Center, new GridPosition(2, 10)), "Tireur au nord : le rocher protège.");
            Assert.IsTrue(CoverEvaluator.IsFlanked(rockNorth, Center, new GridPosition(2, -6)), "Tireur au sud : pris de flanc.");
            Assert.IsTrue(CoverEvaluator.IsFlanked(rockNorth, Center, new GridPosition(10, 2)), "Tireur à l'est : pris de flanc.");
        }

        [Test]
        public void HitChance_FillsTheDetailForThePanel()
        {
            var modifiers = new List<HitModifier> { new HitModifier("ancien", 1) };

            HitChanceCalculator.Calculate(70, CoverLevel.Partial, 1f, modifiers);

            Assert.AreEqual(3, modifiers.Count, "La liste est vidée puis remplie.");
            Assert.AreEqual(HitChanceCalculator.AimLabel, modifiers[0].Label);
            Assert.AreEqual(70, modifiers[0].Value);
            Assert.AreEqual(HitChanceCalculator.PartialCoverLabel, modifiers[1].Label);
            Assert.AreEqual(-20, modifiers[1].Value);
            Assert.AreEqual(HitChanceCalculator.HeightLabel, modifiers[2].Label);
            Assert.AreEqual(10, modifiers[2].Value);
        }
    }
}
