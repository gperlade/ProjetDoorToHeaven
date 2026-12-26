using System;
using System.Collections.Generic;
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
        private const int Margin = 1;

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

        /// <summary>Un plan en cours : coordonnées des salles converties en cases de la carte (marge, plan retourné).</summary>
        private sealed class Plan
        {
            private readonly MapRandom random;
            private readonly bool mirrored;
            private readonly HashSet<Vector2Int> reserved = new HashSet<Vector2Int>();
            private readonly Queue<Vector2Int> frontier = new Queue<Vector2Int>();

            public MapLayout Layout { get; }

            public Plan(int seed)
            {
                random = new MapRandom(unchecked(seed * 41 + 23));
                mirrored = random.Chance(0.5f);
                Layout = MapLayout.CreateEmpty(Width, Depth);
                Layout.SetSite(SiteKind.StargateBase, new RectInt(Margin, Margin, InnerWidth, InnerDepth));
            }

            private Vector2Int Cell(int x, int z) => new Vector2Int((mirrored ? InnerWidth - 1 - x : x) + Margin, z + Margin);

            private Vector2Int Cell(Vector2Int cell) => Cell(cell.x, cell.y);

            private CardinalDirection Side(CardinalDirection side)
            {
                return !mirrored ? side
                    : side == CardinalDirection.East ? CardinalDirection.West
                    : side == CardinalDirection.West ? CardinalDirection.East
                    : side;
            }

            public void BuildRooms()
            {
                AddRoom(MainCorridor, false);
                foreach (RectInt corridor in SideCorridors)
                {
                    AddRoom(corridor, false);
                }
                foreach (RectInt room in SideRooms)
                {
                    AddRoom(room, true);
                }
                AddRoom(GateRoom, true);
                foreach (RectInt airlock in Airlocks)
                {
                    AddRoom(airlock, true);
                }
                int control = AddRoom(ControlRoom, true);
                AddRoom(GeneratorRoom, true);
                BuildOuterWall();

                for (int x = ControlRoom.xMin; x < ControlRoom.xMax; x++)
                {
                    SetEdge(x, ControlRoom.yMin, CardinalDirection.South, EdgeKind.Window, control); // vitre sur la salle de la porte
                }
                foreach ((int x, int z, CardinalDirection side) in Doors)
                {
                    SetEdge(x, z, side, EdgeKind.Door, Layout.GetStructureAt(Cell(x, z).x, Cell(x, z).y));
                    reserved.Add(Cell(x, z)); // rien devant une porte
                    (int dx, int dz) = MapLayout.GetOffset(side);
                    reserved.Add(Cell(x + dx, z + dz));
                }
            }

            /// <summary>Une salle (murs autour) ou un couloir (sol seulement : ses murs sont ceux des salles voisines).</summary>
            private int AddRoom(RectInt area, bool hasWalls)
            {
                Vector2Int first = Cell(area.xMin, area.yMin), last = Cell(area.xMax - 1, area.yMax - 1);
                int index = Layout.AddStructure(new MapStructure
                {
                    Area = new RectInt(Math.Min(first.x, last.x), first.y, area.width, area.height),
                    Style = StructureStyle.Metal,
                    Roof = RoofKind.None, // vue de dessus, comme une maquette : on doit voir les soldats dans les salles
                    WallHeight = WallHeight
                });
                if (hasWalls)
                {
                    WallAround(area, index);
                }
                return index;
            }

            private void WallAround(RectInt area, int structure)
            {
                for (int x = area.xMin; x < area.xMax; x++)
                {
                    SetEdge(x, area.yMin, CardinalDirection.South, EdgeKind.Wall, structure);
                    SetEdge(x, area.yMax - 1, CardinalDirection.North, EdgeKind.Wall, structure);
                }
                for (int z = area.yMin; z < area.yMax; z++)
                {
                    SetEdge(area.xMin, z, CardinalDirection.West, EdgeKind.Wall, structure);
                    SetEdge(area.xMax - 1, z, CardinalDirection.East, EdgeKind.Wall, structure);
                }
            }

            /// <summary>Le tour de la base : la roche commence derrière.</summary>
            private void BuildOuterWall()
            {
                for (int x = 0; x < InnerWidth; x++)
                {
                    SetEdge(x, 0, CardinalDirection.South, EdgeKind.Wall, 0);
                    SetEdge(x, InnerDepth - 1, CardinalDirection.North, EdgeKind.Wall, 0);
                }
                for (int z = 0; z < InnerDepth; z++)
                {
                    SetEdge(0, z, CardinalDirection.West, EdgeKind.Wall, 0);
                    SetEdge(InnerWidth - 1, z, CardinalDirection.East, EdgeKind.Wall, 0);
                }
            }

            private void SetEdge(int x, int z, CardinalDirection side, EdgeKind kind, int structure)
            {
                Vector2Int cell = Cell(x, z);
                Layout.SetEdge(cell.x, cell.y, Side(side), kind, StructureStyle.Metal, structure);
            }

            public void PlaceGate()
            {
                Vector2Int gate = Cell(Gate);
                Layout.SetGate(gate.x, gate.y, CardinalDirection.North);
                foreach (Vector2Int cell in CellsOf(ArrivalArea))
                {
                    reserved.Add(cell);
                    if (cell.y > gate.y + 1 && cell.y <= gate.y + ArrivalDistance + 1)
                    {
                        Layout.AddDeploymentCell(cell.x, cell.y); // « zone d'arrivée » du plan, comme sur les autres cartes
                    }
                }
                reserved.Add(Cell(Console));
                Vector2Int generator = Cell(Generator);
                Layout.SetObjective(generator.x, generator.y, MapLayout.DeviceSymbol, 0);
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        reserved.Add(generator + new Vector2Int(dx, dz)); // on tourne autour du générateur
                    }
                }
            }

            /// <summary>Soldats dans le couloir, gardes dans les sas. Déploiement : couloir, sas et salle de contrôle.</summary>
            public void PlacePeople(int soldierCount)
            {
                var starts = new List<Vector2Int>();
                for (int i = 0; i < soldierCount; i++)
                {
                    Vector2Int cell = Cell(SoldierCells[i]);
                    Layout.AddSoldierStart(i + 1, cell.x, cell.y);
                    starts.Add(cell);
                }
                foreach (Vector2Int guard in GuardCells)
                {
                    Layout.AddGuardStart(Cell(guard));
                }
                reserved.UnionWith(starts);
                reserved.UnionWith(Layout.GuardStarts);

                var zone = new List<Vector2Int>(CellsOf(MainCorridor));
                zone.AddRange(CellsOf(ControlRoom));
                foreach (RectInt airlock in Airlocks)
                {
                    zone.AddRange(CellsOf(airlock));
                }
                Layout.SetDefense(zone, starts);
            }

            private List<Vector2Int> CellsOf(RectInt area)
            {
                var cells = new List<Vector2Int>(area.width * area.height);
                for (int z = area.yMin; z < area.yMax; z++)
                {
                    for (int x = area.xMin; x < area.xMax; x++)
                    {
                        cells.Add(Cell(x, z));
                    }
                }
                return cells;
            }

            // ------------------------------------------------------------------
            // Couvertures
            // ------------------------------------------------------------------

            /// <summary>Colonnes toujours à la même place, puis caisses, fûts et barricades tirés d'après la graine.</summary>
            public void Furnish()
            {
                foreach (int x in new[] { 13, 22 })
                {
                    TryPlace(Cell(x, 22), MapLayout.ColumnSymbol);
                    TryPlace(Cell(x, 28), MapLayout.ColumnSymbol);
                    TryPlace(Cell(x, 10), MapLayout.ColumnSymbol);
                }
                Scatter(GateRoom, 7);
                Scatter(GeneratorRoom, 8);
                Scatter(MainCorridor, 5);
                Scatter(ControlRoom, 2);
                foreach (RectInt corridor in SideCorridors)
                {
                    Scatter(corridor, 2);
                }
                foreach (RectInt room in SideRooms)
                {
                    Scatter(room, 4);
                }
                // Barricades de sacs de sable en travers du couloir : le passage du milieu reste libre.
                foreach (int x in new[] { 12, 22 })
                {
                    foreach (int z in new[] { MainCorridor.yMin, MainCorridor.yMax - 1 })
                    {
                        Vector2Int cell = Cell(x, z);
                        if (!reserved.Contains(cell) || random.Chance(0.5f))
                        {
                            Layout.SetEdge(cell.x, cell.y, Side(CardinalDirection.East), EdgeKind.LowWall, StructureStyle.Sandbags, -1, true);
                        }
                    }
                }
            }

            private void Scatter(RectInt area, int count)
            {
                List<Vector2Int> cells = CellsOf(area);
                for (int attempt = 0; attempt < 60 && count > 0; attempt++)
                {
                    Vector2Int cell = cells[random.Next(0, cells.Count)];
                    if (TryPlace(cell, random.Chance(0.75f) ? MapLayout.CrateSymbol : MapLayout.BarrelSymbol))
                    {
                        count--;
                    }
                }
            }

            /// <summary>Pose un objet si la case est libre et si toutes les autres cases restent accessibles.</summary>
            private bool TryPlace(Vector2Int cell, char symbol)
            {
                if (reserved.Contains(cell) || Layout.GetObject(cell.x, cell.y) != MapLayout.EmptySymbol || Layout.IsGateFootprint(cell.x, cell.y))
                {
                    return false;
                }
                int before = CountReachable();
                Layout.SetObject(cell.x, cell.y, symbol);
                if (CountReachable() == before - 1)
                {
                    return true;
                }
                Layout.SetObject(cell.x, cell.y, MapLayout.EmptySymbol);
                return false;
            }

            /// <summary>Cases où l'on peut aller depuis l'arrivée des ennemis (les portes s'ouvrent).</summary>
            private int CountReachable()
            {
                var seen = new HashSet<Vector2Int>();
                Vector2Int start = GetArrivalCell(Layout);
                frontier.Clear();
                frontier.Enqueue(start);
                seen.Add(start);
                while (frontier.Count > 0)
                {
                    Vector2Int current = frontier.Dequeue();
                    foreach (CardinalDirection side in Sides)
                    {
                        (int dx, int dz) = MapLayout.GetOffset(side);
                        var next = new Vector2Int(current.x + dx, current.y + dz);
                        if (Layout.IsInside(next.x, next.y) && Layout.GetObject(next.x, next.y) == MapLayout.EmptySymbol
                            && !Layout.IsGateFootprint(next.x, next.y) && !Layout.IsEdgeBlocking(current.x, current.y, dx, dz) && seen.Add(next))
                        {
                            frontier.Enqueue(next);
                        }
                    }
                }
                return seen.Count;
            }

            private static readonly CardinalDirection[] Sides =
                { CardinalDirection.North, CardinalDirection.East, CardinalDirection.South, CardinalDirection.West };
        }
    }
}
