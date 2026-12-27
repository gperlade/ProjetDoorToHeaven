using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Bâtiments à étage (étape 146). Une partie des maisons à toit plat reçoivent un étage : le toit devient un plancher entouré de murs et de
    /// fenêtres, sous un vrai toit. On y monte par l'échelle du dehors, qui arrive dans une ouverture du mur, ou par une échelle intérieure et sa
    /// trappe. Décidé une fois la carte finie, avec une suite de tirages à part : le terrain, le rez-de-chaussée et les ennemis ne changent pas.
    /// Logique pure, testée automatiquement ; StructureBuilder construit.
    /// </summary>
    public static class UpperFloorRules
    {
        /// <summary>Part des bâtiments possibles qui reçoivent un étage, hors campagne et dans les réglages par défaut (en %).</summary>
        public const int DefaultShare = 50;

        public const int MinSide = 4;
        public const int MaxSide = 8;
        public const int MaxPerMap = 4;

        private const int MaxCrates = 2;

        private static readonly CardinalDirection[] AllSides =
            { CardinalDirection.North, CardinalDirection.East, CardinalDirection.South, CardinalDirection.West };

        /// <summary>
        /// Donne un étage à cette part des bâtiments qui s'y prêtent (au moins un dès que la part n'est pas nulle). Retourne leur nombre.
        /// À appeler une fois la carte générée, avant de poster un guetteur.
        /// </summary>
        public static int Apply(MapLayout layout, int seed, int sharePercent)
        {
            if (layout == null || sharePercent <= 0 || !IsPossible(layout.Site))
            {
                return 0;
            }
            var random = new MapRandom(unchecked(seed * 103 + 57));
            var candidates = new List<MapStructure>();
            foreach (MapStructure structure in layout.Structures)
            {
                if (CanHoldUpperFloor(structure))
                {
                    candidates.Add(structure);
                }
            }
            Shuffle(candidates, random);
            int wanted = Mathf.Min(MaxPerMap, Mathf.CeilToInt(candidates.Count * Mathf.Min(100, sharePercent) / 100f));
            int built = 0;
            for (int i = 0; i < candidates.Count && built < wanted; i++)
            {
                built += TryAdd(layout, candidates[i], random) ? 1 : 0;
            }
            return built;
        }

        /// <summary>Les sites où des gens habitent. Un temple a déjà ses quatre mètres de haut, un préfabriqué reste bas.</summary>
        public static bool IsPossible(SiteKind site) => site == SiteKind.Village || site == SiteKind.Temple || site == SiteKind.Fortress;

        /// <summary>Un bâtiment à toit plat, avec une échelle dehors, ni minuscule ni immense.</summary>
        public static bool CanHoldUpperFloor(MapStructure structure)
        {
            return structure.Roof == RoofKind.Flat && structure.HasLadder && !structure.IsEnclosure && !structure.HasUpperFloor
                && Mathf.Min(structure.Area.width, structure.Area.height) >= MinSide && Mathf.Max(structure.Area.width, structure.Area.height) <= MaxSide;
        }

        private static bool TryAdd(MapLayout layout, MapStructure structure, MapRandom random)
        {
            if (!TryPlaceHatch(layout, structure, random))
            {
                return false;
            }
            structure.HasUpperFloor = true;
            structure.HasParapet = false; // des murs à la place
            PlaceWindows(structure, random);
            PlaceCrates(structure, random);
            return true;
        }

        /// <summary>
        /// Trappe : une case libre du rez-de-chaussée (personne, aucun objet, pas devant une porte), et la case voisine où l'échelle arrive.
        /// De préférence contre un mur : le milieu des pièces reste dégagé.
        /// </summary>
        private static bool TryPlaceHatch(MapLayout layout, MapStructure structure, MapRandom random)
        {
            float bestScore = float.MinValue;
            for (int z = structure.Area.yMin; z < structure.Area.yMax; z++)
            {
                for (int x = structure.Area.xMin; x < structure.Area.xMax; x++)
                {
                    var foot = new Vector2Int(x, z);
                    if (foot == structure.LadderTop || !IsFreeFoot(layout, foot))
                    {
                        continue;
                    }
                    foreach (CardinalDirection side in AllSides)
                    {
                        (int dx, int dz) = MapLayout.GetOffset(side);
                        var top = new Vector2Int(x + dx, z + dz);
                        // Loin de l'échelle du dehors : deux accès valent mieux que deux échelles côte à côte.
                        if (!structure.Contains(top.x, top.y) || top == structure.LadderTop)
                        {
                            continue;
                        }
                        float score = random.NextFloat() + Vector2Int.Distance(top, structure.LadderTop) * 0.8f
                            + (IsAgainstWall(layout, foot) ? 1.5f : 0f) + (layout.GetEdge(x, z, side).Kind == EdgeKind.None ? 1f : 0f);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            structure.HatchCell = foot;
                            structure.HatchSide = side;
                        }
                    }
                }
            }
            return bestScore > float.MinValue;
        }

        private static bool IsFreeFoot(MapLayout layout, Vector2Int cell)
        {
            if (layout.GetObject(cell.x, cell.y) != MapLayout.EmptySymbol || (layout.HasObjective && Vector2Int.Distance(layout.ObjectiveCell, cell) < 1.5f))
            {
                return false;
            }
            foreach (EnemyStart start in layout.EnemyStarts)
            {
                if (start.X == cell.x && start.Z == cell.y)
                {
                    return false;
                }
            }
            foreach (Vector2Int villager in layout.VillagerCells)
            {
                if (villager == cell)
                {
                    return false;
                }
            }
            foreach (CardinalDirection side in AllSides)
            {
                if (layout.GetEdge(cell.x, cell.y, side).Kind == EdgeKind.Door)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsAgainstWall(MapLayout layout, Vector2Int cell)
        {
            foreach (CardinalDirection side in AllSides)
            {
                if (layout.GetEdge(cell.x, cell.y, side).Kind == EdgeKind.Wall)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Une ou deux fenêtres par côté, jamais voisines, ni au débouché de l'échelle : de chaque façade, on voit et on tire.</summary>
        private static void PlaceWindows(MapStructure structure, MapRandom random)
        {
            foreach (CardinalDirection side in AllSides)
            {
                List<Vector2Int> cells = GetSideCells(structure.Area, side);
                int first = random.Next(0, 2);
                for (int i = first; i < cells.Count; i += 2 + random.Next(0, 2))
                {
                    if (!IsLadderOpening(structure, cells[i], side))
                    {
                        structure.UpperWindows.Add((cells[i], side));
                    }
                }
            }
        }

        /// <summary>Vrai si l'échelle du dehors arrive par ce bord : une ouverture sans porte, à la place du mur.</summary>
        public static bool IsLadderOpening(MapStructure structure, Vector2Int cell, CardinalDirection side)
        {
            return structure.HasLadder && cell == structure.LadderTop && (CardinalDirection)(((int)side + 2) % 4) == structure.LadderSide;
        }

        /// <summary>Une ou deux caisses, jamais au débouché d'une échelle, et seulement si tout l'étage reste relié.</summary>
        private static void PlaceCrates(MapStructure structure, MapRandom random)
        {
            int wanted = random.Next(1, MaxCrates + 1);
            for (int attempt = 0; attempt < 20 && structure.UpperCrates.Count < wanted; attempt++)
            {
                var cell = new Vector2Int(random.Next(structure.Area.xMin, structure.Area.xMax), random.Next(structure.Area.yMin, structure.Area.yMax));
                if (!structure.HasUpperCell(cell.x, cell.y) || structure.UpperCrates.Contains(cell)
                    || Distance(cell, structure.LadderTop) < 2 || Distance(cell, structure.HatchTop) < 2)
                {
                    continue;
                }
                structure.UpperCrates.Add(cell);
                if (!IsConnected(structure))
                {
                    structure.UpperCrates.RemoveAt(structure.UpperCrates.Count - 1);
                }
            }
        }

        /// <summary>Vrai si on peut aller de l'échelle à toutes les cases libres de l'étage.</summary>
        internal static bool IsConnected(MapStructure structure)
        {
            var seen = new HashSet<Vector2Int> { structure.LadderTop };
            var open = new Queue<Vector2Int>(seen);
            while (open.Count > 0)
            {
                Vector2Int cell = open.Dequeue();
                foreach (CardinalDirection side in AllSides)
                {
                    (int dx, int dz) = MapLayout.GetOffset(side);
                    var next = new Vector2Int(cell.x + dx, cell.y + dz);
                    if (structure.HasUpperCell(next.x, next.y) && !structure.UpperCrates.Contains(next) && seen.Add(next))
                    {
                        open.Enqueue(next);
                    }
                }
            }
            return seen.Contains(structure.HatchTop) && seen.Count == structure.Area.width * structure.Area.height - 1 - structure.UpperCrates.Count;
        }

        /// <summary>Vrai si un guetteur a une raison de se tenir là : une fenêtre donne sur cette case de l'étage.</summary>
        public static bool HasWindow(MapStructure structure, Vector2Int cell)
        {
            foreach (CardinalDirection side in AllSides)
            {
                if (structure.UpperWindows.Contains((cell, side)))
                {
                    return true;
                }
            }
            return false;
        }

        private static int Distance(Vector2Int first, Vector2Int second) => Mathf.Abs(first.x - second.x) + Mathf.Abs(first.y - second.y);

        /// <summary>Cases du bâtiment le long d'un de ses côtés.</summary>
        internal static List<Vector2Int> GetSideCells(RectInt area, CardinalDirection side)
        {
            var cells = new List<Vector2Int>();
            bool alongX = side == CardinalDirection.North || side == CardinalDirection.South;
            for (int i = 0; i < (alongX ? area.width : area.height); i++)
            {
                cells.Add(alongX ? new Vector2Int(area.xMin + i, side == CardinalDirection.North ? area.yMax - 1 : area.yMin)
                    : new Vector2Int(side == CardinalDirection.East ? area.xMax - 1 : area.xMin, area.yMin + i));
            }
            return cells;
        }

        private static void Shuffle(List<MapStructure> items, MapRandom random)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int other = random.Next(0, i + 1);
                (items[i], items[other]) = (items[other], items[i]);
            }
        }
    }
}
