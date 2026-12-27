using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>Le site principal d'une carte (étape 40b), loin de la porte des étoiles.</summary>
    public enum SiteKind
    {
        None,
        /// <summary>Village d'habitants : maisons de pierre, de terre ou de bois, place, murets.</summary>
        Village,
        /// <summary>Temple goa'uld en ruine : murs effondrés, colonnes, statues, pas de toit.</summary>
        RuinedTemple,
        /// <summary>Temple goa'uld intact : grande salle, décor doré, colonnes, braseros.</summary>
        Temple,
        /// <summary>Camp jaffa : palissade, tentes, caisses goa'uld, braseros.</summary>
        JaffaCamp,
        /// <summary>Avant-poste terrien : bâtiments préfabriqués, sacs de sable, caisses militaires.</summary>
        EarthOutpost,
        /// <summary>L'intérieur de la base, attaquée par la porte (étape 56) : voir BaseMapPlanner.</summary>
        StargateBase,
        /// <summary>L'intérieur d'un vaisseau goa'uld (étape 84) : voir ShipPlanner.</summary>
        GoauldShip,
        /// <summary>L'épave d'un al'kesh abattu (étape 138) : coque brisée en deux, caisses éparpillées, feux.</summary>
        CrashedShip,
        /// <summary>Mine de naquadah à ciel ouvert (étape 143) : terrasses autour d'un fond rempli de minerai.</summary>
        NaquadahMine,
        /// <summary>Pyramide à degrés (étape 143) : deux terrasses et un sanctuaire au sommet.</summary>
        Pyramid,
        /// <summary>Forteresse goa'uld (étape 143) : enceinte de pierre, tours d'angle, donjon.</summary>
        Fortress
    }

    /// <summary>Noms des sites en français (message de la Console au lancement de la mission).</summary>
    public static class SiteKindNames
    {
        public static string Get(SiteKind kind)
        {
            switch (kind)
            {
                case SiteKind.Village: return "village";
                case SiteKind.RuinedTemple: return "temple en ruine";
                case SiteKind.Temple: return "temple goa'uld";
                case SiteKind.JaffaCamp: return "camp jaffa";
                case SiteKind.EarthOutpost: return "avant-poste terrien";
                case SiteKind.StargateBase: return "base";
                case SiteKind.GoauldShip: return "vaisseau goa'uld";
                case SiteKind.CrashedShip: return "épave d'al'kesh";
                case SiteKind.NaquadahMine: return "mine de naquadah";
                case SiteKind.Pyramid: return "pyramide à degrés";
                case SiteKind.Fortress: return "forteresse goa'uld";
                default: return "aucun";
            }
        }
    }

    /// <summary>Aspect du sol d'une case (étape 143). Ne change aucune règle.</summary>
    public enum GroundCover
    {
        /// <summary>Le sol de l'environnement : herbe, sable, neige.</summary>
        Natural,
        /// <summary>Terre nue : les chemins, le fond d'une mine.</summary>
        Dirt,
        /// <summary>Pierre taillée : les degrés d'une pyramide.</summary>
        Stone
    }

    /// <summary>Matériau d'un mur, d'un muret ou d'un bâtiment.</summary>
    public enum StructureStyle
    {
        Stone,
        Adobe,
        Wood,
        Sandstone,
        Temple,
        Canvas,
        Palisade,
        Metal,
        Sandbags
    }

    /// <summary>Toit d'un bâtiment.</summary>
    public enum RoofKind
    {
        /// <summary>Pas de toit (ruine, enclos).</summary>
        None,
        /// <summary>Toit plat praticable (le second étage de la grille), atteint par une échelle.</summary>
        Flat,
        /// <summary>Toit de tente, en pente : on ne peut pas y monter.</summary>
        Tent
    }

    /// <summary>Un bâtiment du plan : les cases qu'il couvre, son matériau, son toit, son échelle.</summary>
    public sealed class MapStructure
    {
        /// <summary>Cases couvertes (intérieur) : coin sud-ouest, largeur, profondeur.</summary>
        public RectInt Area;
        public StructureStyle Style;
        public RoofKind Roof;
        /// <summary>Hauteur des murs (et du toit plat), en mètres au-dessus du sol du bâtiment.</summary>
        public float WallHeight = 3f;
        /// <summary>Parapet (muret de 50 cm) sur le pourtour d'un toit plat.</summary>
        public bool HasParapet;
        /// <summary>Enclos (palissade du camp jaffa) : des murs autour d'une zone, sans sol ni toit ; on peut bâtir dedans.</summary>
        public bool IsEnclosure;
        /// <summary>Vrai si une échelle monte sur le toit.</summary>
        public bool HasLadder;
        /// <summary>Case au pied de l'échelle, dehors, contre le mur.</summary>
        public Vector2Int LadderCell;
        /// <summary>Direction du pied de l'échelle vers le bâtiment.</summary>
        public CardinalDirection LadderSide;

        // ------------------------------------------------------------------
        // Étage (étape 146, UpperFloorRules)
        // ------------------------------------------------------------------

        /// <summary>Hauteur d'un étage, de son plancher au toit, en mètres.</summary>
        public const float UpperWallHeight = 2.8f;

        /// <summary>Le toit plat devient le plancher d'un étage : des murs, des fenêtres, et un vrai toit au-dessus, où l'on ne monte pas.</summary>
        public bool HasUpperFloor;
        /// <summary>Case du rez-de-chaussée au pied de l'échelle intérieure ; au-dessus d'elle, une trappe : pas de plancher.</summary>
        public Vector2Int HatchCell;
        /// <summary>Direction du pied de l'échelle intérieure vers la case où elle arrive, à l'étage.</summary>
        public CardinalDirection HatchSide;
        /// <summary>Fenêtres de l'étage : case, et côté du bâtiment. Partout ailleurs, un mur plein, sauf au débouché de l'échelle du dehors.</summary>
        public readonly HashSet<(Vector2Int cell, CardinalDirection side)> UpperWindows = new HashSet<(Vector2Int, CardinalDirection)>();
        /// <summary>Caisses posées à l'étage.</summary>
        public readonly List<Vector2Int> UpperCrates = new List<Vector2Int>();

        /// <summary>Vrai si on peut se tenir à l'étage (ou sur le toit plat) au-dessus de cette case.</summary>
        public bool HasUpperCell(int x, int z)
        {
            return Roof == RoofKind.Flat && Contains(x, z) && !(HasUpperFloor && HatchCell.x == x && HatchCell.y == z);
        }

        /// <summary>Case du haut où arrive l'échelle du dehors.</summary>
        public Vector2Int LadderTop => Offset(LadderCell, LadderSide);

        /// <summary>Case de l'étage où arrive l'échelle intérieure.</summary>
        public Vector2Int HatchTop => Offset(HatchCell, HatchSide);

        private static Vector2Int Offset(Vector2Int cell, CardinalDirection side)
        {
            (int dx, int dz) = MapLayout.GetOffset(side);
            return new Vector2Int(cell.x + dx, cell.y + dz);
        }

        /// <summary>Vrai si la colonne (x, z) est dans le bâtiment.</summary>
        public bool Contains(int x, int z) => x >= Area.xMin && x < Area.xMax && z >= Area.yMin && z < Area.yMax;
    }

    /// <summary>Ce qui sépare deux cases voisines dans le plan : sorte, matériau, bâtiment (−1 : élément isolé).</summary>
    public readonly struct MapEdge
    {
        public EdgeKind Kind { get; }
        public StructureStyle Style { get; }
        public int Structure { get; }
        /// <summary>Vrai si une grenade peut le détruire (murets, sacs de sable).</summary>
        public bool IsDestructible { get; }

        public MapEdge(EdgeKind kind, StructureStyle style, int structure, bool destructible)
        {
            Kind = kind;
            Style = style;
            Structure = structure;
            IsDestructible = destructible;
        }
    }

    /// <summary>
    /// Étape 40b : bâtiments, murs entre les cases, chemins et objets de décor du plan.
    /// Un mur est rangé sur le bord nord ou est d'une case : le bord sud de (x, z) est le bord nord de (x, z − 1).
    /// </summary>
    public sealed partial class MapLayout
    {
        /// <summary>Intérieur d'une base ou d'un vaisseau (étape 121) : aucune explosion n'ouvre ses murs, il n'y a rien derrière.</summary>
        public bool HasSolidWalls { get; set; }

        /// <summary>Caisse (couverture partielle, détruite par une grenade).</summary>
        public const char CrateSymbol = 'C';
        /// <summary>Tonneau (couverture partielle, détruit par une grenade).</summary>
        public const char BarrelSymbol = 'O';
        /// <summary>Colonne (couverture totale).</summary>
        public const char ColumnSymbol = 'P';
        /// <summary>Statue ou obélisque (couverture totale).</summary>
        public const char StatueSymbol = 'S';
        /// <summary>Brasero (couverture partielle).</summary>
        public const char BrazierSymbol = 'B';
        /// <summary>Foyer de pierre au centre d'un camp (couverture partielle).</summary>
        public const char FirePitSymbol = 'F';

        /// <summary>Vrai si cette colonne est à l'intérieur d'un bâtiment couvert (caché du ciel).</summary>
        public bool IsUnderRoof(int x, int z)
        {
            foreach (MapStructure structure in Structures)
            {
                if (structure.Roof != RoofKind.None && structure.Contains(x, z))
                {
                    return true;
                }
            }
            return false;
        }

        private MapEdge[,] northEdges;
        private MapEdge[,] eastEdges;
        private bool[,] paths;
        private GroundCover[,] grounds;
        private readonly List<MapStructure> structures = new List<MapStructure>();

        /// <summary>Sorte du site principal (None : pas de site, comme sur la carte ForestTest).</summary>
        public SiteKind Site { get; private set; }

        /// <summary>Zone du site principal.</summary>
        public RectInt SiteArea { get; private set; }

        public IReadOnlyList<MapStructure> Structures => structures;

        /// <summary>Vrai pour les objets de décor de l'étape 40b (caisse, tonneau, colonne, statue, brasero).</summary>
        public static bool IsPropSymbol(char symbol)
        {
            return symbol == CrateSymbol || symbol == BarrelSymbol || symbol == ColumnSymbol || symbol == StatueSymbol || symbol == BrazierSymbol
                || symbol == FirePitSymbol;
        }

        /// <summary>Vrai pour l'eau profonde et la lave (étape 40c) : infranchissables, mais ni obstacle ni couverture.</summary>
        public static bool IsLiquidSymbol(char symbol)
        {
            return symbol == WaterSymbol || symbol == LavaSymbol;
        }

        private void InitializeStructures(int width, int depth)
        {
            northEdges = new MapEdge[width, depth];
            eastEdges = new MapEdge[width, depth];
            paths = new bool[width, depth];
            grounds = new GroundCover[width, depth];
        }

        public void SetSite(SiteKind kind, RectInt area)
        {
            Site = kind;
            SiteArea = area;
        }

        /// <summary>Ajoute un bâtiment ; retourne son numéro (à donner aux murs qui lui appartiennent).</summary>
        public int AddStructure(MapStructure structure)
        {
            structures.Add(structure);
            return structures.Count - 1;
        }

        /// <summary>Numéro du bâtiment qui couvre la case, ou −1 (les enclos ne comptent pas : on est dehors dans un enclos).</summary>
        public int GetStructureAt(int x, int z)
        {
            for (int i = 0; i < structures.Count; i++)
            {
                if (!structures[i].IsEnclosure && structures[i].Contains(x, z))
                {
                    return i;
                }
            }
            return -1;
        }

        public bool IsPath(int x, int z) => IsInside(x, z) && paths[x, z];

        public void SetPath(int x, int z, bool isPath)
        {
            if (IsInside(x, z))
            {
                paths[x, z] = isPath;
            }
        }

        /// <summary>Aspect du sol (étape 143) ; un chemin est toujours en terre, sauf sur la pierre.</summary>
        public GroundCover GetGround(int x, int z)
        {
            return !IsInside(x, z) ? GroundCover.Natural : grounds[x, z] == GroundCover.Natural && paths[x, z] ? GroundCover.Dirt : grounds[x, z];
        }

        public void SetGround(int x, int z, GroundCover ground)
        {
            if (IsInside(x, z))
            {
                grounds[x, z] = ground;
            }
        }

        /// <summary>Ce qui sépare la case (x, z) de sa voisine du côté donné (rien hors de la carte).</summary>
        public MapEdge GetEdge(int x, int z, CardinalDirection side)
        {
            switch (side)
            {
                case CardinalDirection.North: return IsInside(x, z) ? northEdges[x, z] : default;
                case CardinalDirection.South: return IsInside(x, z - 1) ? northEdges[x, z - 1] : default;
                case CardinalDirection.East: return IsInside(x, z) ? eastEdges[x, z] : default;
                default: return IsInside(x - 1, z) ? eastEdges[x - 1, z] : default;
            }
        }

        /// <summary>Pose (ou retire, avec EdgeKind.None) un mur, un muret, une fenêtre ou une porte sur un bord de case.</summary>
        public void SetEdge(int x, int z, CardinalDirection side, EdgeKind kind, StructureStyle style, int structure = -1, bool destructible = false)
        {
            var edge = new MapEdge(kind, style, structure, destructible && kind == EdgeKind.LowWall);
            switch (side)
            {
                case CardinalDirection.North:
                    if (IsInside(x, z)) northEdges[x, z] = edge;
                    break;
                case CardinalDirection.South:
                    if (IsInside(x, z - 1)) northEdges[x, z - 1] = edge;
                    break;
                case CardinalDirection.East:
                    if (IsInside(x, z)) eastEdges[x, z] = edge;
                    break;
                default:
                    if (IsInside(x - 1, z)) eastEdges[x - 1, z] = edge;
                    break;
            }
        }

        /// <summary>Direction d'un pas (dx, dz) d'une case vers sa voisine.</summary>
        public static CardinalDirection ToDirection(int dx, int dz)
        {
            if (dz > 0) return CardinalDirection.North;
            if (dx > 0) return CardinalDirection.East;
            if (dz < 0) return CardinalDirection.South;
            return CardinalDirection.West;
        }

        /// <summary>Vrai si un mur, un muret ou une fenêtre empêche de passer de (x, z) à la voisine (x + dx, z + dz).</summary>
        public bool IsEdgeBlocking(int x, int z, int dx, int dz)
        {
            EdgeKind kind = GetEdge(x, z, ToDirection(dx, dz)).Kind;
            return kind == EdgeKind.Wall || kind == EdgeKind.LowWall || kind == EdgeKind.Window;
        }

        /// <summary>Nombre de bords de cases d'une sorte donnée (bilans, tests).</summary>
        public int CountEdges(EdgeKind kind)
        {
            int count = 0;
            for (int z = 0; z < Depth; z++)
            {
                for (int x = 0; x < Width; x++)
                {
                    if (northEdges[x, z].Kind == kind) count++;
                    if (eastEdges[x, z].Kind == kind) count++;
                }
            }
            return count;
        }

        /// <summary>Vrai si au moins un des 4 bords de la case porte quelque chose.</summary>
        public bool HasAnyEdge(int x, int z)
        {
            return GetEdge(x, z, CardinalDirection.North).Kind != EdgeKind.None || GetEdge(x, z, CardinalDirection.East).Kind != EdgeKind.None
                || GetEdge(x, z, CardinalDirection.South).Kind != EdgeKind.None || GetEdge(x, z, CardinalDirection.West).Kind != EdgeKind.None;
        }
    }
}
