using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Plateformes d'anneaux de transport de la carte (étape 97), logique pure testée : dans quelles missions il y en a, et où. Deux
    /// plateformes de 3 × 3 cases reliées entre elles : la première près de l'arrivée de l'escouade, la seconde à l'écart du site ennemi.
    /// </summary>
    public static class RingPadRules
    {
        /// <summary>Cases de part et d'autre du centre : 1 donne 3 × 3 cases.</summary>
        public const int Radius = 1;
        /// <summary>Tours avant de pouvoir s'en resservir (celui de l'activation compris).</summary>
        public const int RestTurns = 2;
        public const int MinLevel = 2;
        /// <summary>Distances, en cases : entre les plateformes, entre la seconde et le site, et entre la seconde et un ennemi posté.</summary>
        public const int MinSpacing = 14;
        public const int MinSiteDistance = 6;
        public const int MinEnemyDistance = 4;
        private const float BestArrivalDistance = 8f;
        private const float BestSiteDistance = 9f;

        /// <summary>Vrai si des anneaux ont un sens ici : pas en défense (l'escouade ne va nulle part), ni chez les Réplicateurs.</summary>
        public static bool IsPossible(MissionPlan plan)
        {
            return plan != null && plan.IsSet && !plan.testMap && !plan.infested && plan.type != MissionType.Defense && !plan.IsInsideBase
                && plan.type != MissionType.Ambush // étape 122 : elles mèneraient trop près de la porte
                && plan.type != MissionType.Escort; // étape 154 : un raccourci, et on les prendrait pour ceux de l'émissaire
        }

        /// <summary>Des anneaux dans cette mission ? D'après sa graine ; deux fois plus souvent à bord d'un vaisseau goa'uld.</summary>
        public static bool Draw(MissionPlan plan, int chance)
        {
            if (!IsPossible(plan) || plan.threatLevel < MinLevel)
            {
                return false;
            }
            var random = new MapRandom(unchecked(plan.seed * 83 + 577)); // suite à part : la carte et les ennemis ne changent pas
            return random.Next(0, 100) < (plan.IsInsideShip ? chance * 2 : chance);
        }

        /// <summary>
        /// Choisit les deux centres. arrival et site : milieu de la zone d'arrivée et du site ennemi ; isBlocked : cases à laisser libres
        /// (arrivée, ennemis postés, objectif). Faux si la carte n'a pas deux places qui conviennent.
        /// </summary>
        public static bool TryChoose(TacticalGrid grid, Vector2 arrival, Vector2 site, Func<GridPosition, bool> isBlocked,
            IReadOnlyList<GridPosition> enemies, MapRandom random, out GridPosition near, out GridPosition far)
        {
            near = far = default;
            HashSet<GridPosition> reachable = FindReachable(grid, arrival);
            var nearOptions = new List<(GridPosition cell, float score)>();
            var farOptions = new List<(GridPosition cell, float score)>();
            for (int z = Radius; z < grid.Depth - Radius; z++)
            {
                for (int x = Radius; x < grid.Width - Radius; x++)
                {
                    var center = new GridPosition(x, z);
                    float tie = random.NextFloat(); // tiré pour chaque case : le résultat ne dépend pas des cases refusées
                    if (!reachable.Contains(center) || !IsPadPossible(grid, center, isBlocked))
                    {
                        continue;
                    }
                    float toArrival = Vector2.Distance(arrival, new Vector2(x, z));
                    float toSite = Vector2.Distance(site, new Vector2(x, z));
                    nearOptions.Add((center, 2f * tie - Mathf.Abs(toArrival - BestArrivalDistance)));
                    if (toSite >= MinSiteDistance && IsFarFrom(center, enemies))
                    {
                        // Derrière ou sur le côté du site, vu de l'arrivée : c'est tout l'intérêt.
                        farOptions.Add((center, 3f * tie + 0.4f * toArrival - Mathf.Abs(toSite - BestSiteDistance)));
                    }
                }
            }
            nearOptions.Sort((first, second) => second.score.CompareTo(first.score));
            farOptions.Sort((first, second) => second.score.CompareTo(first.score));
            foreach ((GridPosition first, float _) in nearOptions)
            {
                foreach ((GridPosition second, float _) in farOptions)
                {
                    if (GetDistance(first, second) >= MinSpacing)
                    {
                        near = first;
                        far = second;
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Vrai si cette case est sur la plateforme de ce centre.</summary>
        public static bool IsOnPad(GridPosition cell, GridPosition center)
        {
            return cell.Level == center.Level && GetDistance(cell, center) <= Radius;
        }

        /// <summary>Même place sur l'autre plateforme.</summary>
        public static GridPosition GetDestination(GridPosition cell, GridPosition from, GridPosition to)
        {
            return new GridPosition(cell.X - from.X + to.X, cell.Z - from.Z + to.Z, to.Level);
        }

        /// <summary>« ANNEAUX », « ANNEAUX · prêts dans 2 tours ».</summary>
        public static string FormatLabel(int turnsLeft)
        {
            return turnsLeft <= 0 ? "ANNEAUX" : $"ANNEAUX · prêts dans {turnsLeft} tour{(turnsLeft > 1 ? "s" : string.Empty)}";
        }

        /// <summary>Neuf cases dégagées, à la même hauteur, sans mur entre elles ni toit au-dessus.</summary>
        private static bool IsPadPossible(TacticalGrid grid, GridPosition center, Func<GridPosition, bool> isBlocked)
        {
            float height = grid.GetCell(center).SurfaceHeight;
            for (int dz = -Radius; dz <= Radius; dz++)
            {
                for (int dx = -Radius; dx <= Radius; dx++)
                {
                    var position = new GridPosition(center.X + dx, center.Z + dz);
                    if (!grid.TryGetCell(position, out GridCell cell) || !cell.IsWalkable || cell.HasAnyEdge || grid.HasUpperLevel(position.X, position.Z)
                        || Mathf.Abs(cell.SurfaceHeight - height) > 0.05f || (isBlocked != null && isBlocked(position)))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static bool IsFarFrom(GridPosition cell, IReadOnlyList<GridPosition> enemies)
        {
            for (int i = 0; enemies != null && i < enemies.Count; i++)
            {
                if (GetDistance(cell, enemies[i]) < MinEnemyDistance)
                {
                    return false;
                }
            }
            return true;
        }

        private static int GetDistance(GridPosition first, GridPosition second)
        {
            return Mathf.Max(Mathf.Abs(first.X - second.X), Mathf.Abs(first.Z - second.Z));
        }

        /// <summary>Cases où l'on peut aller à pied depuis l'arrivée : personne ne reste coincé de l'autre côté.</summary>
        private static HashSet<GridPosition> FindReachable(TacticalGrid grid, Vector2 arrival)
        {
            var reached = new HashSet<GridPosition>();
            var open = new Queue<GridPosition>();
            var start = new GridPosition(Mathf.RoundToInt(arrival.x), Mathf.RoundToInt(arrival.y));
            for (int distance = 0; distance <= 4 && open.Count == 0; distance++)
            {
                for (int dz = -distance; dz <= distance && open.Count == 0; dz++)
                {
                    for (int dx = -distance; dx <= distance && open.Count == 0; dx++)
                    {
                        var position = new GridPosition(start.X + dx, start.Z + dz);
                        if (grid.TryGetCell(position, out GridCell cell) && cell.IsWalkable)
                        {
                            open.Enqueue(position);
                            reached.Add(position);
                        }
                    }
                }
            }
            var neighbors = new List<GridPosition>();
            while (open.Count > 0)
            {
                grid.GetReachableNeighbors(open.Dequeue(), neighbors);
                foreach (GridPosition neighbor in neighbors)
                {
                    if (reached.Add(neighbor))
                    {
                        open.Enqueue(neighbor);
                    }
                }
            }
            return reached;
        }
    }
}
