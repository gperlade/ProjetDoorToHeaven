using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using Vector2Int = UnityEngine.Vector2Int;

namespace DoorToHeaven.Maps
{
    /// <summary>Embuscade (étape 122) : l'équipe commence loin de la porte, et les ennemis se placent d'après elle.</summary>
    public static partial class MapGenerator
    {
        private sealed partial class Generation
        {
            /// <summary>Points de départ essayés avant d'accepter celui qui a le plus de place autour.</summary>
            private const int AmbushStartTries = 60;

            /// <summary>Départ de l'équipe, puis les deux groupes ennemis. Tirage à part : le reste de la carte ne change pas.</summary>
            public void PlaceAmbush()
            {
                if (settings.Mission != MissionType.Ambush)
                {
                    return;
                }
                ComputeDistances();
                ComputeZoneDistances();
                var ambushRandom = new MapRandom(unchecked(seed * 101 + 743));
                Vector2Int start = ChooseAmbushStart(ambushRandom);
                SetStartZone(start, AmbushRules.StartRadius, true, 0);

                Dictionary<Vector2Int, int> fromStart = FloodFrom(start, int.MaxValue);
                char letter = 'a';
                PlaceAmbushGroup(AmbushRules.BlockersGroup, ref letter, ambushRandom, cell => IsOnTheWay(cell, start, fromStart), IsFarEnough);
                PlaceAmbushGroup(AmbushRules.GateGuardsGroup, ref letter, ambushRandom, cell => IsNearGate(cell, fromStart) && IsFarEnough(cell), IsFarEnough);

                // Carte sans place au bon endroit : n'importe où, assez loin pour que l'équipe reste dissimulée.
                bool IsFarEnough(Vector2Int cell) => fromStart.ContainsKey(cell) && Vector2Int.Distance(cell, start) >= AmbushRules.BlockersMinDistance
                    && Vector2Int.Distance(cell, start) <= AmbushRules.MaxWalk + AmbushRules.GateGuardsMaxWalk;
            }

            /// <summary>Une case dehors, à bonne distance de marche de la porte et loin d'elle à vol d'oiseau, avec de quoi se couvrir.</summary>
            private Vector2Int ChooseAmbushStart(MapRandom ambushRandom)
            {
                var options = new List<(Vector2Int cell, float score)>();
                for (int minimum = AmbushRules.MinWalk; options.Count == 0 && minimum > 0; minimum -= 4)
                {
                    for (int z = 2; z < depth - 2; z++)
                    {
                        for (int x = 2; x < width - 2; x++)
                        {
                            if (distances[x, z] >= minimum && distances[x, z] <= AmbushRules.MaxWalk && zoneDistances[x, z] >= minimum * 0.6f
                                && IsWalkable(x, z) && Layout.GetRamp(x, z) == RampDirection.None && !Layout.IsUnderRoof(x, z))
                            {
                                options.Add((new Vector2Int(x, z), CountCover(x, z) + ambushRandom.NextFloat() * 5f));
                            }
                        }
                    }
                }
                if (options.Count == 0)
                {
                    throw new InvalidOperationException($"Aucun départ possible pour l'embuscade (graine {seed}).");
                }
                options.Sort((first, second) => second.score.CompareTo(first.score));
                int wanted = 2 * Layout.SoldierStarts.Count + 4;
                Vector2Int best = options[0].cell;
                int bestRoom = -1;
                for (int i = 0; i < options.Count && i < AmbushStartTries && bestRoom < wanted; i++)
                {
                    int room = Math.Min(wanted, FloodFrom(options[i].cell, AmbushRules.StartRadius).Count);
                    if (room > bestRoom)
                    {
                        bestRoom = room;
                        best = options[i].cell;
                    }
                }
                return best;
            }

            private bool IsOnTheWay(Vector2Int cell, Vector2Int start, Dictionary<Vector2Int, int> fromStart)
            {
                return fromStart.TryGetValue(cell, out int walk) && walk >= AmbushRules.BlockersMinWalk && walk <= AmbushRules.BlockersMaxWalk
                    && distances[cell.x, cell.y] >= 0 && walk + distances[cell.x, cell.y] <= distances[start.x, start.y] + AmbushRules.MaxDetour
                    && Vector2Int.Distance(cell, start) >= AmbushRules.BlockersMinDistance;
            }

            private bool IsNearGate(Vector2Int cell, Dictionary<Vector2Int, int> fromStart)
            {
                int walk = distances[cell.x, cell.y];
                return walk >= AmbushRules.GateGuardsMinWalk && walk <= AmbushRules.GateGuardsMaxWalk
                    && fromStart.TryGetValue(cell, out int fromSquad) && fromSquad >= AmbushRules.GateGuardsMinSquadWalk;
            }

