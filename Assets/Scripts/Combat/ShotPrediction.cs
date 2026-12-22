using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Prévision d'un tir, affichée dans le panneau de visée avant de tirer :
    /// chance de toucher, détail des bonus et malus, couverture de la cible, dégâts possibles et coup critique.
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

        /// <summary>Chance qu'un tir réussi soit critique, en pourcentage (caractéristique de l'arme).</summary>
        public int CriticalChance { get; private set; }

        /// <summary>Dégâts ajoutés par un coup critique.</summary>
        public int CriticalBonusDamage { get; private set; }

        /// <summary>Vrai si la cible a des couvertures, mais aucune face au tireur.</summary>
        public bool IsTargetFlanked { get; private set; }

        /// <summary>Vrai si la cible s'est mise à l'abri (bonus seulement si elle est couverte face au tireur).</summary>
        public bool IsTargetHunkered { get; private set; }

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
            IsTargetFlanked = TargetCover == CoverLevel.None && CoverEvaluator.HasAnyCover(grid, targetCell);
            IsTargetHunkered = target.TryGetComponent(out UnitHunker hunker) && hunker.IsActive;
            int hunkerBonus = IsTargetHunkered ? hunker.DefenseBonus : 0;

            float heightAboveTarget = grid.GetCell(shooter.GridPosition).SurfaceHeight - grid.GetCell(targetCell).SurfaceHeight;
            WeaponData weapon = shooterCombat.Weapon;
            int weaponAimModifier = 0;
            int closeRangeBonus = 0;
            if (weapon != null)
            {
                weaponAimModifier = weapon.AimModifier;
                // Distance à vol d'oiseau entre les centres des cases, en nombre de cases.
                Vector3 offset = grid.GetFlatCellCenter(targetCell) - grid.GetFlatCellCenter(shooter.GridPosition);
                offset.y = 0f;
                closeRangeBonus = weapon.GetCloseRangeBonus(offset.magnitude / grid.CellSize);
            }

            HitChance = HitChanceCalculator.Calculate(shooterCombat.Aim, TargetCover, heightAboveTarget, modifiers, reactionPenalty,
                hunkerBonus, weaponAimModifier, weapon != null ? weapon.DisplayName : null, closeRangeBonus, UnitSuppression.GetPenalty(shooter));

            MinDamage = weapon != null ? weapon.MinDamage : 0;
            MaxDamage = weapon != null ? weapon.MaxDamage : 0;
            CriticalChance = weapon != null ? weapon.CriticalChance : 0;
            CriticalBonusDamage = weapon != null ? weapon.CriticalBonusDamage : 0;
        }
    }
}
