using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Grid;
using RectInt = UnityEngine.RectInt;
using Vector2Int = UnityEngine.Vector2Int;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Plan de l'intérieur de la base (étape 56), pour la mission « Défense de la base ». Le plan des salles est toujours le même,
    /// comme une vraie base ; la graine choisit seulement le côté (plan retourné ou non) et les caisses, fûts et barricades.
    /// Au sud, la salle de la porte ; derrière sa vitre, la salle de contrôle ; un grand couloir ; au nord, la salle du générateur.
    /// Les salles sont écrites ci-dessous en cases (x vers l'est, z vers le nord), sans la marge d'une case autour de la base.
    /// </summary>
    public static class BaseMapPlanner
    {
        /// <summary>Taille de la carte, marge d'une case comprise (les murs du bord ont besoin d'une case de chaque côté).</summary>
        public const int Width = InnerWidth + 2 * Margin;
        public const int Depth = InnerDepth + 2 * Margin;
        public const float WallHeight = 2.6f;
        /// <summary>Distance entre l'anneau et le centre de la zone où les ennemis arrivent.</summary>
        public const int ArrivalDistance = 4;

        private const int InnerWidth = 36;
        private const int InnerDepth = 31;
        private const int Margin = InteriorDraft.Margin;

        private static readonly RectInt GateRoom = new RectInt(10, 0, 16, 13);
        private static readonly RectInt ControlRoom = new RectInt(13, 13, 10, 3);
        private static readonly RectInt MainCorridor = new RectInt(0, 16, 36, 3);
        private static readonly RectInt GeneratorRoom = new RectInt(11, 19, 14, 12);
        private static readonly RectInt[] Airlocks = { new RectInt(10, 13, 3, 3), new RectInt(23, 13, 3, 3) };
        private static readonly RectInt[] SideCorridors =
        {
            new RectInt(7, 0, 3, 16), new RectInt(26, 0, 3, 16), new RectInt(8, 19, 3, 12), new RectInt(25, 19, 3, 12)
        };
        private static readonly RectInt[] SideRooms =
        {
            new RectInt(0, 0, 7, 8), new RectInt(0, 8, 7, 8), new RectInt(29, 0, 7, 8), new RectInt(29, 8, 7, 8),
            new RectInt(0, 19, 8, 6), new RectInt(0, 25, 8, 6), new RectInt(28, 19, 8, 6), new RectInt(28, 25, 8, 6)
        };

        /// <summary>Portes : case et côté de cette case où se trouve la porte.</summary>
        private static readonly (int x, int z, CardinalDirection side)[] Doors =
        {
            // Salle de la porte : deux doubles portes sur les côtés, et une vers chaque sas.
            (10, 5, CardinalDirection.West), (10, 6, CardinalDirection.West), (25, 5, CardinalDirection.East), (25, 6, CardinalDirection.East),
            (11, 12, CardinalDirection.North), (24, 12, CardinalDirection.North),
            // Sas, salle de contrôle, couloir.
            (11, 15, CardinalDirection.North), (24, 15, CardinalDirection.North), (13, 14, CardinalDirection.West), (22, 14, CardinalDirection.East),
            (18, 15, CardinalDirection.North),
            // Salle du générateur.
            (17, 19, CardinalDirection.South), (18, 19, CardinalDirection.South), (11, 25, CardinalDirection.West), (24, 25, CardinalDirection.East),
            // Réserve, armurerie, infirmerie, briefing, dortoirs, laboratoire, ordinateurs.
            (6, 4, CardinalDirection.East), (6, 12, CardinalDirection.East), (29, 4, CardinalDirection.West), (29, 12, CardinalDirection.West),
            (7, 22, CardinalDirection.East), (7, 28, CardinalDirection.East), (28, 22, CardinalDirection.West), (28, 28, CardinalDirection.West)
        };

        private static readonly Vector2Int Gate = new Vector2Int(18, 3);
        private static readonly Vector2Int Generator = new Vector2Int(18, 25);
        /// <summary>Commande de l'iris (étape 72), contre la vitre de la salle de contrôle, face à la porte.</summary>
        private static readonly Vector2Int Console = new Vector2Int(18, 13);
        /// <summary>Devant l'anneau, une zone toujours libre : les ennemis y arrivent.</summary>
        private static readonly RectInt ArrivalArea = new RectInt(14, 2, 9, 8);
        private static readonly Vector2Int[] SoldierCells =
        {
            new Vector2Int(17, 17), new Vector2Int(19, 17), new Vector2Int(14, 17), new Vector2Int(22, 17), new Vector2Int(11, 17),
            new Vector2Int(25, 17), new Vector2Int(8, 17), new Vector2Int(28, 17), new Vector2Int(16, 14)
        };
        /// <summary>Où se tiennent les occupants, groupe par groupe : générateur, couloir, puis les salles du nord et les couloirs des côtés.</summary>
        private static readonly RectInt[] OccupiedAreas =
        {
            GeneratorRoom, new RectInt(3, 16, 30, 3), new RectInt(0, 19, 8, 6), new RectInt(28, 19, 8, 6), new RectInt(29, 8, 7, 8),
            new RectInt(0, 8, 7, 8), new RectInt(0, 25, 8, 6)
        };
        /// <summary>Base occupée : les deux gardes sortent de la porte devant l'équipe.</summary>
        private static readonly Vector2Int[] RecaptureGuardCells = { new Vector2Int(15, 8), new Vector2Int(21, 8) };
        private static readonly Vector2Int[] GuardCells =
        {
            new Vector2Int(11, 14), new Vector2Int(24, 14), new Vector2Int(17, 21), new Vector2Int(19, 21)
        };

        /// <summary>Plan complet pour ce nombre de soldats (gardes en plus). La même graine redonne la même base.</summary>
        public static MapLayout Generate(int seed, int soldierCount)
        {
            var plan = new Plan(seed);
            plan.BuildRooms();
            plan.PlaceGate();
            plan.PlacePeople(Math.Max(1, Math.Min(SoldierCells.Length, soldierCount)));
            plan.Furnish();

            List<string> errors = plan.Layout.Validate();
            if (errors.Count > 0)
            {
                throw new InvalidOperationException($"Plan de la base invalide (graine {seed}) : {string.Join(" ; ", errors)}");
            }
            return plan.Layout;
        }

        /// <summary>
        /// La même base, occupée (étape 123) : l'équipe arrive par la porte, les ennemis tiennent les salles. Le premier groupe, celui du chef, garde
        /// le générateur ; les autres sont dans le couloir et les salles du nord, hors de vue de la porte.
        /// </summary>
        public static MapLayout GenerateOccupied(int seed, int soldierCount, IReadOnlyList<string[]> groups, IReadOnlyList<EnemyGroupBehavior> behaviors)
        {
            var plan = new Plan(seed);
            plan.BuildRooms();
            plan.PlaceGate(false);
            plan.PlaceSquadAtGate(Math.Max(1, Math.Min(9, soldierCount)));
            plan.PlaceOccupants(groups, behaviors);
            plan.Furnish();

            List<string> errors = plan.Layout.Validate();
            if (errors.Count > 0)
            {
                throw new InvalidOperationException($"Plan de la base occupée invalide (graine {seed}) : {string.Join(" ; ", errors)}");
            }
            return plan.Layout;
        }

        /// <summary>Case du générateur de la base.</summary>
        public static Vector2Int GetGeneratorCell(MapLayout layout)
        {
            (int dx, int dz) = MapLayout.GetOffset(layout.GateFacing);
            return layout.GateCell + new Vector2Int(dx, dz) * (Generator.y - Gate.y);
        }

        /// <summary>Case au centre de la zone d'arrivée des ennemis, devant l'anneau.</summary>
        public static Vector2Int GetArrivalCell(MapLayout layout)
        {
            (int dx, int dz) = MapLayout.GetOffset(layout.GateFacing);
            return layout.GateCell + new Vector2Int(dx, dz) * ArrivalDistance;
        }

        /// <summary>Case de la commande de l'iris, dans la salle de contrôle (étape 72).</summary>
        public static Vector2Int GetConsoleCell(MapLayout layout)
        {
            (int dx, int dz) = MapLayout.GetOffset(layout.GateFacing);
            return layout.GateCell + new Vector2Int(dx, dz) * (Console.y - Gate.y);
        }

        /// <summary>Un plan en cours : les salles sont dessinées par InteriorDraft, comme celles du vaisseau goa'uld.</summary>
        private sealed class Plan
        {
            private readonly MapRandom random;
            private readonly InteriorDraft draft;

            public MapLayout Layout => draft.Layout;

            public Plan(int seed)
            {
                random = new MapRandom(unchecked(seed * 41 + 23));
                bool mirrored = random.Chance(0.5f);
                MapLayout layout = MapLayout.CreateEmpty(Width, Depth);
                layout.SetSite(SiteKind.StargateBase, new RectInt(Margin, Margin, InnerWidth, InnerDepth));
                draft = new InteriorDraft(layout, random, InnerWidth, mirrored, StructureStyle.Metal, WallHeight);
            }

            public void BuildRooms()
            {
                draft.AddRoom(MainCorridor, false);
                foreach (RectInt corridor in SideCorridors)
                {
                    draft.AddRoom(corridor, false);
                }
                foreach (RectInt room in SideRooms)
                {
                    draft.AddRoom(room, true);
                }
                draft.AddRoom(GateRoom, true);
                foreach (RectInt airlock in Airlocks)
                {
                    draft.AddRoom(airlock, true);
                }
                int control = draft.AddRoom(ControlRoom, true);
                draft.AddRoom(GeneratorRoom, true);
                draft.WallAround(new RectInt(0, 0, InnerWidth, InnerDepth), 0); // le tour de la base : la roche commence derrière

                for (int x = ControlRoom.xMin; x < ControlRoom.xMax; x++)
                {
                    draft.SetEdge(x, ControlRoom.yMin, CardinalDirection.South, EdgeKind.Window, control); // vitre sur la salle de la porte
                }
                foreach ((int x, int z, CardinalDirection side) in Doors)
                {
                    draft.AddPassage(x, z, side, EdgeKind.Door);
                }
            }

            public void PlaceGate(bool hasObjective = true)
            {
                Vector2Int gate = draft.Cell(Gate);
                Layout.SetGate(gate.x, gate.y, CardinalDirection.North);
                draft.ReachStart = GetArrivalCell(Layout);
                foreach (Vector2Int cell in draft.CellsOf(ArrivalArea))
                {
                    draft.Reserved.Add(cell);
                    if (cell.y > gate.y + 1 && cell.y <= gate.y + ArrivalDistance + 1)
                    {
                        Layout.AddDeploymentCell(cell.x, cell.y); // « zone d'arrivée » du plan, comme sur les autres cartes
                    }
                }
                draft.Reserved.Add(draft.Cell(Console));
                Vector2Int generator = draft.Cell(Generator);
                if (hasObjective)
                {
                    Layout.SetObjective(generator.x, generator.y, MapLayout.DeviceSymbol, 0);
                }
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        draft.Reserved.Add(generator + new Vector2Int(dx, dz)); // on tourne autour du générateur
                    }
                }
            }

            /// <summary>Soldats dans le couloir, gardes dans les sas. Déploiement : couloir, sas et salle de contrôle.</summary>
            public void PlacePeople(int soldierCount)
            {
                var starts = new List<Vector2Int>();
                for (int i = 0; i < soldierCount; i++)
                {
                    Vector2Int cell = draft.Cell(SoldierCells[i]);
                    Layout.AddSoldierStart(i + 1, cell.x, cell.y);
                    starts.Add(cell);
                }
                foreach (Vector2Int guard in GuardCells)
                {
                    Layout.AddGuardStart(draft.Cell(guard));
                }
                draft.Reserved.UnionWith(starts);
                draft.Reserved.UnionWith(Layout.GuardStarts);

                var zone = new List<Vector2Int>(draft.CellsOf(MainCorridor));
                zone.AddRange(draft.CellsOf(ControlRoom));
                foreach (RectInt airlock in Airlocks)
                {
                    zone.AddRange(draft.CellsOf(airlock));
                }
                Layout.SetDefense(zone, starts);
            }

            /// <summary>Base occupée : l'équipe sort de la porte, sur deux rangs.</summary>
            public void PlaceSquadAtGate(int soldierCount)
            {
                for (int i = 0; i < soldierCount; i++)
                {
                    Vector2Int cell = draft.Cell(Gate.x - 4 + i % 5 * 2, Gate.y + 3 + i / 5 * 2);
                    Layout.AddSoldierStart(i + 1, cell.x, cell.y);
                }
                foreach (Vector2Int guard in RecaptureGuardCells)
                {
                    Layout.AddGuardStart(draft.Cell(guard)); // les gardes évacués avec le personnel reviennent se battre
                }
            }

            /// <summary>Base occupée : un groupe par endroit, jamais collés, jamais devant une porte.</summary>
            public void PlaceOccupants(IReadOnlyList<string[]> groups, IReadOnlyList<EnemyGroupBehavior> behaviors)
            {
                char letter = 'a';
                for (int i = 0; groups != null && i < groups.Count; i++)
                {
                    int group = i + 1;
                    if (behaviors != null && i < behaviors.Count)
                    {
                        Layout.SetGroupBehavior(group, behaviors[i]);
                    }
                    List<Vector2Int> free = draft.CellsOf(OccupiedAreas[i % OccupiedAreas.Length]);
                    free.RemoveAll(cell => draft.Reserved.Contains(cell));
                    var chosen = new List<Vector2Int>();
                    foreach (string member in groups[i])
                    {
                        for (int tries = 0; tries < 80 && free.Count > 0 && letter <= 'z'; tries++)
                        {
                            Vector2Int cell = free[random.Next(0, free.Count)];
                            if (chosen.Exists(other => Math.Max(Math.Abs(other.x - cell.x), Math.Abs(other.y - cell.y)) < 2))
                            {
                                continue;
                            }
                            chosen.Add(cell);
                            free.Remove(cell);
                            draft.Reserved.Add(cell);
                            Layout.AddEnemy(letter++, cell.x, cell.y, group, member);
                            break;
                        }
                    }
                }
            }

            /// <summary>Couvertures : colonnes toujours à la même place, puis caisses, fûts et barricades tirés d'après la graine.</summary>
            public void Furnish()
            {
                foreach (int x in new[] { 13, 22 })
                {
                    draft.TryPlace(draft.Cell(x, 22), MapLayout.ColumnSymbol);
                    draft.TryPlace(draft.Cell(x, 28), MapLayout.ColumnSymbol);
                    draft.TryPlace(draft.Cell(x, 10), MapLayout.ColumnSymbol);
                }
                draft.Scatter(GateRoom, 7);
                draft.Scatter(GeneratorRoom, 8);
                draft.Scatter(MainCorridor, 5);
                draft.Scatter(ControlRoom, 2);
                foreach (RectInt corridor in SideCorridors)
                {
                    draft.Scatter(corridor, 2);
                }
                foreach (RectInt room in SideRooms)
                {
                    draft.Scatter(room, 4);
                }
                // Barricades de sacs de sable en travers du couloir : le passage du milieu reste libre.
                foreach (int x in new[] { 12, 22 })
                {
                    foreach (int z in new[] { MainCorridor.yMin, MainCorridor.yMax - 1 })
                    {
                        Vector2Int cell = draft.Cell(x, z);
                        if (!draft.Reserved.Contains(cell) || random.Chance(0.5f))
                        {
                            Layout.SetEdge(cell.x, cell.y, draft.Side(CardinalDirection.East), EdgeKind.LowWall, StructureStyle.Sandbags, -1, true);
                        }
                    }
                }
            }
        }
    }
}
