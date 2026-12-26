using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Piratage d'un canon de défense goa'uld (étape 94), logique pure testée. Comme le spécialiste de XCOM 2, le Scientifique agit à distance,
    /// avec un risque d'échec ; au contact, il réussit toujours.
    /// </summary>
    public static class HackRules
    {
        /// <summary>Distance du piratage, en cases (diagonales comprises).</summary>
        public const int Range = 8;
        /// <summary>Chances sur 100 de réussir à distance.</summary>
        public const int RemoteChance = 65;

        /// <summary>Chances sur 100, 0 si le canon est trop loin.</summary>
        public static int GetChance(int distanceInCells)
        {
            return distanceInCells <= 1 ? 100 : distanceInCells <= Range ? RemoteChance : 0;
        }

        /// <summary>Distance en cases, diagonales comprises.</summary>
        public static int GetDistance(GridPosition from, GridPosition to)
        {
            return Mathf.Max(Mathf.Abs(from.X - to.X), Mathf.Abs(from.Z - to.Z));
        }
    }
}