            /// <summary>Un groupe sur les cases permises : autour de l'une d'elles, à couvert de préférence, jamais collés.</summary>
            private void PlaceAmbushGroup(int group, ref char letter, MapRandom ambushRandom, Func<Vector2Int, bool> isAllowed, Func<Vector2Int, bool> isPossible)
            {
                string[] members = settings.EnemyGroups != null && group <= settings.EnemyGroups.Count ? settings.EnemyGroups[group - 1] : null;
                if (members == null || members.Length == 0)
                {
                    return;
                }
                if (settings.GroupBehaviors != null && group <= settings.GroupBehaviors.Count)
                {
                    Layout.SetGroupBehavior(group, settings.GroupBehaviors[group - 1]);
                }
                List<Vector2Int> allowed = CollectFreeCells(isAllowed);
                if (allowed.Count < members.Length * 4)
                {
                    allowed = CollectFreeCells(isPossible);
                }
                if (allowed.Count == 0)
                {
                    return;
                }
                Vector2Int center = allowed[ambushRandom.Next(0, allowed.Count)];
                var options = new List<(Vector2Int cell, float score)>();
                foreach (Vector2Int cell in allowed)
                {
                    options.Add((cell, CountCover(cell.x, cell.y) * 1.5f - Vector2Int.Distance(cell, center) * 0.6f + ambushRandom.NextFloat() * 0.5f));
                }
                options.Sort((first, second) => second.score.CompareTo(first.score));
                var chosen = new List<Vector2Int>();
                foreach ((Vector2Int cell, float _) in options)
                {
                    if (chosen.Count >= members.Length || letter > 'z')
                    {
                        break;
                    }
                    if (IsTouching(chosen, cell))
                    {
                        continue;
                    }
                    enemyCells[cell.x, cell.y] = true;
                    Layout.AddEnemy(letter++, cell.x, cell.y, group, members[chosen.Count]);
                    chosen.Add(cell);
                }
            }

            private List<Vector2Int> CollectFreeCells(Func<Vector2Int, bool> isAllowed)
            {
                var cells = new List<Vector2Int>();
                for (int z = 1; z < depth - 1; z++)
                {
                    for (int x = 1; x < width - 1; x++)
                    {
                        var cell = new Vector2Int(x, z);
                        if (IsWalkable(x, z) && !enemyCells[x, z] && Layout.GetRamp(x, z) == RampDirection.None && isAllowed(cell))
                        {
                            cells.Add(cell);
                        }
                    }
                }
                return cells;
            }

            /// <summary>Cases qu'on atteint à pied depuis center en maximum pas au plus, avec leur distance. order : les mêmes, de la plus proche à la plus éloignée.</summary>
            private Dictionary<Vector2Int, int> FloodFrom(Vector2Int center, int maximum, List<Vector2Int> order = null)
            {
                order?.Add(center);
                var steps = new Dictionary<Vector2Int, int> { [center] = 0 };
                frontier.Clear();
                frontier.Enqueue(center);
                while (frontier.Count > 0)
                {
                    Vector2Int current = frontier.Dequeue();
                    if (steps[current] >= maximum)
                    {
                        continue;
                    }
                    foreach ((int dx, int dz) in Directions)
                    {
                        var next = new Vector2Int(current.x + dx, current.y + dz);
                        if (!steps.ContainsKey(next) && CanStep(current.x, current.y, next.x, next.y))
                        {
                            steps[next] = steps[current] + 1;
                            order?.Add(next);
                            frontier.Enqueue(next);
                        }
                    }
                }
                return steps;
            }

            /// <summary>
            /// L'escouade commence autour de center au lieu de la porte. Départs : les cases les plus proches, à minimumSteps pas au moins, jamais
            /// collés les uns aux autres si la place le permet.
            /// </summary>
            private void SetStartZone(Vector2Int center, int radius, bool includeCenter, int minimumSteps)
            {
                var reached = new List<Vector2Int>();
                Dictionary<Vector2Int, int> steps = FloodFrom(center, radius, reached);
                var cells = new List<Vector2Int>();
                foreach (Vector2Int cell in reached)
                {
                    if ((includeCenter || cell != center) && Layout.GetRamp(cell.x, cell.y) == RampDirection.None)
                    {
                        cells.Add(cell);
                    }
                }
                var starts = new List<Vector2Int>();
                foreach (Vector2Int cell in cells)
                {
                    if (steps[cell] >= minimumSteps && !IsTouching(starts, cell))
                    {
                        starts.Add(cell);
                    }
                }
                foreach (Vector2Int cell in cells)
                {
                    if (!starts.Contains(cell))
                    {
                        starts.Add(cell);
                    }
                }
                if (starts.Count < Layout.SoldierStarts.Count)
                {
                    throw new InvalidOperationException($"Pas assez de place pour l'escouade (graine {seed}).");
                }
                Layout.SetDefense(cells, starts);
            }
        }
    }
}
