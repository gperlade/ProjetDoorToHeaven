using DoorToHeaven.Grid;
using DoorToHeaven.Units;

namespace DoorToHeaven.Combat
{
    /// <summary>Tir de réaction qu'un trajet proposé déclencherait (étape 101) : qui tirerait, sur quelle case, et avec quelle chance.</summary>
    public readonly struct ReactionThreat
    {
        public ReactionThreat(Unit shooter, GridPosition cell, int hitChance)
        {
            Shooter = shooter;
            Cell = cell;
            HitChance = hitChance;
        }

        public Unit Shooter { get; }

        /// <summary>Première case du trajet que cet ennemi surveille.</summary>
        public GridPosition Cell { get; }

        public int HitChance { get; }
    }
}
