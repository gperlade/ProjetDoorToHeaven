using System;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using RectInt = UnityEngine.RectInt;
using Vector2Int = UnityEngine.Vector2Int;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Outil de dessin d'un intérieur : salles, couloirs, portes, objets. Partagé par la base (BaseMapPlanner) et le vaisseau goa'uld
    /// (ShipPlanner). Les salles sont données en cases, sans la marge autour de la carte ; le plan peut être retourné (est et ouest échangés).
    /// </summary>
    internal sealed class InteriorDraft
    {
        /// <summary>Cases laissées libres autour : les murs du bord ont besoin d'une case de chaque côté.</summary>
        public const int Margin = 1;

        private static readonly CardinalDirection[] Sides =
            { CardinalDirection.North, CardinalDirection.East, CardinalDirection.South, CardinalDirection.West };

        private readonly int innerWidth;
        private readonly StructureStyle style;
        private readonly float wallHeight;
        private readonly Queue<Vector2Int> frontier = new Queue<Vector2Int>();
        /// <summary>Numéro du dernier parcours qui a atteint la case : évite un tableau neuf à chaque objet posé.</summary>
        private readonly int[,] reached;
        private int reachPass;

        public MapLayout Layout { get; }
        public MapRandom Random { get; }
        public bool IsMirrored { get; }
        /// <summary>Cases où aucun objet ne peut être posé.</summary>
        public HashSet<Vector2Int> Reserved { get; } = new HashSet<Vector2Int>();
        /// <summary>Case d'où toutes les autres doivent rester accessibles.</summary>
        public Vector2Int ReachStart { get; set; }

        public InteriorDraft(MapLayout layout, MapRandom random, int roomsWidth, bool mirrored, StructureStyle wallStyle, float height)
        {
            Layout = layout;
            layout.HasSolidWalls = true; // étape 121 : on n'ouvre pas la coque d'un vaisseau, ni la roche autour de la base
            Random = random;
            innerWidth = roomsWidth;
            IsMirrored = mirrored;
            style = wallStyle;
            wallHeight = height;
            reached = new int[layout.Width, layout.Depth];
        }

        /// <summary>Case de la carte pour une case du plan des salles.</summary>
        public Vector2Int Cell(int x, int z) => new Vector2Int((IsMirrored ? innerWidth - 1 - x : x) + Margin, z + Margin);

        public Vector2Int Cell(Vector2Int cell) => Cell(cell.x, cell.y);

        public CardinalDirection Side(CardinalDirection side)
        {
            return !IsMirrored ? side
                : side == CardinalDirection.East ? CardinalDirection.West
                : side == CardinalDirection.West ? CardinalDirection.East
                : side;
        }

        /// <summary>Le même rectangle, en cases de la carte.</summary>
        public RectInt Area(RectInt area)
        {
            Vector2Int first = Cell(area.xMin, area.yMin), last = Cell(area.xMax - 1, area.yMax - 1);
            return new RectInt(Math.Min(first.x, last.x), first.y, area.width, area.height);
        }

        public List<Vector2Int> CellsOf(RectInt area)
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
        // Murs et portes
        // ------------------------------------------------------------------

        /// <summary>Une salle (murs autour) ou un couloir (sol seulement : ses murs sont ceux des salles voisines). Retourne son numéro.</summary>
        public int AddRoom(RectInt area, bool hasWalls)
        {
            int index = Layout.AddStructure(new MapStructure
            {
                Area = Area(area),
                Style = style,
                Roof = RoofKind.None, // vue de dessus, comme une maquette : on doit voir les soldats dans les salles
                WallHeight = wallHeight
            });
            if (hasWalls)
            {
                WallAround(area, index);
            }
            return index;
        }

        /// <summary>Des murs sur le tour du rectangle.</summary>
        public void WallAround(RectInt area, int structure)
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

        public void SetEdge(int x, int z, CardinalDirection side, EdgeKind kind, int structure)
        {
            Vector2Int cell = Cell(x, z);
            Layout.SetEdge(cell.x, cell.y, Side(side), kind, style, structure);
        }

        /// <summary>Un passage dans un mur : une porte, ou une ouverture (EdgeKind.None). Rien ne sera posé devant, ni derrière.</summary>
        public void AddPassage(int x, int z, CardinalDirection side, EdgeKind kind)
        {
            Vector2Int cell = Cell(x, z);
            SetEdge(x, z, side, kind, Layout.GetStructureAt(cell.x, cell.y));
            Reserved.Add(cell);
            (int dx, int dz) = MapLayout.GetOffset(side);
            Reserved.Add(Cell(x + dx, z + dz));
        }

        // ------------------------------------------------------------------
        // Objets
        // ------------------------------------------------------------------

        /// <summary>Caisses et tonneaux posés au hasard dans une salle.</summary>
        public void Scatter(RectInt area, int count)
        {
            List<Vector2Int> cells = CellsOf(area);
            for (int attempt = 0; attempt < 60 && count > 0; attempt++)
            {
                Vector2Int cell = cells[Random.Next(0, cells.Count)];
                if (TryPlace(cell, Random.Chance(0.75f) ? MapLayout.CrateSymbol : MapLayout.BarrelSymbol))
                {
                    count--;
                }
            }
        }

        /// <summary>Pose un objet si la case est libre et si toutes les autres cases restent accessibles.</summary>
        public bool TryPlace(Vector2Int cell, char symbol)
        {
            if (Reserved.Contains(cell) || Layout.GetObject(cell.x, cell.y) != MapLayout.EmptySymbol || Layout.IsGateFootprint(cell.x, cell.y))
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

        /// <summary>Cases où l'on peut aller depuis ReachStart (les portes s'ouvrent).</summary>
        public int CountReachable()
        {
            reachPass++;
            int count = 1;
            frontier.Clear();
            frontier.Enqueue(ReachStart);
            reached[ReachStart.x, ReachStart.y] = reachPass;
            while (frontier.Count > 0)
            {
                Vector2Int current = frontier.Dequeue();
                foreach (CardinalDirection side in Sides)
                {
                    (int dx, int dz) = MapLayout.GetOffset(side);
                    int x = current.x + dx, z = current.y + dz;
                    if (Layout.IsInside(x, z) && reached[x, z] != reachPass && Layout.GetObject(x, z) == MapLayout.EmptySymbol
                        && !Layout.IsGateFootprint(x, z) && !Layout.IsEdgeBlocking(current.x, current.y, dx, dz))
                    {
                        reached[x, z] = reachPass;
                        count++;
                        frontier.Enqueue(new Vector2Int(x, z));
                    }
                }
            }
            return count;
        }
    }
}
