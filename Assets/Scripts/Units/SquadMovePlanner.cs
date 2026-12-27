using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Déplacement de groupe (étape 136) : pour une case visée, choisit où va chaque soldat. Chacun s'en approche le plus possible à pied, garde
    /// un peu d'espace avec les autres, préfère une case à couvert, et ne dépense deux points que s'il y gagne vraiment.
    /// Sans scène ni affichage : testé seul.
    /// </summary>
    public sealed class SquadMovePlanner
    {
        /// <summary>Un soldat et la case choisie pour lui.</summary>
        public sealed class Member
        {
            internal GridPosition Origin;
            internal readonly ReachableArea Area = new ReachableArea();

            public Unit Unit { get; internal set; }
            /// <summary>Faux si le soldat reste où il est (déjà sur place, ou aucun chemin).</summary>
            public bool HasOrder { get; internal set; }
            public GridPosition Destination { get; internal set; }
            /// <summary>Points d'action du trajet : 1 ou 2.</summary>
            public int ActionCost { get; internal set; }
        }

        private const int MaxActions = 2;
        // Une case de trajet en moins vaut 2 ; le reste se compare à cela.
        private const int StepWeight = 2;
        private const int SecondActionWeight = 6; // trois cases
        private const int CrowdWeight = 3;
        private const int CoverWeight = 4;        // deux cases

        private readonly GridPathfinder pathfinder = new GridPathfinder();
        private readonly ReachableArea targetArea = new ReachableArea();
        private readonly List<Member> members = new List<Member>();
        private readonly List<Member> spare = new List<Member>();
        private readonly List<Member> order = new List<Member>();
        private readonly List<GridPosition> neighbors = new List<GridPosition>(4);
        private readonly List<GridPosition> standing = new List<GridPosition>();
        private TacticalGrid grid;

        public IReadOnlyList<Member> Members => members;

        /// <summary>Celui qui part en premier, le plus près de la case visée : il laisse la place aux autres (null : personne ne bouge).</summary>
        public Member First
        {
            get
            {
                foreach (Member member in order)
                {
                    if (member.HasOrder)
                    {
                        return member;
                    }
                }
                return null;
            }
        }

        /// <summary>Oublie les soldats, avant un nouveau calcul.</summary>
        public void Clear(TacticalGrid tacticalGrid)
        {
            grid = tacticalGrid;
            spare.AddRange(members);
            members.Clear();
            order.Clear();
            standing.Clear();
        }

        /// <summary>Un camarade qui ne bougera pas (déjà arrivé) : les autres gardent leurs distances avec lui.</summary>
        public void AddStanding(GridPosition cell) => standing.Add(cell);

        /// <summary>Ajoute un soldat : sa case, ses pas par action, ses actions restantes. groundOnly : ne prend pas les échelles (véhicule).</summary>
        public void Add(Unit unit, GridPosition origin, int stepsPerAction, int actions, bool groundOnly)
        {
            Member member = spare.Count > 0 ? spare[spare.Count - 1] : new Member();
            if (spare.Count > 0)
            {
                spare.RemoveAt(spare.Count - 1);
            }
            member.Unit = unit;
            member.Origin = origin;
            member.HasOrder = false;
            pathfinder.ComputeReachableArea(grid, origin, stepsPerAction, Mathf.Min(actions, MaxActions), member.Area, groundOnly);
            members.Add(member);
        }

        /// <summary>Chemin d'un soldat vers la case choisie pour lui.</summary>
        public static bool TryGetPath(Member member, List<GridPosition> path) => member.Area.TryGetPath(member.Destination, path);

        /// <summary>Choisit la case de chacun, du plus proche au plus éloigné de la case visée. Retourne le nombre de soldats qui bougeront.</summary>
        public int Plan(GridPosition target)
        {
            foreach (Member member in members)
            {
                member.HasOrder = false;
            }
            if (grid == null || !grid.TryGetCell(target, out GridCell cell) || !cell.IsWalkable)
            {
                return 0;
            }
            pathfinder.ComputeReachableArea(grid, target, grid.Width * grid.Depth, 1, targetArea); // distances à pied depuis la case visée

            order.Clear();
            order.AddRange(members);
            order.Sort((a, b) => GetOwnDistance(a).CompareTo(GetOwnDistance(b)));
            int count = 0;
            foreach (Member member in order)
            {
                if (Choose(member))
                {
                    count++;
                }
            }
            return count;
        }

        private bool Choose(Member member)
        {
            // HasOrder reste faux pendant la recherche : ce soldat ne se compte pas lui-même parmi ses voisins.
            int ownDistance = GetOwnDistance(member);
            int bestScore = int.MaxValue;
            GridPosition best = default;
            int bestCost = 0;
            foreach (GridPosition cell in member.Area.ReachableCells)
            {
                int distance = targetArea.GetDistance(cell);
                if (distance < 0 || distance >= ownDistance || IsTaken(cell))
                {
                    continue;
                }
                int cost = member.Area.GetActionCost(cell);
                int score = distance * StepWeight + (cost > 1 ? SecondActionWeight : 0);
                if (score - CoverWeight > bestScore)
                {
                    continue; // même à couvert et sans voisin, elle ne serait pas meilleure
                }
                score += CountNeighbors(cell) * CrowdWeight - (CoverEvaluator.HasAnyCover(grid, cell) ? CoverWeight : 0);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = cell;
                    bestCost = cost;
                }
            }
            member.Destination = best;
            member.ActionCost = bestCost;
            member.HasOrder = bestCost > 0;
            return member.HasOrder;
        }

        /// <summary>Pas entre un soldat et la case visée. Sa propre case est occupée (par lui) : on part de ses voisines.</summary>
        private int GetOwnDistance(Member member)
        {
            int best = targetArea.GetDistance(member.Origin);
            if (best >= 0)
            {
                return best;
            }
            best = int.MaxValue;
            grid.GetReachableNeighbors(member.Origin, neighbors);
            foreach (GridPosition neighbor in neighbors)
            {
                int distance = targetArea.GetDistance(neighbor);
                if (distance >= 0 && distance + 1 < best)
                {
                    best = distance + 1;
                }
            }
            return best;
        }

        private bool IsTaken(GridPosition cell)
        {
            foreach (Member other in members)
            {
                if (other.HasOrder && other.Destination == cell)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Camarades qui seront à moins d'une case de celle-ci : serrés, une seule grenade les blesserait tous.</summary>
        private int CountNeighbors(GridPosition cell)
        {
            int count = 0;
            foreach (Member other in members)
            {
                if (other.HasOrder && IsNextTo(other.Destination, cell))
                {
                    count++;
                }
            }
            foreach (GridPosition place in standing)
            {
                if (IsNextTo(place, cell))
                {
                    count++;
                }
            }
            return count;
        }

        private static bool IsNextTo(GridPosition a, GridPosition b)
        {
            return a.Level == b.Level && Mathf.Abs(a.X - b.X) <= 1 && Mathf.Abs(a.Z - b.Z) <= 1;
        }
    }
}
