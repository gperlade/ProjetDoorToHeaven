using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Calcule la couverture d'une cible face à un tireur (logique pure, testée).
    ///
    /// Règles (GameDesign, section « Combat ») :
    /// - seuls les 4 côtés de la case de la cible comptent (pas de diagonale) ;
    /// - un côté protège s'il contient un obstacle (couverture lue dans la grille) ou un bloc plus haut
    ///   que la case de la cible : 1 niveau de plus = partielle, 2 niveaux ou plus = totale ;
    /// - un côté protège aussi s'il porte un mur, une porte fermée (totale), un muret ou une fenêtre (partielle) :
    ///   étape 40b, murs fins entre les cases ;
    /// - un côté ne protège que si le tireur se trouve en face de lui, dans un cône de 120°
    ///   (60° de part et d'autre) : en dehors, le tireur a pris la cible de flanc ;
    /// - un véhicule de l'équipe arrêté sur la case voisine protège comme un muret (étape 106) ;
    /// - si plusieurs côtés protègent, la meilleure couverture compte.
    /// </summary>
    public static class CoverEvaluator
    {
        /// <summary>Hauteur minimale (en mètres) d'un bloc voisin, au-dessus de la cible, pour une couverture partielle.</summary>
        public const float PartialReliefHeight = 0.75f;

        /// <summary>Hauteur minimale d'un bloc voisin, au-dessus de la cible, pour une couverture totale.</summary>
        public const float FullReliefHeight = 1.75f;

        // Demi-angle du cône de protection : 60°. Un côté protège si l'angle entre sa direction
        // et la direction du tireur est au plus de 60°, soit : avancée × √3 ≥ écart latéral.
        private static readonly float ConeRatio = Mathf.Sqrt(3f);

        /// <summary>Couverture de la case cible face à un tireur placé sur la case shooter.</summary>
        public static CoverLevel GetCover(TacticalGrid grid, GridPosition target, GridPosition shooter)
        {
            if (grid == null || !grid.TryGetCell(target, out GridCell targetCell))
            {
                return CoverLevel.None;
            }

            int toShooterX = shooter.X - target.X;
            int toShooterZ = shooter.Z - target.Z;
            CoverLevel best = CoverLevel.None;

            IReadOnlyList<GridPosition> directions = GridPosition.CardinalDirections;
            for (int i = 0; i < directions.Count; i++)
            {
                GridPosition direction = directions[i];
                GridPosition side = target + direction;
                if (side == shooter || !IsFacing(direction, toShooterX, toShooterZ))
                {
                    continue;
                }

                CoverLevel sideCover = GetSideCover(grid, targetCell, side);
                if (sideCover > best)
                {
                    best = sideCover;
                }
            }
            return best;
        }

        /// <summary>Vrai si au moins un des 4 côtés de la case offre une couverture (quelle que soit la position d'un tireur).</summary>
        public static bool HasAnyCover(TacticalGrid grid, GridPosition position)
        {
            if (grid == null || !grid.TryGetCell(position, out GridCell cell))
            {
                return false;
            }

            IReadOnlyList<GridPosition> directions = GridPosition.CardinalDirections;
            for (int i = 0; i < directions.Count; i++)
            {
                if (GetSideCover(grid, cell, position + directions[i]) != CoverLevel.None)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Vrai si la cible est prise de flanc : elle a des couvertures, mais aucune ne la protège face à ce tireur.
        /// </summary>
        public static bool IsFlanked(TacticalGrid grid, GridPosition target, GridPosition shooter)
        {
            return GetCover(grid, target, shooter) == CoverLevel.None && HasAnyCover(grid, target);
        }

        /// <summary>
        /// Couverture qu'offre le côté "side" à la case cible, quelle que soit la position du tireur :
        /// le mur (ou muret, fenêtre, porte fermée) posé sur ce bord, l'obstacle de la case voisine, ou le relief.
        /// </summary>
        public static CoverLevel GetSideCover(TacticalGrid grid, GridCell targetCell, GridPosition side)
        {
            CoverLevel edgeCover = GetEdgeCover(grid, targetCell, side);
            if (!grid.TryGetCell(side, out GridCell sideCell) || !sideCell.HasGround)
            {
                return edgeCover;
            }

            CoverLevel reliefCover = CoverLevel.None;
            float heightAbove = sideCell.SurfaceHeight - targetCell.SurfaceHeight;
            if (heightAbove >= FullReliefHeight)
            {
                reliefCover = CoverLevel.Full;
            }
            else if (heightAbove >= PartialReliefHeight)
            {
                reliefCover = CoverLevel.Partial;
            }

            CoverLevel best = sideCell.ObstacleCover > reliefCover ? sideCell.ObstacleCover : reliefCover;
            if (best == CoverLevel.None && sideCell.Occupant != null)
            {
                best = sideCell.Occupant.OccupantCover; // étape 106 : un véhicule sert d'abri, tant qu'il reste là
            }
            return edgeCover > best ? edgeCover : best;
        }

        /// <summary>Couverture du mur, muret, fenêtre ou porte posé entre la case cible et sa voisine "side" (None s'il n'y a rien).</summary>
        private static CoverLevel GetEdgeCover(TacticalGrid grid, GridCell targetCell, GridPosition side)
        {
            GridPosition target = targetCell.Position;
            int direction = GridPosition.GetDirectionIndex(side.X - target.X, side.Z - target.Z);
            if (direction < 0)
            {
                return CoverLevel.None;
            }

            CoverLevel cover = targetCell.GetEdge(direction).Cover;
            if (grid.TryGetCell(side, out GridCell sideCell))
            {
                CoverLevel facing = sideCell.GetEdge(GridPosition.GetOppositeDirectionIndex(direction)).Cover;
                if (facing > cover)
                {
                    cover = facing;
                }
            }
            return cover;
        }

        /// <summary>Vrai si ce côté de la cible fait face au tireur : c'est ce qui s'y trouve qui la protège.</summary>
        public static bool IsProtectingSide(GridPosition target, GridPosition direction, GridPosition shooter)
        {
            return target + direction != shooter && IsFacing(direction, shooter.X - target.X, shooter.Z - target.Z);
        }

        /// <summary>Vrai si le tireur se trouve dans le cône de 120° qui fait face à ce côté de la cible.</summary>
        private static bool IsFacing(GridPosition direction, int toShooterX, int toShooterZ)
        {
            // Avancée du tireur dans la direction du côté, et écart sur le côté.
            int forward = toShooterX * direction.X + toShooterZ * direction.Z;
            int lateral = Mathf.Abs(toShooterX * direction.Z - toShooterZ * direction.X);
            return forward > 0 && forward * ConeRatio >= lateral;
        }
    }
}
