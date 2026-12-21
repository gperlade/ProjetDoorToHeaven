using System;
using System.Collections.Generic;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Adresse d'une case de la grille tactique.
    /// X va de l'ouest (0) vers l'est, Z va du sud (0) vers le nord,
    /// comme dans les plans de cartes (Assets/Data/Maps).
    /// </summary>
    public readonly struct GridPosition : IEquatable<GridPosition>
    {
        public static readonly GridPosition North = new GridPosition(0, 1);
        public static readonly GridPosition East = new GridPosition(1, 0);
        public static readonly GridPosition South = new GridPosition(0, -1);
        public static readonly GridPosition West = new GridPosition(-1, 0);

        private static readonly GridPosition[] cardinalDirections = { North, East, South, West };

        /// <summary>Les 4 directions de déplacement autorisées (pas de diagonale).</summary>
        public static IReadOnlyList<GridPosition> CardinalDirections => cardinalDirections;

        public int X { get; }
        public int Z { get; }

        public GridPosition(int x, int z)
        {
            X = x;
            Z = z;
        }

        public static GridPosition operator +(GridPosition a, GridPosition b) => new GridPosition(a.X + b.X, a.Z + b.Z);
        public static GridPosition operator -(GridPosition a, GridPosition b) => new GridPosition(a.X - b.X, a.Z - b.Z);
        public static bool operator ==(GridPosition a, GridPosition b) => a.Equals(b);
        public static bool operator !=(GridPosition a, GridPosition b) => !a.Equals(b);

        public bool Equals(GridPosition other) => X == other.X && Z == other.Z;
        public override bool Equals(object obj) => obj is GridPosition other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Z);
        public override string ToString() => $"({X}, {Z})";
    }
}
