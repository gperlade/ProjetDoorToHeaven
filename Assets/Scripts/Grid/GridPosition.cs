using System;
using System.Collections.Generic;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Adresse d'une case de la grille tactique.
    /// X va de l'ouest (0) vers l'est, Z va du sud (0) vers le nord,
    /// comme dans les plans de cartes (Assets/Data/Maps).
    /// Level est l'étage de la case (étape 40b) : 0 pour le sol (dehors, ou l'intérieur d'un bâtiment),
    /// 1 pour le toit praticable qui le recouvre. Une même colonne (X, Z) peut donc avoir deux cases.
    /// </summary>
    public readonly struct GridPosition : IEquatable<GridPosition>
    {
        public static readonly GridPosition North = new GridPosition(0, 1);
        public static readonly GridPosition East = new GridPosition(1, 0);
        public static readonly GridPosition South = new GridPosition(0, -1);
        public static readonly GridPosition West = new GridPosition(-1, 0);

        private static readonly GridPosition[] cardinalDirections = { North, East, South, West };

        /// <summary>Les 4 directions de déplacement autorisées (pas de diagonale), dans l'ordre nord, est, sud, ouest.</summary>
        public static IReadOnlyList<GridPosition> CardinalDirections => cardinalDirections;

        public int X { get; }
        public int Z { get; }

        /// <summary>Étage : 0 = sol, 1 = toit.</summary>
        public int Level { get; }

        /// <summary>Case du sol (étage 0).</summary>
        public GridPosition(int x, int z) : this(x, z, 0)
        {
        }

        public GridPosition(int x, int z, int level)
        {
            X = x;
            Z = z;
            Level = level;
        }

        /// <summary>Même colonne, autre étage.</summary>
        public GridPosition WithLevel(int level) => new GridPosition(X, Z, level);

        /// <summary>
        /// Numéro (0 à 3) d'une des 4 directions de CardinalDirections, d'après son décalage en X et Z
        /// (l'étage est ignoré). -1 si ce n'est pas une des 4 directions.
        /// </summary>
        public static int GetDirectionIndex(int dx, int dz)
        {
            if (dx == 0 && dz == 1) return 0;
            if (dx == 1 && dz == 0) return 1;
            if (dx == 0 && dz == -1) return 2;
            if (dx == -1 && dz == 0) return 3;
            return -1;
        }

        /// <summary>Numéro de la direction opposée (nord ↔ sud, est ↔ ouest).</summary>
        public static int GetOppositeDirectionIndex(int directionIndex) => (directionIndex + 2) % 4;

        // L'addition garde l'étage de a quand b est une direction (étage 0) : a + North est la case au nord, au même étage.
        public static GridPosition operator +(GridPosition a, GridPosition b) => new GridPosition(a.X + b.X, a.Z + b.Z, a.Level + b.Level);
        public static GridPosition operator -(GridPosition a, GridPosition b) => new GridPosition(a.X - b.X, a.Z - b.Z, a.Level - b.Level);
        public static bool operator ==(GridPosition a, GridPosition b) => a.Equals(b);
        public static bool operator !=(GridPosition a, GridPosition b) => !a.Equals(b);

        public bool Equals(GridPosition other) => X == other.X && Z == other.Z && Level == other.Level;
        public override bool Equals(object obj) => obj is GridPosition other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Z, Level);
        public override string ToString() => Level == 0 ? $"({X}, {Z})" : $"({X}, {Z}, étage {Level})";
    }
}
