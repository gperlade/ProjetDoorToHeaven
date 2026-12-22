using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Prévision d'un tir, affichée dans le panneau de visée avant de tirer :
    /// chance de toucher, détail des bonus et malus, couverture de la cible et dégâts possibles.
    /// </summary>
    public sealed class ShotPrediction
    {
        private readonly List<HitModifier> modifiers = new List<HitModifier>();

        public Unit Shooter { get; private set; }
        public Unit Target { get; private set; }
        public int HitChance { get; private set; }
        public CoverLevel TargetCover { get; private set; }
        public int MinDamage { get; private set; }
        public int MaxDamage { get; private set; }

        /// <summary>Détail du calcul de la chance de toucher (précision, couverture, hauteur).</summary>
        public IReadOnlyList<HitModifier> Modifiers => modifiers;

        /// <summary>Recalcule la prévision pour un tireur et une cible placés sur la grille.</summary>
        internal void Compute(TacticalGrid grid, Unit shooter, Combatant shooterCombat, Unit target)
        {
            ComputeAt(grid, shooter, shooterCombat, target, target.GridPosition, 0);
        }

        /// <summary>
        /// Recalcule la prévision pour une cible qui se trouve sur une case donnée (par exemple un garde en plein
        /// déplacement, dont la case réservée est la destination), avec un éventuel malus de tir de réaction.
        /// </summary>
        internal void ComputeAt(TacticalGrid grid, Unit shooter, Combatant shooterCombat, Unit target, GridPosition targetCell, int reactionPenalty)
        {
            Shooter = shooter;
            Target = target;
            TargetCover = CoverEvaluator.GetCover(grid, targetCell, shooter.GridPosition);

            float heightAboveTarget = grid.GetCell(shooter.GridPosition).SurfaceHeight - grid.GetCell(targetCell).SurfaceHeight;
            HitChance = HitChanceCalculator.Calculate(shooterCombat.Aim, TargetCover, heightAboveTarget, modifiers, reactionPenalty);

            WeaponData weapon = shooterCombat.Weapon;
            MinDamage = weapon != null ? weapon.MinDamage : 0;
            MaxDamage = weapon != null ? weapon.MaxDamage : 0;
        }
    }
}
