using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Construit dans la scène les bâtiments du plan (étape 40b), au lancement de la mission :
    /// murs fins sur les bords des cases (pleins, murets, fenêtres, portes), poteaux d'angle, sols, toits plats
    /// (praticables, avec parapet) ou toiles de tente, échelles, éléments isolés et objets de décor.
    ///
    /// Les murs sont sur le calque des obstacles : ils arrêtent la vue. Leurs colliders (18 cm d'épaisseur) restent
    /// dans la bande du bord, hors de la boîte qui cherche les obstacles des cases. Chaque morceau porte un EdgeBarrier
    /// que le scan de la grille lit avec un rayon à hauteur de genou. Les toits plats sont sur le calque du sol :
    /// le scan y trouve le second étage des cases.
    /// </summary>
    public static class StructureBuilder
    {
        public const float WallThickness = 0.18f;
        public const float LowWallHeight = 0.9f;
        public const float ParapetHeight = 0.5f;
        public const float WindowSill = 0.95f;
        public const float WindowTop = 2.05f;
        public const float DoorHeight = 2.1f;
        public const float RoofThickness = 0.2f;

        private const float PostSize = 0.24f;
        private const float FloorThickness = 0.02f;
        private const float TentRise = 0.9f;
        private const float TentOverhang = 0.15f;
        private const float RoofOverhang = 0.06f;
        private const float GableOverhang = 0.35f;
        private const float GableRise = 1.3f;
        private const float DoorOpenAngle = 100f;
        private const float LadderWallGap = 0.35f;
        private const float LadderAboveRoof = 0.7f;
        private const float RuinMinimumRatio = 0.65f;
        private const string DoorFrameSuffix = "_Frame";

        /// <summary>Ce qui sert pendant une construction.</summary>
        private sealed class Context
        {
            public MapLayout Layout;
            public StructureKitData Kit;
            /// <summary>Environnement de la carte (étape 40c) : il remplace les matériaux de certains styles (peut être null).</summary>
            public MapEnvironmentData Environment;
            public int GroundLayer;
            public int ObstacleLayer;
            public Transform Root;
            public Transform Doors;
            public Transform Isolated;
            public readonly Dictionary<int, Transform> Buildings = new Dictionary<int, Transform>();
            /// <summary>Murs qui peuvent s'abaisser (étape 78), par bord de case (nord ou est) : les poteaux d'angle les retrouvent.</summary>
            public readonly Dictionary<(int x, int z, CardinalDirection side), WallSection> Walls =
                new Dictionary<(int x, int z, CardinalDirection side), WallSection>();
            private readonly Dictionary<StructureStyle, StructureKitData.StyleMaterials> styles =
                new Dictionary<StructureStyle, StructureKitData.StyleMaterials>();

            /// <summary>Matériaux d'un style : ceux du kit, remplacés par ceux de l'environnement s'il en donne.</summary>
            public StructureKitData.StyleMaterials GetStyle(StructureStyle style)
            {
                if (!styles.TryGetValue(style, out StructureKitData.StyleMaterials materials))
                {
                    materials = MapEnvironmentData.ResolveStyle(Environment, Kit, style);
                    styles.Add(style, materials);
                }
                return materials;
            }

            public Transform BuildingRoot(int index)
            {
                if (!Buildings.TryGetValue(index, out Transform building))
                {
                    MapStructure structure = Layout.Structures[index];
                    building = new GameObject($"{(structure.IsEnclosure ? "Enclosure" : "Building")}_{index:00}_{structure.Style}").transform;
                    building.SetParent(Root, false);
                    Buildings.Add(index, building);
                }
                return building;
            }
        }

        /// <summary>
        /// Construit les bâtiments, les murets et les objets de décor du plan. Retourne la racine des constructions
        /// (regroupée pour l'affichage en mode Play) ; les portes (« Doors ») et les objets de décor (« Props ») sont
        /// rangés à part : les portes pivotent, les objets peuvent être détruits.
        /// environment (étape 40c, facultatif) : matériaux propres à l'environnement (tentes couleur sable au désert…).
        /// </summary>
        public static Transform Build(MapLayout layout, StructureKitData kit, int groundLayer, int obstacleLayer, int seed,
            MapEnvironmentData environment = null, bool ammoDepot = false)
        {
            var root = new GameObject("Structures").transform;
            if (layout == null || !HasAnythingToBuild(layout))
            {
                return root;
            }
            if (kit == null)
            {
                Debug.LogWarning("[StructureBuilder] Pas de kit de construction : bâtiments et objets de décor absents.");
                return root;
            }

            var context = new Context
            {
                Layout = layout,
                Kit = kit,
                Environment = environment,
                GroundLayer = groundLayer,
                ObstacleLayer = obstacleLayer,
                Root = root,
                Doors = new GameObject("Doors").transform,
                Isolated = new GameObject("Isolated").transform
            };
            context.Isolated.SetParent(root, false);

            for (int i = 0; i < layout.Structures.Count; i++)
            {
                BuildShell(context, i);
            }
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    BuildEdge(context, x, z, CardinalDirection.North);
                    BuildEdge(context, x, z, CardinalDirection.East);
                }
            }
            BuildCornerPosts(context);
            BuildProps(context, seed, ammoDepot);

            if (Application.isPlaying)
            {
                // Murs, sols et toits ne bougent jamais : regroupés pour l'affichage.
                StaticBatchingUtility.Combine(root.gameObject);
            }
            return root;
        }

        private static bool HasAnythingToBuild(MapLayout layout)
        {
            if (layout.Structures.Count > 0 || layout.CountEdges(EdgeKind.LowWall) > 0)
            {
                return true;
            }
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    if (MapLayout.IsPropSymbol(layout.GetObject(x, z)))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static float BaseHeight(MapLayout layout, int x, int z)
        {
            return layout.IsInside(x, z) ? layout.GetLevel(x, z) * MapWorldBuilder.LevelHeight : 0f;
        }

        /// <summary>Hauteur des murs d'un bâtiment (sous la dalle d'un toit plat).</summary>
        private static float WallPieceHeight(MapStructure structure)
        {
            return structure.Roof == RoofKind.Flat ? structure.WallHeight - RoofThickness : structure.WallHeight;
        }

        /// <summary>Murs du temple en ruine : sans toit, ils sont restés debout à des hauteurs différentes.</summary>
        private static bool IsRuin(MapLayout layout, MapStructure structure)
        {
            return (layout.Site == SiteKind.RuinedTemple || layout.Site == SiteKind.CrashedShip) && structure.Roof == RoofKind.None && !structure.IsEnclosure;
        }

        // ------------------------------------------------------------------
        // Sols, toits, échelles
        // ------------------------------------------------------------------

        private static void BuildShell(Context context, int index)
        {
            MapStructure structure = context.Layout.Structures[index];
            Transform building = context.BuildingRoot(index);
            StructureKitData.StyleMaterials materials = context.GetStyle(structure.Style);
            float baseY = BaseHeight(context.Layout, structure.Area.xMin, structure.Area.yMin);
            var center = new Vector3(structure.Area.center.x, baseY, structure.Area.center.y);

            // Sol intérieur : visuel seulement (la grille marche sur le terrain ou le bloc de relief juste dessous).
            if (!structure.IsEnclosure && materials != null && materials.floor != null)
            {
                AddBox("Floor", building, new Vector3(structure.Area.width, FloorThickness, structure.Area.height),
                    center + Vector3.up * (FloorThickness / 2f + 0.003f), materials.floor, context.ObstacleLayer, null);
            }

            if (structure.HasUpperFloor)
            {
                BuildUpperFloor(context, index, structure, building, center, materials);
            }
            else if (structure.Roof == RoofKind.Flat)
            {
                BuildFlatRoof(context, structure, building, center, materials);
            }
            else if (structure.Roof == RoofKind.Tent)
            {
                BuildTentRoof(context, structure, building, center, materials);
            }

            if (structure.HasLadder)
            {
                BuildLadder(context, structure, building, baseY, structure.LadderCell, structure.LadderSide, materials);
            }
            if (structure.HasUpperFloor)
            {
                BuildLadder(context, structure, building, baseY, structure.HatchCell, structure.HatchSide, materials);
            }
        }

        /// <summary>
        /// Étage d'une maison (étape 146) : un plancher praticable percé d'une trappe, des murs et des fenêtres sur tout le pourtour, des caisses,
        /// et un vrai toit au-dessus (calque des obstacles : on n'y monte pas). Tout est rangé sous le plancher, qui s'efface avec ce qu'il porte.
        /// </summary>
        private static void BuildUpperFloor(Context context, int index, MapStructure structure, Transform building, Vector3 center,
            StructureKitData.StyleMaterials materials)
        {
            var floor = new GameObject("UpperFloor") { layer = context.GroundLayer };
            floor.transform.SetParent(building, false);
            var section = floor.AddComponent<RoofSection>();
            section.Configure(structure.Area);
            float top = center.y + structure.WallHeight;
            Material wall = materials != null ? materials.wall : null;
            Material boards = materials != null && materials.floor != null ? materials.floor : wall;
            foreach (Rect part in GetSlabParts(structure))
            {
                var size = new Vector3(part.width, RoofThickness, part.height);
                AddBox("Slab", floor.transform, size, new Vector3(part.center.x, top - RoofThickness / 2f, part.center.y), boards, context.GroundLayer, size);
            }

            var upperWalls = new Dictionary<CardinalDirection, List<WallSection>>();
            foreach (CardinalDirection side in AllSides)
            {
                upperWalls[side] = new List<WallSection>();
                foreach (Vector2Int cell in SideCellsOf(structure.Area, side))
                {
                    upperWalls[side].Add(BuildUpperWall(context, index, structure, floor.transform, cell, side, top, materials));
                }
            }
            BuildUpperPosts(context, index, structure, floor.transform, top, upperWalls, materials);

            foreach (Vector2Int cell in structure.UpperCrates)
            {
                GameObject prefab = context.Kit.GetProp(MapLayout.CrateSymbol, context.Layout.Site, cell.x, cell.y, index);
                if (prefab != null)
                {
                    Object.Instantiate(prefab, new Vector3(cell.x + 0.5f, top, cell.y + 0.5f), Quaternion.Euler(0f, 90f * ((cell.x + cell.y) % 4), 0f),
                        floor.transform).name = $"UpperCrate_{cell.x}_{cell.y}";
                }
            }

            BuildTopRoof(context, structure, floor.transform, new Vector3(center.x, top, center.z), materials).PlaceOn(section);
        }

        /// <summary>Le plancher autour de la trappe : jusqu'à quatre rectangles, qui débordent un peu des murs comme un toit plat.</summary>
        internal static List<Rect> GetSlabParts(MapStructure structure)
        {
            const float edge = WallThickness / 2f + RoofOverhang;
            RectInt area = structure.Area;
            float left = area.xMin - edge, right = area.xMax + edge, back = area.yMin - edge, front = area.yMax + edge;
            // La trappe d'une case contre le mur s'arrête au nu du mur : le débord du plancher reste en place, sous le mur de l'étage.
            float holeLeft = structure.HatchCell.x, holeBack = structure.HatchCell.y, holeRight = holeLeft + 1f, holeFront = holeBack + 1f;
            var parts = new List<Rect>(4);
            void Add(float xMin, float zMin, float xMax, float zMax)
            {
                if (xMax - xMin > 0.01f && zMax - zMin > 0.01f)
                {
                    parts.Add(Rect.MinMaxRect(xMin, zMin, xMax, zMax));
                }
            }
            Add(left, back, right, holeBack);
            Add(left, holeFront, right, front);
            Add(left, holeBack, holeLeft, holeFront);
            Add(holeRight, holeBack, right, holeFront);
            return parts;
        }

        private static WallSection BuildUpperWall(Context context, int index, MapStructure structure, Transform floor, Vector2Int cell, CardinalDirection side,
            float baseY, StructureKitData.StyleMaterials materials)
        {
            (Vector3 center, float yaw) = EdgePlacement(cell.x, cell.y, side, baseY);
            const float height = MapStructure.UpperWallHeight;
            Material wall = materials != null ? materials.wall : null;
            Material trim = materials != null && materials.trim != null ? materials.trim : wall;
            string name = $"Upper_{cell.x}_{cell.y}_{side}";
            GameObject piece;
            if (UpperFloorRules.IsLadderOpening(structure, cell, side))
            {
                piece = NewPiece(name + "_Opening", floor, center, yaw, context.ObstacleLayer); // pas de porte : l'échelle arrive là
                AddOpeningFrame(piece.transform, height, wall, trim, context.ObstacleLayer);
                piece.AddComponent<WallSection>();
            }
            else if (structure.UpperWindows.Contains((cell, side)))
            {
                piece = BuildWindow(context, floor, name + "_Window", center, yaw, height, materials);
                AddStub(piece, piece.transform, WallThickness + 0.06f, trim);
            }
            else
            {
                piece = BuildWall(context, floor, name + "_Wall", center, yaw, height, structure.Style, materials);
                AddStub(piece, piece.transform, WallThickness + 0.02f, wall);
            }
            (int dx, int dz) = MapLayout.GetOffset(side);
            var section = piece.GetComponent<WallSection>();
            section.Configure(index, false, new Vector3(dx, 0f, dz), height, isUpper: true);
            return section;
        }

        /// <summary>Poteaux aux quatre coins de l'étage : ils cachent les jointures et s'abaissent avec leurs deux murs.</summary>
        private static void BuildUpperPosts(Context context, int index, MapStructure structure, Transform floor, float baseY,
            Dictionary<CardinalDirection, List<WallSection>> walls, StructureKitData.StyleMaterials materials)
        {
            bool framed = structure.Style == StructureStyle.Wood;
            Material material = materials == null ? null : framed && materials.trim != null ? materials.trim : materials.wall;
            const float height = MapStructure.UpperWallHeight;
            foreach (CardinalDirection vertical in new[] { CardinalDirection.West, CardinalDirection.East })
            {
                foreach (CardinalDirection horizontal in new[] { CardinalDirection.South, CardinalDirection.North })
                {
                    // Les cases d'un côté sont rangées d'ouest en est, ou du sud au nord.
                    List<WallSection> first = walls[vertical], second = walls[horizontal];
                    var pair = new List<WallSection>
                    {
                        first[horizontal == CardinalDirection.South ? 0 : first.Count - 1], second[vertical == CardinalDirection.West ? 0 : second.Count - 1]
                    };
                    var position = new Vector3(vertical == CardinalDirection.West ? structure.Area.xMin : structure.Area.xMax, baseY + height / 2f,
                        horizontal == CardinalDirection.South ? structure.Area.yMin : structure.Area.yMax);
                    GameObject post = AddBox("UpperPost", floor, new Vector3(PostSize, height, PostSize), position, material, context.ObstacleLayer, null);
                    var section = post.AddComponent<WallSection>();
                    section.ConfigurePost(index, height, pair, isUpper: true);
                    section.ConfigureStub(post.transform, new Vector3(PostSize, WallCutRules.StubHeight + 0.02f, PostSize),
                        new Vector3(0f, (WallCutRules.StubHeight + 0.02f - height) / 2f, 0f), material);
                }
            }
        }

        /// <summary>Toit de l'étage : à deux pans sur les maisons de pierre et de bois, plat ailleurs.</summary>
        private static RoofSection BuildTopRoof(Context context, MapStructure structure, Transform floor, Vector3 center, StructureKitData.StyleMaterials materials)
        {
            var roof = new GameObject("TopRoof") { layer = context.ObstacleLayer };
            roof.transform.SetParent(floor, false);
            roof.transform.position = center;
            var section = roof.AddComponent<RoofSection>();
            section.Configure(structure.Area, 2);
            Material material = materials != null ? materials.roof : null;
            if (structure.Style == StructureStyle.Stone || structure.Style == StructureStyle.Wood)
            {
                var footprint = new Vector2(structure.Area.width + 2f * GableOverhang, structure.Area.height + 2f * GableOverhang);
                Mesh mesh = StructureMeshes.TentRoof(footprint, MapStructure.UpperWallHeight, GableRise, roof.transform.localToWorldMatrix);
                roof.AddComponent<MeshFilter>().sharedMesh = mesh;
                roof.AddComponent<MeshRenderer>().sharedMaterial = material;
                roof.AddComponent<MeshCollider>().sharedMesh = mesh;
                return section;
            }
            var size = new Vector3(structure.Area.width + 2f * GableOverhang, RoofThickness, structure.Area.height + 2f * GableOverhang);
            AddBox("Slab", roof.transform, size, new Vector3(0f, MapStructure.UpperWallHeight + RoofThickness / 2f, 0f), material, context.ObstacleLayer, size);
            return section;
        }

        /// <summary>Dalle de toit praticable (calque du sol), parapet sur le pourtour sauf au débouché de l'échelle.</summary>
        private static void BuildFlatRoof(Context context, MapStructure structure, Transform building, Vector3 center,
            StructureKitData.StyleMaterials materials)
        {
            var roof = new GameObject("Roof") { layer = context.GroundLayer };
            roof.transform.SetParent(building, false);
            roof.AddComponent<RoofSection>().Configure(structure.Area);

            float top = center.y + structure.WallHeight;
            var slabSize = new Vector3(structure.Area.width + WallThickness + 2f * RoofOverhang, RoofThickness,
                structure.Area.height + WallThickness + 2f * RoofOverhang);
            AddBox("Slab", roof.transform, slabSize, new Vector3(center.x, top - RoofThickness / 2f, center.z),
                materials != null ? materials.roof : null, context.GroundLayer, slabSize);

            if (!structure.HasParapet)
            {
                return;
            }
            Material parapetMaterial = materials != null ? materials.wall : null;
            foreach (CardinalDirection side in AllSides)
            {
                foreach (Vector2Int cell in SideCellsOf(structure.Area, side))
                {
                    if (structure.HasLadder && structure.LadderCell == Step(cell, side))
                    {
                        continue; // débouché de l'échelle
                    }
                    (Vector3 edgeCenter, float yaw) = EdgePlacement(cell.x, cell.y, side, top);
                    GameObject piece = NewPiece("Parapet", roof.transform, edgeCenter, yaw, context.ObstacleLayer);
                    piece.AddComponent<EdgeBarrier>().Configure(EdgeKind.LowWall, CoverLevel.Partial);
                    AddBox("Body", piece.transform, new Vector3(1f, ParapetHeight, WallThickness), new Vector3(0f, ParapetHeight / 2f, 0f),
                        parapetMaterial, context.ObstacleLayer, new Vector3(1f + WallThickness, ParapetHeight, WallThickness));
                }
            }
        }

        /// <summary>Toile de tente à deux pans (calque des obstacles : elle cache l'intérieur, on ne monte pas dessus).</summary>
        private static void BuildTentRoof(Context context, MapStructure structure, Transform building, Vector3 center,
            StructureKitData.StyleMaterials materials)
        {
            var roof = new GameObject("Roof") { layer = context.ObstacleLayer };
            roof.transform.SetParent(building, false);
            roof.transform.position = center;
            roof.AddComponent<RoofSection>().Configure(structure.Area);
            var footprint = new Vector2(structure.Area.width + 2f * TentOverhang, structure.Area.height + 2f * TentOverhang);
            Mesh mesh = StructureMeshes.TentRoof(footprint, structure.WallHeight, TentRise, roof.transform.localToWorldMatrix);
            roof.AddComponent<MeshFilter>().sharedMesh = mesh;
            roof.AddComponent<MeshRenderer>().sharedMaterial = materials != null ? materials.roof : null;
            roof.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>
        /// Échelle dehors, appuyée contre le bord du toit : relie la case au pied du mur (en bas) à la case du toit
        /// juste derrière (en haut). Les soldats y grimpent (GridLadder, lu par le scan de la grille).
        /// </summary>
        private static void BuildLadder(Context context, MapStructure structure, Transform building, float baseY, Vector2Int footCell,
            CardinalDirection direction, StructureKitData.StyleMaterials materials)
        {
            (int dx, int dz) = MapLayout.GetOffset(direction);
            var toward = new Vector3(dx, 0f, dz);
            var foot = new Vector3(footCell.x + 0.5f, baseY, footCell.y + 0.5f);
            Vector3 topCell = foot + toward + Vector3.up * structure.WallHeight;
            // Le haut de l'échelle touche le bord de la dalle (qui dépasse un peu du mur).
            float outerFace = WallThickness / 2f + (structure.Roof == RoofKind.Flat ? RoofOverhang : 0f);
            Vector3 border = foot + toward * 0.5f;
            Vector3 bottom = border - toward * (outerFace + LadderWallGap);

            float length = structure.WallHeight + LadderAboveRoof;
            float tilt = Mathf.Atan2(LadderWallGap, length) * Mathf.Rad2Deg;
            var ladder = new GameObject("Ladder");
            ladder.transform.SetParent(building, false);
            ladder.transform.SetPositionAndRotation(bottom, Quaternion.LookRotation(toward) * Quaternion.Euler(tilt, 0f, 0f));
            ladder.AddComponent<GridLadder>().Configure(foot, topCell);

            Material material = structure.Style == StructureStyle.Metal && materials != null && materials.trim != null
                ? materials.trim
                : context.Kit.Ladder;
            int layer = ladder.layer;
            foreach (float side in new[] { -0.24f, 0.24f })
            {
                AddBox("Rail", ladder.transform, new Vector3(0.06f, length, 0.07f), new Vector3(side, length / 2f, 0f), material, layer, null);
            }
            for (float y = 0.3f; y < length - 0.1f; y += 0.3f)
            {
                AddBox("Rung", ladder.transform, new Vector3(0.48f, 0.04f, 0.05f), new Vector3(0f, y, 0f), material, layer, null);
            }
        }

        // ------------------------------------------------------------------
        // Bords des cases : murs, murets, fenêtres, portes
        // ------------------------------------------------------------------

        private static void BuildEdge(Context context, int x, int z, CardinalDirection side)
        {
            MapLayout layout = context.Layout;
            MapEdge edge = layout.GetEdge(x, z, side);
            if (edge.Kind == EdgeKind.None)
            {
                return;
            }

            Vector2Int across = Step(new Vector2Int(x, z), side);
            float baseY = Mathf.Max(BaseHeight(layout, x, z), BaseHeight(layout, across.x, across.y));
            (Vector3 center, float yaw) = EdgePlacement(x, z, side, baseY);
            MapStructure structure = edge.Structure >= 0 && edge.Structure < layout.Structures.Count ? layout.Structures[edge.Structure] : null;
            Transform parent = structure != null ? context.BuildingRoot(edge.Structure) : context.Isolated;
            StructureKitData.StyleMaterials materials = context.GetStyle(edge.Style);
            float height = structure != null ? WallPieceHeight(structure) : LowWallHeight;
            string name = $"{edge.Kind}_{x}_{z}_{side}";
            GameObject piece = null;

            switch (edge.Kind)
            {
                case EdgeKind.Wall:
                    if (structure != null && IsRuin(layout, structure))
                    {
                        // Toujours plus haut que les yeux : le mur en ruine arrête la vue comme un mur entier.
                        height *= Mathf.Lerp(RuinMinimumRatio, 1f, Hash01(x, z, (int)side));
                    }
                    piece = BuildWall(context, parent, name, center, yaw, height, edge.Style, materials);
                    AddStub(piece, piece.transform, WallThickness + 0.02f, materials != null ? materials.wall : null);
                    break;
                case EdgeKind.LowWall:
                    BuildLowWall(context, parent, name, center, yaw, Mathf.Min(height, LowWallHeight), edge, materials);
                    break;
                case EdgeKind.Window:
                    piece = BuildWindow(context, parent, name, center, yaw, height, materials);
                    // Le pied d'une fenêtre a la couleur de son encadrement : on la distingue d'un mur plein.
                    AddStub(piece, piece.transform, WallThickness + 0.06f,
                        materials == null ? null : materials.trim != null ? materials.trim : materials.wall);
                    break;
                case EdgeKind.Door:
                    piece = BuildDoor(context, parent, name, center, yaw, height, edge.Style, materials);
                    break;
            }
            if (piece != null)
            {
                MarkAsWall(context, piece, x, z, side, edge.Structure, structure, height);
            }
        }

        /// <summary>
        /// Étape 78 : ce mur s'abaisse quand il gêne la vue (WallVisibilityController). Le battant d'une porte est un objet à part :
        /// il suit la même règle que son encadrement.
        /// </summary>
        private static void MarkAsWall(Context context, GameObject piece, int x, int z, CardinalDirection side, int building,
            MapStructure structure, float height)
        {
            Vector2Int across = Step(new Vector2Int(x, z), side);
            bool insideHere = structure != null && structure.Contains(x, z);
            bool insideAcross = structure != null && structure.Contains(across.x, across.y);
            Vector3 toward = new Vector3(across.x - x, 0f, across.y - z);
            Vector3 outward = insideAcross && !insideHere ? -toward : toward;
            WallSection wall = piece.GetComponent<WallSection>();
            if (wall == null)
            {
                wall = piece.AddComponent<WallSection>();
            }
            wall.Configure(structure != null ? building : -1, insideHere && insideAcross, outward, height);
            context.Walls[(x, z, side)] = wall;
            Transform door = context.Doors.Find(piece.name.Replace(DoorFrameSuffix, string.Empty));
            if (piece.name.EndsWith(DoorFrameSuffix) && door != null)
            {
                door.GetComponent<WallSection>().Configure(wall.Building, wall.IsInner, outward, height);
            }
        }

        /// <summary>Pied du mur, qui reste visible quand le mur est abaissé.</summary>
        private static void AddStub(GameObject piece, Transform parent, float thickness, Material material)
        {
            piece.AddComponent<WallSection>().ConfigureStub(parent, new Vector3(1f, WallCutRules.StubHeight, thickness),
                new Vector3(0f, WallCutRules.StubHeight / 2f, 0f), material);
        }

        private static GameObject BuildWall(Context context, Transform parent, string name, Vector3 center, float yaw, float height, StructureStyle style,
            StructureKitData.StyleMaterials materials)
        {
            GameObject piece = NewPiece(name, parent, center, yaw, context.ObstacleLayer);
            // La toile d'une tente arrête la vue mais protège mal.
            piece.AddComponent<EdgeBarrier>().Configure(EdgeKind.Wall, style == StructureStyle.Canvas ? CoverLevel.Partial : CoverLevel.Full);
            MakeBreachable(context, piece, style == StructureStyle.Canvas ? DestructibleCover.LightStrength : DestructibleCover.WallStrength);
            var colliderSize = new Vector3(1f + WallThickness, height, WallThickness);
            Material wall = materials != null ? materials.wall : null;

            if (style == StructureStyle.Palisade)
            {
                // Rondins plantés côte à côte, de hauteurs un peu différentes ; un seul collider pour le morceau.
                AddCollider(piece, colliderSize, new Vector3(0f, height / 2f, 0f));
                for (int i = 0; i < 4; i++)
                {
                    float logHeight = height + (Hash01(Mathf.RoundToInt(center.x * 4f) + i, Mathf.RoundToInt(center.z * 4f), 7) - 0.5f) * 0.25f;
                    AddCylinder("Log", piece.transform, 0.26f, logHeight, new Vector3(-0.375f + i * 0.25f, 0f, 0f), wall, context.ObstacleLayer);
                }
                return piece;
            }

            float thickness = style == StructureStyle.Canvas ? 0.08f : WallThickness;
            AddBox("Body", piece.transform, new Vector3(1f, height, thickness), new Vector3(0f, height / 2f, 0f), wall, context.ObstacleLayer, colliderSize);
            return piece;
        }

                /// <summary>Étape 121 : une explosion assez forte ouvre ce mur, cette fenêtre ou cette porte. Pas dans la base ni dans un vaisseau.</summary>
        private static void MakeBreachable(Context context, GameObject piece, int strength)
        {
            if (!context.Layout.HasSolidWalls)
            {
                piece.AddComponent<DestructibleCover>().Configure(strength);
            }
        }

        private static void BuildLowWall(Context context, Transform parent, string name, Vector3 center, float yaw, float height, MapEdge edge,
            StructureKitData.StyleMaterials materials)
        {
            GameObject piece = NewPiece(name, parent, center, yaw, context.ObstacleLayer);
            piece.AddComponent<EdgeBarrier>().Configure(EdgeKind.LowWall, CoverLevel.Partial);
            if (edge.IsDestructible)
            {
                piece.AddComponent<DestructibleCover>(); // une grenade le détruit (le scan retire alors le bord)
            }
            var colliderSize = new Vector3(1f, height, WallThickness);
            Material wall = materials != null ? materials.wall : null;

            if (edge.Style == StructureStyle.Sandbags)
            {
                // Trois rangs de sacs de sable décalés ; un seul collider pour le morceau.
                AddCollider(piece, colliderSize, new Vector3(0f, height / 2f, 0f));
                float bagHeight = height / 3f;
                for (int row = 0; row < 3; row++)
                {
                    float offset = row % 2 == 0 ? 0f : 0.17f;
                    for (int i = 0; i < 3; i++)
                    {
                        float bagX = -0.34f + i * 0.34f + offset;
                        if (bagX > 0.4f)
                        {
                            continue;
                        }
                        AddBox("Bag", piece.transform, new Vector3(0.36f, bagHeight * 0.95f, 0.34f), new Vector3(bagX, bagHeight * (row + 0.5f), 0f),
                            wall, context.ObstacleLayer, null);
                    }
                }
                return;
            }

            AddBox("Body", piece.transform, new Vector3(1f, height, 0.3f), new Vector3(0f, height / 2f, 0f), wall, context.ObstacleLayer, colliderSize);
        }

        /// <summary>Fenêtre : allège et linteau (avec colliders), encadrement. On voit et on tire au travers ; on ne passe pas.</summary>
        private static GameObject BuildWindow(Context context, Transform parent, string name, Vector3 center, float yaw, float height,
            StructureKitData.StyleMaterials materials)
        {
            GameObject piece = NewPiece(name, parent, center, yaw, context.ObstacleLayer);
            piece.AddComponent<EdgeBarrier>().Configure(EdgeKind.Window, CoverLevel.Partial);
            MakeBreachable(context, piece, DestructibleCover.LightStrength);
            Material wall = materials != null ? materials.wall : null;
            Material trim = materials != null && materials.trim != null ? materials.trim : wall;
            int layer = context.ObstacleLayer;

            AddBox("Sill", piece.transform, new Vector3(1f, WindowSill, WallThickness), new Vector3(0f, WindowSill / 2f, 0f), wall, layer,
                new Vector3(1f + WallThickness, WindowSill, WallThickness));
            float lintelHeight = Mathf.Max(0.1f, height - WindowTop);
            AddBox("Lintel", piece.transform, new Vector3(1f, lintelHeight, WallThickness), new Vector3(0f, WindowTop + lintelHeight / 2f, 0f), wall, layer,
                new Vector3(1f + WallThickness, lintelHeight, WallThickness));
            // Encadrement (sans collider).
            float opening = WindowTop - WindowSill;
            foreach (float side in new[] { -0.46f, 0.46f })
            {
                AddBox("Jamb", piece.transform, new Vector3(0.08f, opening, WallThickness + 0.04f), new Vector3(side, WindowSill + opening / 2f, 0f),
                    trim, layer, null);
            }
            AddBox("Ledge", piece.transform, new Vector3(1f, 0.05f, WallThickness + 0.1f), new Vector3(0f, WindowSill, 0f), trim, layer, null);
            return piece;
        }

        /// <summary>Retourne l'encadrement. Linteau fixe (avec le bâtiment), et battant de porte à part : il pivote quand la porte s'ouvre (GridDoor).</summary>
        private static GameObject BuildDoor(Context context, Transform parent, string name, Vector3 center, float yaw, float height, StructureStyle style,
            StructureKitData.StyleMaterials materials)
        {
            Material wall = materials != null ? materials.wall : null;
            Material trim = materials != null && materials.trim != null ? materials.trim : wall;
            int layer = context.ObstacleLayer;

            // Le linteau est plus haut que le rayon du scan : il ne compte pas comme un bord.
            GameObject frame = NewPiece(name + DoorFrameSuffix, parent, center, yaw, layer);
            AddOpeningFrame(frame.transform, height, wall, trim, layer);

            GameObject door = NewPiece(name, context.Doors, center, yaw, layer);
            door.AddComponent<EdgeBarrier>().Configure(EdgeKind.Door, CoverLevel.Full);
            MakeBreachable(context, door, DestructibleCover.LightStrength);
            var hinge = new GameObject("Hinge") { layer = layer };
            hinge.transform.SetParent(door.transform, false);
            hinge.transform.localPosition = new Vector3(-0.44f, 0f, 0f);
            AddBox("Leaf", hinge.transform, new Vector3(0.88f, DoorHeight - 0.02f, 0.07f), new Vector3(0.44f, DoorHeight / 2f, 0f),
                context.Kit.GetDoor(style), layer, new Vector3(0.88f, DoorHeight - 0.02f, 0.1f));
            door.AddComponent<GridDoor>().Configure(hinge.transform, DoorOpenAngle);
            // Le pied du battant est accroché à la charnière : il pivote avec la porte.
            door.AddComponent<WallSection>().ConfigureStub(hinge.transform, new Vector3(0.88f, WallCutRules.StubHeight, 0.09f),
                new Vector3(0.44f, WallCutRules.StubHeight / 2f, 0f), context.Kit.GetDoor(style));
            return frame;
        }

        /// <summary>Linteau et montants d'une ouverture : une porte, ou le débouché d'une échelle à l'étage.</summary>
        private static void AddOpeningFrame(Transform frame, float height, Material wall, Material trim, int layer)
        {
            float lintelHeight = Mathf.Max(0.1f, height - DoorHeight);
            AddBox("Lintel", frame, new Vector3(1f, lintelHeight, WallThickness), new Vector3(0f, DoorHeight + lintelHeight / 2f, 0f), wall, layer,
                new Vector3(1f + WallThickness, lintelHeight, WallThickness));
            foreach (float side in new[] { -0.47f, 0.47f })
            {
                AddBox("Jamb", frame, new Vector3(0.06f, DoorHeight, WallThickness + 0.03f), new Vector3(side, DoorHeight / 2f, 0f), trim, layer, null);
            }
        }

        // ------------------------------------------------------------------
        // Poteaux d'angle
        // ------------------------------------------------------------------

        /// <summary>
        /// Un poteau (un peu plus épais que les murs) à chaque coin où des murs se rencontrent en angle, et au bout d'un mur :
        /// il cache les jointures. Visuel seulement.
        /// </summary>
        private static void BuildCornerPosts(Context context)
        {
            MapLayout layout = context.Layout;
            var posts = new GameObject("CornerPosts").transform;
            posts.SetParent(context.Root, false);
            var arms = new MapEdge[4];
            for (int vz = 0; vz <= layout.Depth; vz++)
            {
                for (int vx = 0; vx <= layout.Width; vx++)
                {
                    // Bords qui partent du coin (vx, vz) : vers le nord, l'est, le sud, l'ouest.
                    arms[0] = VerticalEdge(layout, vx, vz);
                    arms[1] = HorizontalEdge(layout, vx, vz);
                    arms[2] = VerticalEdge(layout, vx, vz - 1);
                    arms[3] = HorizontalEdge(layout, vx - 1, vz);

                    int count = 0;
                    float height = 0f;
                    MapEdge first = default;
                    for (int i = 0; i < 4; i++)
                    {
                        if (!IsTall(arms[i]))
                        {
                            continue;
                        }
                        if (count == 0)
                        {
                            first = arms[i];
                        }
                        count++;
                        MapStructure structure = arms[i].Structure >= 0 ? layout.Structures[arms[i].Structure] : null;
                        height = Mathf.Max(height, structure != null ? WallPieceHeight(structure) : LowWallHeight);
                    }
                    bool straight = count == 2 && ((IsTall(arms[0]) && IsTall(arms[2])) || (IsTall(arms[1]) && IsTall(arms[3])));
                    if (count == 0 || straight)
                    {
                        continue;
                    }

                    // Poteaux en bois (maisons en bois, tentes) ou en métal (avant-poste) ; ailleurs dans la matière du mur.
                    StructureKitData.StyleMaterials materials = context.GetStyle(first.Style);
                    bool framed = first.Style == StructureStyle.Wood || first.Style == StructureStyle.Canvas || first.Style == StructureStyle.Metal;
                    Material material = materials == null ? null : framed && materials.trim != null ? materials.trim : materials.wall;
                    float baseY = BaseHeight(layout, Mathf.Min(vx, layout.Width - 1), Mathf.Min(vz, layout.Depth - 1));
                    float postHeight = height + 0.02f;
                    GameObject post = AddBox("Post", posts, new Vector3(PostSize, postHeight, PostSize), new Vector3(vx, baseY + postHeight / 2f, vz),
                        material, context.ObstacleLayer, null);

                    // Étape 78 : le poteau s'abaisse avec les murs qu'il relie.
                    var walls = new List<WallSection>(4);
                    AddWall(context, walls, vx - 1, vz, CardinalDirection.East);
                    AddWall(context, walls, vx, vz - 1, CardinalDirection.North);
                    AddWall(context, walls, vx - 1, vz - 1, CardinalDirection.East);
                    AddWall(context, walls, vx - 1, vz - 1, CardinalDirection.North);
                    var section = post.AddComponent<WallSection>();
                    section.ConfigurePost(first.Structure, postHeight, walls);
                    section.ConfigureStub(post.transform, new Vector3(PostSize, WallCutRules.StubHeight + 0.02f, PostSize),
                        new Vector3(0f, (WallCutRules.StubHeight + 0.02f - postHeight) / 2f, 0f), material);
                }
            }
        }

        private static void AddWall(Context context, List<WallSection> walls, int x, int z, CardinalDirection side)
        {
            if (context.Walls.TryGetValue((x, z, side), out WallSection wall))
            {
                walls.Add(wall);
            }
        }

        /// <summary>Mur, fenêtre ou porte (pas les murets ni la palissade, dont les rondins font déjà le coin).</summary>
        private static bool IsTall(MapEdge edge)
        {
            return (edge.Kind == EdgeKind.Wall || edge.Kind == EdgeKind.Window || edge.Kind == EdgeKind.Door) && edge.Style != StructureStyle.Palisade;
        }

        /// <summary>Bord sur la ligne x = vx, entre les rangées z et z + 1.</summary>
        private static MapEdge VerticalEdge(MapLayout layout, int vx, int z)
        {
            if (z < 0 || z >= layout.Depth || vx <= 0 || vx > layout.Width)
            {
                return default;
            }
            return layout.GetEdge(vx - 1, z, CardinalDirection.East);
        }

        /// <summary>Bord sur la ligne z = vz, entre les colonnes x et x + 1.</summary>
        private static MapEdge HorizontalEdge(MapLayout layout, int x, int vz)
        {
            if (x < 0 || x >= layout.Width || vz <= 0 || vz > layout.Depth)
            {
                return default;
            }
            return layout.GetEdge(x, vz - 1, CardinalDirection.North);
        }

        // ------------------------------------------------------------------
        // Objets de décor
        // ------------------------------------------------------------------

        /// <summary>Caisses, tonneaux, colonnes, statues, braseros, foyer : prefab du kit au centre de leur case.</summary>
        private static void BuildProps(Context context, int seed, bool ammoDepot)
        {
            MapLayout layout = context.Layout;
            Transform parent = null;
            var random = new MapRandom(unchecked(seed * 13 + 4321));
            var siteCenter = new Vector3(layout.SiteArea.center.x, 0f, layout.SiteArea.center.y);
            int count = 0;
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    char symbol = layout.GetObject(x, z);
                    if (!MapLayout.IsPropSymbol(symbol))
                    {
                        continue;
                    }
                    GameObject prefab = ammoDepot ? context.Kit.GetDepotProp(symbol, layout.Site, x, z, seed) // étape 93
                        : context.Kit.GetProp(symbol, layout.Site, x, z, seed);
                    if (prefab == null)
                    {
                        continue;
                    }
                    Vector3 position = MapWorldBuilder.CellCenter(layout, x, z);
                    float yaw;
                    if (symbol == MapLayout.CrateSymbol || symbol == MapLayout.BarrelSymbol)
                    {
                        yaw = 90f * random.Next(0, 4) + random.Next(-10, 11); // petite rotation : l'objet reste dans sa case
                    }
                    else
                    {
                        // Statues et braseros tournés vers le centre du site.
                        Vector3 toCenter = siteCenter - position;
                        yaw = Mathf.Round(Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg / 90f) * 90f;
                    }
                    if (parent == null)
                    {
                        parent = new GameObject("Props").transform;
                    }
                    GameObject instance = Object.Instantiate(prefab, position, Quaternion.Euler(0f, yaw, 0f), parent);
                    instance.name = $"{prefab.name}_{++count:000}";
                }
            }
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        private static readonly CardinalDirection[] AllSides =
            { CardinalDirection.North, CardinalDirection.East, CardinalDirection.South, CardinalDirection.West };

        /// <summary>Centre (à la hauteur donnée) et rotation d'un morceau posé sur un bord de case ; son axe local Z traverse le bord.</summary>
        private static (Vector3 center, float yaw) EdgePlacement(int x, int z, CardinalDirection side, float height)
        {
            switch (side)
            {
                case CardinalDirection.North: return (new Vector3(x + 0.5f, height, z + 1f), 0f);
                case CardinalDirection.South: return (new Vector3(x + 0.5f, height, z), 0f);
                case CardinalDirection.East: return (new Vector3(x + 1f, height, z + 0.5f), 90f);
                default: return (new Vector3(x, height, z + 0.5f), 90f);
            }
        }

        private static Vector2Int Step(Vector2Int cell, CardinalDirection side)
        {
            (int dx, int dz) = MapLayout.GetOffset(side);
            return new Vector2Int(cell.x + dx, cell.y + dz);
        }

        /// <summary>Cases du bâtiment le long d'un de ses côtés.</summary>
        private static IEnumerable<Vector2Int> SideCellsOf(RectInt area, CardinalDirection side)
        {
            switch (side)
            {
                case CardinalDirection.North:
                    for (int x = area.xMin; x < area.xMax; x++) yield return new Vector2Int(x, area.yMax - 1);
                    break;
                case CardinalDirection.South:
                    for (int x = area.xMin; x < area.xMax; x++) yield return new Vector2Int(x, area.yMin);
                    break;
                case CardinalDirection.East:
                    for (int z = area.yMin; z < area.yMax; z++) yield return new Vector2Int(area.xMax - 1, z);
                    break;
                default:
                    for (int z = area.yMin; z < area.yMax; z++) yield return new Vector2Int(area.xMin, z);
                    break;
            }
        }

        /// <summary>Valeur fixe entre 0 et 1 pour trois entiers (même carte : mêmes hauteurs de ruines, mêmes rondins).</summary>
        private static float Hash01(int a, int b, int c)
        {
            unchecked
            {
                uint hash = (uint)a * 73856093u ^ (uint)b * 19349663u ^ (uint)c * 83492791u;
                hash ^= hash >> 13;
                hash *= 0x5bd1e995u;
                hash ^= hash >> 15;
                return (hash & 0xFFFFu) / 65535f;
            }
        }

        private static GameObject NewPiece(string name, Transform parent, Vector3 position, float yaw, int layer)
        {
            var piece = new GameObject(name) { layer = layer };
            piece.transform.SetParent(parent, false);
            piece.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return piece;
        }

        /// <summary>
        /// Boîte à sa taille réelle (texture en mètres, continue d'un morceau à l'autre), à la position donnée dans le repère
        /// du parent ; collider de taille colliderSize (null : pas de collider).
        /// </summary>
        private static GameObject AddBox(string name, Transform parent, Vector3 size, Vector3 localPosition, Material material, int layer,
            Vector3? colliderSize)
        {
            var box = new GameObject(name) { layer = layer };
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPosition;
            box.AddComponent<MeshFilter>().sharedMesh = StructureMeshes.Box(size, Vector3.zero, box.transform.localToWorldMatrix);
            box.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (colliderSize.HasValue)
            {
                box.AddComponent<BoxCollider>().size = colliderSize.Value;
            }
            return box;
        }

        private static void AddCollider(GameObject piece, Vector3 size, Vector3 center)
        {
            var boxCollider = piece.AddComponent<BoxCollider>();
            boxCollider.size = size;
            boxCollider.center = center;
        }

        /// <summary>Cylindre (rondin) posé par sa base au point donné dans le repère du parent ; visuel seulement.</summary>
        private static void AddCylinder(string name, Transform parent, float diameter, float height, Vector3 localBase, Material material, int layer)
        {
            var cylinder = new GameObject(name) { layer = layer };
            cylinder.transform.SetParent(parent, false);
            cylinder.transform.localPosition = localBase + new Vector3(0f, height / 2f, 0f);
            cylinder.transform.localScale = new Vector3(diameter, height / 2f, diameter);
            cylinder.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            cylinder.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
