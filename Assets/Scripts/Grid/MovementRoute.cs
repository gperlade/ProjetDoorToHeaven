using System;
using System.Collections.Generic;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Trajet choisi par le joueur (étape 130), logique pure : des points de passage, reliés par le chemin le plus court. Le dernier point
    /// sert de départ à la suite : la zone accessible est recalculée depuis lui, avec les pas qui restent (GridPathfinder, stepsBefore).
    /// </summary>
    public sealed class MovementRoute
    {
        /// <summary>De quoi contourner n'importe quoi, sans noyer le trajet sous les repères.</summary>
        public const int MaxPoints = 6;

        private readonly List<GridPosition> path = new List<GridPosition>();   // du départ au dernier point, bornes comprises
        private readonly List<GridPosition> points = new List<GridPosition>();
        private readonly List<int> lengths = new List<int>();                  // longueur de path avant chaque point, pour revenir en arrière
        private readonly List<GridPosition> leg = new List<GridPosition>();

        public bool IsEmpty => points.Count == 0;

        /// <summary>Pas déjà utilisés pour arriver au dernier point.</summary>
        public int Steps => Math.Max(0, path.Count - 1);

        public IReadOnlyList<GridPosition> Points => points;

        /// <summary>Dernier point de passage (à ne lire que si IsEmpty est faux).</summary>
        public GridPosition End => points[points.Count - 1];

        public void Clear()
        {
            path.Clear();
            points.Clear();
            lengths.Clear();
        }

        /// <summary>Ajoute un point : area est la zone accessible depuis le point précédent (ou depuis le soldat). False s'il est hors d'atteinte.</summary>
        public bool TryAdd(ReachableArea area, GridPosition cell)
        {
            if (area == null || points.Count >= MaxPoints || (!IsEmpty && cell == End) || !area.TryGetPath(cell, leg))
            {
                return false;
            }
            lengths.Add(path.Count);
            AppendLeg(path);
            points.Add(cell);
            return true;
        }

        /// <summary>Retire le dernier point. False s'il n'y en a pas.</summary>
        public bool RemoveLast()
        {
            if (IsEmpty)
            {
                return false;
            }
            int last = points.Count - 1;
            path.RemoveRange(lengths[last], path.Count - lengths[last]);
            points.RemoveAt(last);
            lengths.RemoveAt(last);
            return true;
        }

        /// <summary>
        /// Trajet entier jusqu'à cette case, en passant par tous les points. Case hors d'atteinte : false, et result s'arrête au dernier point
        /// (vide sans point de passage).
        /// </summary>
        public bool TryGetPath(ReachableArea area, GridPosition destination, List<GridPosition> result)
        {
            result.Clear();
            result.AddRange(path);
            if (!IsEmpty && destination == End)
            {
                return true;
            }
            if (area == null || !area.TryGetPath(destination, leg))
            {
                return false;
            }
            AppendLeg(result);
            return true;
        }

        /// <summary>Ajoute le tronçon calculé ; sa première case est déjà la dernière du trajet.</summary>
        private void AppendLeg(List<GridPosition> target)
        {
            for (int i = target.Count > 0 ? 1 : 0; i < leg.Count; i++)
            {
                target.Add(leg[i]);
            }
        }
    }
}
