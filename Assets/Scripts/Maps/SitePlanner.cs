using System;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Plan du site principal d'une carte générée (étape 40b) : son emplacement loin de la porte des étoiles,
    /// ses bâtiments (murs, pièces, portes, fenêtres, toit, échelle), ses objets de décor, ses chemins,
    /// et les éléments isolés semés ailleurs (murets, caisses, colonnes).
    /// Utilisé par MapGenerator ; tout est tiré avec la graine de la carte (même graine, même site).
    /// Les formes des bâtiments sont inventées ici, au hasard ; leur construction dans la scène est faite par StructureBuilder.
    /// </summary>
    internal sealed partial class SitePlanner
    {
        /// <summary>Distance minimale entre le site et le bord de la carte.</summary>
        private const int SiteMargin = 2;
        /// <summary>Cases libres entre deux bâtiments (une ruelle où l'on passe à deux).</summary>
        private const int BuildingGap = 2;

        private static readonly CardinalDirection[] AllSides =
            { CardinalDirection.North, CardinalDirection.East, CardinalDirection.South, CardinalDirection.West };

        private readonly MapLayout layout;
        private readonly MapRandom random;
        private readonly bool[,] keepFlat;
        private readonly bool[,] keepClear;
        private readonly bool[,] reserved;
        private readonly int width;
        private readonly int depth;
        private readonly List<RectInt> occupied = new List<RectInt>();
        private readonly Func<int, int, int, int, bool> canStep;

        private SiteKind kind;
        private RectInt site;
        private Vector2Int gate;
        private Vector2Int entrance;

        /// <param name="canStepRule">Règle de marche du générateur (hauteurs, rampes, murs) : peut-on aller de (x1, z1) à (x2, z2) ?</param>
        public SitePlanner(MapLayout mapLayout, MapRandom mapRandom, bool[,] flatMask, bool[,] clearMask, Func<int, int, int, int, bool> canStepRule)
        {
            layout = mapLayout;
            random = mapRandom;
            keepFlat = flatMask;
            keepClear = clearMask;
            canStep = canStepRule;
            width = layout.Width;
            depth = layout.Depth;
            reserved = new bool[width, depth];
        }

        public SiteKind Kind => kind;
        public RectInt Area => site;

        /// <summary>
        /// Parts des maisons de pierre, de terre crue et de bois d'un village (étape 40c : selon l'environnement).
        /// Les valeurs par défaut redonnent les tirages d'avant l'étape 40c.
        /// </summary>
        public float VillageStoneShare { get; set; } = 0.45f;
        public float VillageAdobeShare { get; set; } = 0.40f;
        public float VillageWoodShare { get; set; } = 0.15f;

        /// <summary>Case où le chemin principal rejoint le site (l'entrée du temple, la porte du camp, la place du village…).</summary>
        public Vector2Int Entrance => entrance;

        // ------------------------------------------------------------------
        // 1. Emplacement (avant le relief)
        // ------------------------------------------------------------------

        /// <summary>
        /// Choisit l'emplacement du site, le plus loin possible de la porte (parmi les plus éloignés, au hasard),
        /// et le garde plat et sans arbres. Retourne false si aucun site n'est demandé ou s'il ne tient pas.
        /// </summary>
        public bool ChooseSite(SiteKind wanted, Vector2Int gateCell)
        {
            if (wanted == SiteKind.None)
            {
                return false;
            }
            gate = gateCell;
            (int siteWidth, int siteDepth) = ChooseSiteSize(wanted);
            for (int shrink = 0; shrink <= 6; shrink += 2)
            {
                List<(RectInt rect, float distance)> candidates = FindSiteCandidates(siteWidth - shrink, siteDepth - shrink);
                if (candidates.Count == 0)
                {
                    continue;
                }

                float farthest = 0f;
                foreach ((RectInt _, float distance) in candidates)
                {
                    farthest = Math.Max(farthest, distance);
                }
                var far = candidates.FindAll(candidate => candidate.distance >= farthest * 0.85f);
                site = far[random.Next(0, far.Count)].rect;
                kind = wanted;
                for (int z = site.yMin - 1; z <= site.yMax; z++)
                {
                    for (int x = site.xMin - 1; x <= site.xMax; x++)
                    {
                        if (layout.IsInside(x, z))
                        {
                            keepFlat[x, z] = true;
                            keepClear[x, z] = true;
                        }
                    }
                }
                layout.SetSite(kind, site);
                return true;
            }
            return false;
        }

        private (int width, int depth) ChooseSiteSize(SiteKind siteKind)
        {
            int baseSize;
            switch (siteKind)
            {
                case SiteKind.Village: baseSize = 22; break;
                case SiteKind.JaffaCamp: baseSize = 21; break;
                case SiteKind.Temple: baseSize = 21; break;
                case SiteKind.RuinedTemple: baseSize = 19; break;
                case SiteKind.NaquadahMine: baseSize = 22; break;
                case SiteKind.Pyramid: baseSize = 21; break;
                case SiteKind.Fortress: baseSize = 24; break;
                default: baseSize = 19; break;
            }
            int limit = Math.Min(width, depth) - 2 * SiteMargin - 18;
            baseSize = Math.Max(12, Math.Min(baseSize, limit));
            return (baseSize + random.Next(-1, 2), baseSize + random.Next(-1, 2));
        }

        private List<(RectInt rect, float distance)> FindSiteCandidates(int siteWidth, int siteDepth)
        {
            var candidates = new List<(RectInt, float)>();
            if (siteWidth < 10 || siteDepth < 10)
            {
                return candidates;
            }
            for (int z0 = SiteMargin; z0 + siteDepth <= depth - SiteMargin; z0++)
            {
                for (int x0 = SiteMargin; x0 + siteWidth <= width - SiteMargin; x0++)
                {
                    var rect = new RectInt(x0, z0, siteWidth, siteDepth);
                    if (TouchesReservedZone(rect))
                    {
                        continue;
                    }
                    float dx = rect.center.x - gate.x, dz = rect.center.y - gate.y;
                    candidates.Add((rect, (float)Math.Sqrt(dx * dx + dz * dz)));
                }
            }
            return candidates;
        }

        /// <summary>Vrai si le rectangle (et une case autour) touche la zone gardée autour de la porte des étoiles.</summary>
        private bool TouchesReservedZone(RectInt rect)
        {
            for (int z = rect.yMin - 1; z <= rect.yMax; z++)
            {
                for (int x = rect.xMin - 1; x <= rect.xMax; x++)
                {
                    if (layout.IsInside(x, z) && (keepFlat[x, z] || keepClear[x, z] || layout.IsGateFootprint(x, z)))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // 2. Construction du site (après le relief)
        // ------------------------------------------------------------------

        /// <summary>Bâtiments, murs, objets et chemins du site, selon sa sorte.</summary>
        public void BuildSite()
        {
            if (kind == SiteKind.None)
            {
                return;
            }
            entrance = new Vector2Int((int)site.center.x, (int)site.center.y);
            switch (kind)
            {
                case SiteKind.Village: BuildVillage(); break;
                case SiteKind.RuinedTemple: BuildTemple(ruined: true); break;
                case SiteKind.Temple: BuildTemple(ruined: false); break;
                case SiteKind.JaffaCamp: BuildJaffaCamp(); break;
                case SiteKind.EarthOutpost: BuildEarthOutpost(); break;
                case SiteKind.CrashedShip: BuildCrashedShip(); break;
                case SiteKind.NaquadahMine: BuildMine(); break;
                case SiteKind.Pyramid: BuildPyramid(); break;
                case SiteKind.Fortress: BuildFortress(); break;
            }
        }

        // ------------------------------------------------------------------
        // Bâtiments
        // ------------------------------------------------------------------

        /// <summary>Ajoute un bâtiment et ses murs extérieurs ; retourne son numéro.</summary>
        private int AddBuilding(RectInt area, StructureStyle style, RoofKind roof, float wallHeight, bool parapet)
        {
            var structure = new MapStructure
            {
                Area = area,
                Style = style,
                Roof = roof,
                WallHeight = wallHeight,
                HasParapet = parapet && roof == RoofKind.Flat
            };
            int index = layout.AddStructure(structure);
            foreach (CardinalDirection side in AllSides)
            {
                foreach (Vector2Int cell in SideCells(area, side))
                {
                    layout.SetEdge(cell.x, cell.y, side, EdgeKind.Wall, style, index);
                }
            }
            occupied.Add(area);
            return index;
        }

        /// <summary>Cases du bâtiment le long d'un de ses côtés.</summary>
        private static List<Vector2Int> SideCells(RectInt area, CardinalDirection side)
        {
            var cells = new List<Vector2Int>();
            switch (side)
            {
                case CardinalDirection.North:
                    for (int x = area.xMin; x < area.xMax; x++) cells.Add(new Vector2Int(x, area.yMax - 1));
                    break;
                case CardinalDirection.South:
                    for (int x = area.xMin; x < area.xMax; x++) cells.Add(new Vector2Int(x, area.yMin));
                    break;
                case CardinalDirection.East:
                    for (int z = area.yMin; z < area.yMax; z++) cells.Add(new Vector2Int(area.xMax - 1, z));
                    break;
                default:
                    for (int z = area.yMin; z < area.yMax; z++) cells.Add(new Vector2Int(area.xMin, z));
                    break;
            }
            return cells;
        }

        /// <summary>Côté du rectangle tourné vers un point.</summary>
        private static CardinalDirection SideFacing(RectInt area, Vector2 point)
        {
            Vector2 offset = point - area.center;
            float nx = offset.x / Math.Max(1f, area.width / 2f);
            float nz = offset.y / Math.Max(1f, area.height / 2f);
            if (Math.Abs(nx) > Math.Abs(nz))
            {
                return nx > 0f ? CardinalDirection.East : CardinalDirection.West;
            }
            return nz > 0f ? CardinalDirection.North : CardinalDirection.South;
        }

        private static CardinalDirection Opposite(CardinalDirection side) => (CardinalDirection)(((int)side + 2) % 4);

        private static Vector2Int Step(Vector2Int cell, CardinalDirection side)
        {
            (int dx, int dz) = MapLayout.GetOffset(side);
            return new Vector2Int(cell.x + dx, cell.y + dz);
        }

        /// <summary>
        /// Perce une porte (ou une ouverture, avec EdgeKind.None) dans un côté du bâtiment, de préférence vers le milieu.
        /// La case devant reste dégagée. Retourne la case de l'intérieur, ou (-1, -1) si c'est impossible.
        /// </summary>
        private Vector2Int PlaceOpening(int index, CardinalDirection side, EdgeKind opening, int widthInCells = 1)
        {
            MapStructure structure = layout.Structures[index];
            List<Vector2Int> cells = SideCells(structure.Area, side);
            if (cells.Count < widthInCells)
            {
                return new Vector2Int(-1, -1);
            }
            // Vers le milieu, sans toucher les coins quand le côté est assez long.
            int margin = cells.Count >= widthInCells + 2 ? 1 : 0;
            int middle = (cells.Count - widthInCells) / 2;
            int first = Clamp(middle + random.Next(-1, 2), margin, cells.Count - widthInCells - margin);
            for (int i = 0; i < widthInCells; i++)
            {
                Vector2Int inside = cells[first + i];
                Vector2Int outside = Step(inside, side);
                if (!layout.IsInside(outside.x, outside.y) || IsInsideAnyBuilding(outside, index))
                {
                    return new Vector2Int(-1, -1);
                }
            }
            for (int i = 0; i < widthInCells; i++)
            {
                Vector2Int inside = cells[first + i];
                layout.SetEdge(inside.x, inside.y, side, opening, structure.Style, index);
                Reserve(inside);
                Reserve(Step(inside, side));
            }
            return cells[first + widthInCells / 2];
        }

        /// <summary>Fenêtres sur des murs extérieurs (pas à côté d'une porte ni d'une échelle).</summary>
        private void PlaceWindows(int index, int count)
        {
            MapStructure structure = layout.Structures[index];
            var candidates = new List<(Vector2Int cell, CardinalDirection side)>();
            foreach (CardinalDirection side in AllSides)
            {
                List<Vector2Int> cells = SideCells(structure.Area, side);
                for (int i = 0; i < cells.Count; i++)
                {
                    Vector2Int outside = Step(cells[i], side);
                    if (layout.GetEdge(cells[i].x, cells[i].y, side).Kind != EdgeKind.Wall || !layout.IsInside(outside.x, outside.y)
                        || HasOpeningNear(cells, i, side) || (structure.HasLadder && outside == structure.LadderCell))
                    {
                        continue;
                    }
                    candidates.Add((cells[i], side));
                }
            }
            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                int pick = random.Next(0, candidates.Count);
                (Vector2Int cell, CardinalDirection side) = candidates[pick];
                candidates.RemoveAt(pick);
                List<Vector2Int> sideCells = SideCells(structure.Area, side);
                if (HasOpeningNear(sideCells, sideCells.IndexOf(cell), side))
                {
                    continue; // une fenêtre voisine vient d'être percée
                }
                layout.SetEdge(cell.x, cell.y, side, EdgeKind.Window, structure.Style, index);
            }
        }

        private bool HasOpeningNear(List<Vector2Int> cells, int index, CardinalDirection side)
        {
            for (int i = Math.Max(0, index - 1); i <= Math.Min(cells.Count - 1, index + 1); i++)
            {
                if (layout.GetEdge(cells[i].x, cells[i].y, side).Kind != EdgeKind.Wall)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Coupe un grand bâtiment en deux pièces par un mur intérieur percé d'une porte (dans le sens de la longueur).
        /// </summary>
        private void SplitRooms(int index)
        {
            MapStructure structure = layout.Structures[index];
            RectInt area = structure.Area;
            if (area.width >= area.height && area.width >= 5)
            {
                int split = area.xMin + random.Next(2, area.width - 1); // le mur passe à l'ouest de cette colonne
                int doorZ = random.Next(area.yMin, area.yMax);
                for (int z = area.yMin; z < area.yMax; z++)
                {
                    layout.SetEdge(split, z, CardinalDirection.West, z == doorZ ? EdgeKind.Door : EdgeKind.Wall, structure.Style, index);
                }
                Reserve(new Vector2Int(split, doorZ));
                Reserve(new Vector2Int(split - 1, doorZ));
            }
            else if (area.height >= 5)
            {
                int split = area.yMin + random.Next(2, area.height - 1); // le mur passe au sud de cette rangée
                int doorX = random.Next(area.xMin, area.xMax);
                for (int x = area.xMin; x < area.xMax; x++)
                {
                    layout.SetEdge(x, split, CardinalDirection.South, x == doorX ? EdgeKind.Door : EdgeKind.Wall, structure.Style, index);
                }
                Reserve(new Vector2Int(doorX, split));
                Reserve(new Vector2Int(doorX, split - 1));
            }
        }

        /// <summary>Échelle contre un mur plein, dehors, pour monter sur le toit plat ; de préférence sur un côté donné.</summary>
        private bool PlaceLadder(int index, CardinalDirection? preferredSide = null)
        {
            MapStructure structure = layout.Structures[index];
            if (structure.Roof != RoofKind.Flat)
            {
                return false;
            }
            var sides = new List<CardinalDirection>(AllSides);
            Shuffle(sides);
            if (preferredSide.HasValue)
            {
                sides.Remove(preferredSide.Value);
                sides.Insert(0, preferredSide.Value);
            }
            foreach (CardinalDirection side in sides)
            {
                List<Vector2Int> cells = SideCells(structure.Area, side);
                Shuffle(cells);
                foreach (Vector2Int cell in cells)
                {
                    Vector2Int outside = Step(cell, side);
                    if (layout.GetEdge(cell.x, cell.y, side).Kind != EdgeKind.Wall || !IsFreeGround(outside) || reserved[outside.x, outside.y]
                        || layout.IsPath(outside.x, outside.y) || IsInsideAnyBuilding(outside, -1))
                    {
                        continue;
                    }
                    structure.HasLadder = true;
                    structure.LadderCell = outside;
                    structure.LadderSide = Opposite(side);
                    Reserve(outside);
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Objets de décor et murets
        // ------------------------------------------------------------------

        /// <summary>Pose un objet sur une case libre (ni réservée, ni chemin, ni bâtiment interdit). Retourne false sinon.</summary>
        private bool TryPlaceProp(Vector2Int cell, char symbol, bool allowInsideBuildings = false)
        {
            if (!IsFreeGround(cell) || reserved[cell.x, cell.y] || layout.IsPath(cell.x, cell.y)
                || (!allowInsideBuildings && IsInsideAnyBuilding(cell, -1)))
            {
                return false;
            }
            layout.SetObject(cell.x, cell.y, symbol);
            return true;
        }

        /// <summary>Petits tas d'objets collés contre les murs extérieurs d'un bâtiment.</summary>
        private void PlacePropsAround(int index, int count, char[] symbols)
        {
            RectInt area = layout.Structures[index].Area;
            var candidates = new List<Vector2Int>();
            foreach (CardinalDirection side in AllSides)
            {
                foreach (Vector2Int cell in SideCells(area, side))
                {
                    if (layout.GetEdge(cell.x, cell.y, side).Kind == EdgeKind.Wall)
                    {
                        candidates.Add(Step(cell, side));
                    }
                }
            }
            Shuffle(candidates);
            int placed = 0;
            foreach (Vector2Int cell in candidates)
            {
                if (placed >= count)
                {
                    break;
                }
                if (TryPlaceProp(cell, symbols[random.Next(0, symbols.Length)]))
                {
                    placed++;
                }
            }
        }

        /// <summary>
        /// Muret droit de length cases, posé sur le bord nord (le long de X) ou est (le long de Z) des cases.
        /// Les cases des deux côtés doivent être libres, au même niveau, hors chemin. Retourne false si c'est impossible.
        /// </summary>
        private bool TryPlaceLowWall(Vector2Int start, bool alongX, int length, StructureStyle style, int structure = -1)
        {
            CardinalDirection side = alongX ? CardinalDirection.North : CardinalDirection.East;
            for (int i = 0; i < length; i++)
            {
                var cell = new Vector2Int(start.x + (alongX ? i : 0), start.y + (alongX ? 0 : i));
                Vector2Int across = Step(cell, side);
                if (!CanHoldLowWall(cell) || !CanHoldLowWall(across) || layout.GetLevel(cell.x, cell.y) != layout.GetLevel(across.x, across.y)
                    || layout.GetEdge(cell.x, cell.y, side).Kind != EdgeKind.None)
                {
                    return false;
                }
            }
            for (int i = 0; i < length; i++)
            {
                var cell = new Vector2Int(start.x + (alongX ? i : 0), start.y + (alongX ? 0 : i));
                layout.SetEdge(cell.x, cell.y, side, EdgeKind.LowWall, style, structure, destructible: true);
            }
            return true;
        }

        private bool CanHoldLowWall(Vector2Int cell)
        {
            return IsFreeGround(cell) && !reserved[cell.x, cell.y] && !layout.IsPath(cell.x, cell.y) && !IsInsideAnyBuilding(cell, -1);
        }

        // ------------------------------------------------------------------
        // Éléments isolés (hors du site)
        // ------------------------------------------------------------------

        /// <summary>Murets, tas de caisses et colonnes semés hors du site et hors de la zone d'arrivée.</summary>
        public void PlaceIsolatedStructures(int count)
        {
            StructureStyle wallStyle = IsolatedWallStyle();
            for (int placed = 0, attempt = 0; placed < count && attempt < count * 40; attempt++)
            {
                var cell = new Vector2Int(random.Next(2, width - 2), random.Next(2, depth - 2));
                if (keepClear[cell.x, cell.y] || IsNearSite(cell, 3) || !IsFreeGround(cell) || layout.IsPath(cell.x, cell.y))
                {
                    continue;
                }
                float roll = random.NextFloat();
                bool done;
                if (roll < 0.45f)
                {
                    done = TryPlaceIsolatedWall(cell, wallStyle);
                }
                else if (roll < 0.75f)
                {
                    done = TryPlacePropCluster(cell, MapLayout.CrateSymbol, random.Next(1, 4), insideSite: false);
                }
                else
                {
                    done = TryPlacePropCluster(cell, IsolatedSpecialSymbol(), random.Next(1, 3), insideSite: false);
                }
                if (done)
                {
                    placed++;
                }
            }
        }

        /// <summary>Dépôt de munitions (étape 93) : des tas de 2 ou 3 caisses et fûts, la moitié près du site, les autres n'importe où.</summary>
        public void PlaceDepot(int count)
        {
            for (int placed = 0, attempt = 0; placed < count && attempt < count * 60; attempt++)
            {
                var cell = new Vector2Int(random.Next(2, width - 2), random.Next(2, depth - 2));
                if (keepClear[cell.x, cell.y] || IsNearSite(cell, 3) || !IsFreeGround(cell) || layout.IsPath(cell.x, cell.y)
                    || (placed % 2 == 0 && attempt < count * 30 && !IsNearSite(cell, 14)))
                {
                    continue;
                }
                char symbol = random.Chance(0.5f) ? MapLayout.CrateSymbol : MapLayout.BarrelSymbol;
                if (TryPlacePropCluster(cell, symbol, random.Next(2, 4), insideSite: false))
                {
                    placed++;
                }
            }
        }

        private bool TryPlaceIsolatedWall(Vector2Int start, StructureStyle style)
        {
            bool alongX = random.Chance(0.5f);
            int length = random.Next(2, 5);
            for (int i = -1; i <= length; i++)
            {
                var cell = new Vector2Int(start.x + (alongX ? i : 0), start.y + (alongX ? 0 : i));
                if (!layout.IsInside(cell.x, cell.y) || keepClear[cell.x, cell.y] || IsNearSite(cell, 3))
                {
                    return false;
                }
            }
            return TryPlaceLowWall(start, alongX, length, style);
        }

        /// <summary>Petit tas de 1 à size objets voisins. Hors du site, il évite la zone d'arrivée et les abords du site.</summary>
        private bool TryPlacePropCluster(Vector2Int start, char symbol, int size, bool insideSite)
        {
            if (!TryPlaceProp(start, symbol))
            {
                return false;
            }
            Vector2Int current = start;
            for (int i = 1; i < size; i++)
            {
                Vector2Int next = Step(current, AllSides[random.Next(0, 4)]);
                bool allowed = insideSite ? site.Contains(next) : layout.IsInside(next.x, next.y) && !keepClear[next.x, next.y] && !IsNearSite(next, 3);
                if (allowed && TryPlaceProp(next, symbol))
                {
                    current = next;
                }
            }
            return true;
        }

        private StructureStyle IsolatedWallStyle()
        {
            switch (kind)
            {
                case SiteKind.RuinedTemple:
                case SiteKind.Temple:
                case SiteKind.Pyramid:
                    return StructureStyle.Sandstone;
                case SiteKind.CrashedShip:
                    return StructureStyle.Metal; // des morceaux de coque
                case SiteKind.EarthOutpost:
                    return StructureStyle.Sandbags;
                default:
                    return StructureStyle.Stone;
            }
        }

        private char IsolatedSpecialSymbol()
        {
            switch (kind)
            {
                case SiteKind.RuinedTemple:
                case SiteKind.Temple:
                case SiteKind.Pyramid:
                    return MapLayout.ColumnSymbol;
                case SiteKind.JaffaCamp:
                case SiteKind.CrashedShip:
                case SiteKind.NaquadahMine:
                case SiteKind.Fortress:
                    return MapLayout.CrateSymbol;
                default:
                    return MapLayout.BarrelSymbol;
            }
        }

        private bool IsNearSite(Vector2Int cell, int distance)
        {
            return kind != SiteKind.None && cell.x >= site.xMin - distance && cell.x < site.xMax + distance
                && cell.y >= site.yMin - distance && cell.y < site.yMax + distance;
        }

        // ------------------------------------------------------------------
        // Chemins
        // ------------------------------------------------------------------

        /// <summary>Chemin principal : de la zone d'arrivée (devant la porte) jusqu'à l'entrée du site.</summary>
        public void CarveMainPath(Vector2Int start)
        {
            if (kind == SiteKind.None)
            {
                return;
            }
            CarvePath(start, entrance, stayOutsideBuildings: true);
        }

        /// <summary>
        /// Trace un chemin de terre battue entre deux cases : le plus court en évitant les bâtiments et les objets,
        /// un peu sinueux (petit coût au hasard par case), en préférant le plat aux rampes. Les arbres ne poussent pas dessus.
        /// </summary>
        private void CarvePath(Vector2Int from, Vector2Int to, bool stayOutsideBuildings)
        {
            List<Vector2Int> path = FindPath(from, to, stayOutsideBuildings);
            foreach (Vector2Int cell in path)
            {
                layout.SetPath(cell.x, cell.y, true);
                keepClear[cell.x, cell.y] = true;
            }
        }

        private List<Vector2Int> FindPath(Vector2Int from, Vector2Int to, bool stayOutsideBuildings)
        {
            var result = new List<Vector2Int>();
            if (!layout.IsInside(from.x, from.y) || !layout.IsInside(to.x, to.y))
            {
                return result;
            }
            var costs = new float[width, depth];
            var previous = new Vector2Int[width, depth];
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    costs[x, z] = float.MaxValue;
                }
            }
            var open = new SortedSet<(float cost, int index)>();
            costs[from.x, from.y] = 0f;
            open.Add((0f, from.x + from.y * width));
            int salt = random.Next(0, 100000);
            while (open.Count > 0)
            {
                (float cost, int index) current = open.Min;
                open.Remove(current);
                int cx = current.index % width, cz = current.index / width;
                if (cx == to.x && cz == to.y)
                {
                    break;
                }
                if (current.cost > costs[cx, cz])
                {
                    continue;
                }
                foreach (CardinalDirection side in AllSides)
                {
                    (int dx, int dz) = MapLayout.GetOffset(side);
                    int nx = cx + dx, nz = cz + dz;
                    if (!layout.IsInside(nx, nz) || !canStep(cx, cz, nx, nz))
                    {
                        continue;
                    }
                    bool isGoal = nx == to.x && nz == to.y;
                    if (!isGoal && stayOutsideBuildings && IsInsideAnyBuilding(new Vector2Int(nx, nz), -1))
                    {
                        continue;
                    }
                    float step = 1f + (layout.GetRamp(nx, nz) != RampDirection.None ? 1.5f : 0f)
                        + MapRandom.Hash01(nx, nz, salt, 7) * 0.9f + (layout.IsPath(nx, nz) ? -0.5f : 0f);
                    float total = current.cost + step;
                    if (total < costs[nx, nz])
                    {
                        if (costs[nx, nz] < float.MaxValue)
                        {
                            open.Remove((costs[nx, nz], nx + nz * width));
                        }
                        costs[nx, nz] = total;
                        previous[nx, nz] = new Vector2Int(cx, cz);
                        open.Add((total, nx + nz * width));
                    }
                }
            }
            if (costs[to.x, to.y] == float.MaxValue)
            {
                return result;
            }
            for (Vector2Int cell = to; cell != from; cell = previous[cell.x, cell.y])
            {
                result.Add(cell);
            }
            result.Add(from);
            result.Reverse();
            return result;
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        /// <summary>Case du plan, plate (pas une rampe), sans objet ni porte des étoiles.</summary>
        private bool IsFreeGround(Vector2Int cell)
        {
            return layout.IsInside(cell.x, cell.y) && layout.GetObject(cell.x, cell.y) == MapLayout.EmptySymbol
                && layout.GetRamp(cell.x, cell.y) == RampDirection.None && !layout.IsGateFootprint(cell.x, cell.y);
        }

        /// <summary>Vrai si toutes les cases du rectangle (agrandi de expand) sont libres et au même niveau.</summary>
        private bool IsFlatFreeArea(RectInt area, int expand)
        {
            int level = layout.IsInside(area.xMin, area.yMin) ? layout.GetLevel(area.xMin, area.yMin) : -1;
            for (int z = area.yMin - expand; z < area.yMax + expand; z++)
            {
                for (int x = area.xMin - expand; x < area.xMax + expand; x++)
                {
                    var cell = new Vector2Int(x, z);
                    if (!IsFreeGround(cell) || layout.GetLevel(x, z) != level || layout.IsDeploymentCell(x, z))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Vrai si le rectangle (agrandi de gap cases) touche un bâtiment ou une zone déjà prise.</summary>
        private bool OverlapsOccupied(RectInt area, int gap)
        {
            var grown = new RectInt(area.xMin - gap, area.yMin - gap, area.width + 2 * gap, area.height + 2 * gap);
            foreach (RectInt other in occupied)
            {
                if (grown.Overlaps(other))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsInsideAnyBuilding(Vector2Int cell, int exceptIndex)
        {
            int index = layout.GetStructureAt(cell.x, cell.y);
            return index >= 0 && index != exceptIndex && !layout.Structures[index].IsEnclosure;
        }

        private void Reserve(Vector2Int cell)
        {
            if (layout.IsInside(cell.x, cell.y))
            {
                reserved[cell.x, cell.y] = true;
            }
        }

        private void Shuffle<T>(List<T> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = random.Next(0, i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}
