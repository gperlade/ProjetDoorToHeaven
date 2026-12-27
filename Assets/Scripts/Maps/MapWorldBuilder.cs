using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Construit le décor d'une carte dans la scène, d'après son plan (étape 40 : au lancement de la mission ;
    /// avant, l'outil d'éditeur le faisait une fois pour toutes) : terrain plat au niveau 0, blocs de relief
    /// (roche et dessus herbeux), rampes, arbres et rochers, porte des étoiles et DHD.
    /// Les colliders sont posés sur les calques « sol » et « obstacles » lus par le scan de la grille tactique.
    /// </summary>
    public static class MapWorldBuilder
    {
        /// <summary>Hauteur d'un niveau du plan, en mètres.</summary>
        public const float LevelHeight = 1f;
        private const int TerrainHeightmapResolution = 33;
        private const int TerrainAlphamapResolution = 16;
        // Résolution de la peinture du sol quand la carte a des chemins (environ 20 cm par point sur une carte de 56 cases).
        private const int PathAlphamapResolution = 256;

        /// <summary>Mètres couverts par une répétition de texture (à l'échelle 1 du matériau) sur les blocs, les chemins et les rampes.</summary>
        public const float TextureMeters = StructureMeshes.TextureMeters;

        /// <summary>Centre de la case dans la scène, à la hauteur de son niveau (le bas d'une rampe pour une rampe).</summary>
        public static Vector3 CellCenter(MapLayout layout, int x, int z)
        {
            return new Vector3(x + 0.5f, layout.GetLevel(x, z) * LevelHeight, z + 0.5f);
        }

        /// <summary>Rotation (en degrés autour de la verticale) d'un objet tourné vers cette direction (l'avant du modèle est +Z).</summary>
        public static float FacingYaw(CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.East: return 90f;
                case CardinalDirection.South: return 180f;
                case CardinalDirection.West: return 270f;
                default: return 0f;
            }
        }

        /// <summary>Terrain plat (niveau 0) de la taille de la carte, avec la texture de sol de l'environnement.</summary>
        public static Terrain BuildTerrain(MapLayout layout, MapEnvironmentData environment, int groundLayer)
        {
            var data = new TerrainData { heightmapResolution = TerrainHeightmapResolution };
            // La résolution doit être définie avant la taille : la changer réinitialise la taille.
            data.size = new Vector3(layout.Width, LevelHeight, layout.Depth);
            if (environment != null && environment.GroundLayer != null)
            {
                data.terrainLayers = new[] { environment.GroundLayer };
                data.alphamapResolution = TerrainAlphamapResolution;
                var weights = new float[TerrainAlphamapResolution, TerrainAlphamapResolution, 1];
                for (int i = 0; i < TerrainAlphamapResolution; i++)
                {
                    for (int j = 0; j < TerrainAlphamapResolution; j++)
                    {
                        weights[i, j, 0] = 1f;
                    }
                }
                data.SetAlphamaps(0, 0, weights);
            }

            GameObject terrainObject = Terrain.CreateTerrainGameObject(data);
            terrainObject.name = "Terrain";
            terrainObject.layer = groundLayer;
            terrainObject.transform.position = Vector3.zero;
            var terrain = terrainObject.GetComponent<Terrain>();
            if (environment != null && environment.TerrainMaterial != null)
            {
                terrain.materialTemplate = environment.TerrainMaterial;
            }
            return terrain;
        }

        /// <summary>
        /// Blocs de relief (une colonne de roche par case surélevée, dessus herbeux) et rampes.
        /// Avec un kit de construction (étape 40b) : dessus en terre battue sur les chemins, pas d'herbe sous le sol d'un bâtiment.
        /// </summary>
        public static Transform BuildRelief(MapLayout layout, MapEnvironmentData environment, int groundLayer, StructureKitData kit = null)
        {
            var relief = new GameObject("Relief") { layer = groundLayer }.transform;
            // Étape 40c : l'environnement peut teinter les chemins (sable au désert, neige tassée…).
            Material pathTopMaterial = environment != null ? environment.GetPathTop(kit) : kit != null ? kit.PathTop : null;
            StructureKitData.StyleMaterials stone = kit != null ? kit.GetStyle(StructureStyle.Sandstone) : null; // étape 143 : les degrés d'une pyramide
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    int level = layout.GetLevel(x, z);
                    RampDirection ramp = layout.GetRamp(x, z);
                    if (level > 0)
                    {
                        bool withTop = ramp == RampDirection.None && !HasBuildingFloor(layout, kit, environment, x, z);
                        GroundCover ground = layout.GetGround(x, z);
                        Material ownTop = ground == GroundCover.Natural || kit == null ? null : ground == GroundCover.Stone && stone != null ? stone.floor : pathTopMaterial;
                        CreateBlockColumn(layout, x, z, level, withTop && ownTop == null, relief, groundLayer, environment,
                            ground == GroundCover.Stone && stone != null ? stone.wall : null);
                        if (withTop && ownTop != null)
                        {
                            CreateTop($"PathTop_{x}_{z}", relief, groundLayer, x, z, level * LevelHeight, ownTop);
                        }
                    }
                    if (ramp != RampDirection.None)
                    {
                        CreateRamp(layout, x, z, ramp, relief, groundLayer, environment);
                    }
                }
            }
            if (Application.isPlaying)
            {
                // Les blocs ne bougent jamais : regroupés pour l'affichage (moins de travail pour la carte graphique).
                StaticBatchingUtility.Combine(relief.gameObject);
            }
            return relief;
        }

        /// <summary>
        /// Colonne de roche qui monte du sol jusqu'au niveau de la case, avec son collider.
        /// Une fine couche d'herbe (sans collider) est posée dessus, sauf sous une rampe.
        /// </summary>
        private static void CreateBlockColumn(MapLayout layout, int x, int z, int level, bool withTop, Transform parent, int groundLayer,
            MapEnvironmentData environment, Material sides = null)
        {
            float height = level * LevelHeight;
            var size = new Vector3(1f, height, 1f);
            // Le maillage est fait pour cette case : la texture de roche continue d'un bloc à l'autre, sans être étirée.
            GameObject column = CreateBox($"Block_{x}_{z}", parent, groundLayer, new Vector3(x + 0.5f, height / 2f, z + 0.5f), size,
                sides != null ? sides : environment != null ? environment.CliffMaterial : null);
            column.AddComponent<BoxCollider>().size = size;

            if (withTop)
            {
                CreateTop($"Top_{x}_{z}", parent, groundLayer, x, z, height, environment != null ? environment.TopMaterial : null);
            }
        }

        /// <summary>Vrai si un bâtiment pose son propre sol sur cette case (l'herbe du bloc passerait au travers).</summary>
        private static bool HasBuildingFloor(MapLayout layout, StructureKitData kit, MapEnvironmentData environment, int x, int z)
        {
            if (kit == null)
            {
                return false;
            }
            int index = layout.GetStructureAt(x, z);
            if (index < 0)
            {
                return false;
            }
            StructureKitData.StyleMaterials materials = MapEnvironmentData.ResolveStyle(environment, kit, layout.Structures[index].Style);
            return materials != null && materials.floor != null;
        }

        /// <summary>Fine couche (herbe, sable, neige ou terre battue d'un chemin) sur un bloc, sans collider ; texture alignée sur celle du terrain.</summary>
        private static void CreateTop(string name, Transform parent, int groundLayer, int x, int z, float height, Material material)
        {
            float thickness = GroundOverlay.DecorationThickness;
            CreateBox(name, parent, groundLayer, new Vector3(x + 0.5f, height + thickness / 2f, z + 0.5f), new Vector3(1f, thickness, 1f), material);
        }

        private static GameObject CreateBox(string name, Transform parent, int layer, Vector3 center, Vector3 size, Material material)
        {
            var box = new GameObject(name) { layer = layer };
            box.transform.SetParent(parent, false);
            box.transform.position = center;
            box.AddComponent<MeshFilter>().sharedMesh = StructureMeshes.Box(size, Vector3.zero, box.transform.localToWorldMatrix);
            box.AddComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        /// <summary>
        /// Peint les chemins du plan sur le terrain (étape 40b) : seconde couche de texture (terre battue du kit),
        /// bords adoucis et un peu irréguliers. Sans chemin ou sans kit, le terrain garde sa seule couche.
        /// </summary>
        public static void PaintPaths(Terrain terrain, MapLayout layout, MapEnvironmentData environment, StructureKitData kit)
        {
            // Étape 40c : couche des chemins de l'environnement (teintée comme son sol), sinon celle du kit.
            TerrainLayer pathLayer = environment != null ? environment.GetPathLayer(kit) : null;
            if (terrain == null || layout == null || kit == null || pathLayer == null || environment == null || environment.GroundLayer == null
                || !HasAnyPath(layout))
            {
                return;
            }

            TerrainData data = terrain.terrainData;
            data.terrainLayers = new[] { environment.GroundLayer, pathLayer };
            data.alphamapResolution = PathAlphamapResolution;
            int resolution = data.alphamapResolution;
            var weights = new float[resolution, resolution, 2];
            for (int row = 0; row < resolution; row++)
            {
                float worldZ = (row + 0.5f) / resolution * layout.Depth;
                for (int column = 0; column < resolution; column++)
                {
                    float worldX = (column + 0.5f) / resolution * layout.Width;
                    // Valeur des cases interpolée entre leurs centres, puis bord net mais irrégulier.
                    float value = SamplePathMask(layout, worldX - 0.5f, worldZ - 0.5f);
                    value += (Mathf.PerlinNoise(worldX * 1.3f, worldZ * 1.3f) - 0.5f) * 0.3f;
                    float path = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.6f, value));
                    weights[row, column, 0] = 1f - path;
                    weights[row, column, 1] = path;
                }
            }
            data.SetAlphamaps(0, 0, weights);
        }

        private static bool HasAnyPath(MapLayout layout)
        {
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    if (layout.GetGround(x, z) != GroundCover.Natural)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Interpolation bilinéaire du masque des chemins (1 au centre d'une case de chemin, 0 ailleurs).</summary>
        private static float SamplePathMask(MapLayout layout, float cellX, float cellZ)
        {
            int x0 = Mathf.FloorToInt(cellX);
            int z0 = Mathf.FloorToInt(cellZ);
            float tx = cellX - x0;
            float tz = cellZ - z0;
            float bottom = Mathf.Lerp(PathValue(layout, x0, z0), PathValue(layout, x0 + 1, z0), tx);
            float top = Mathf.Lerp(PathValue(layout, x0, z0 + 1), PathValue(layout, x0 + 1, z0 + 1), tx);
            return Mathf.Lerp(bottom, top, tz);
        }

        private static float PathValue(MapLayout layout, int x, int z) => layout.GetGround(x, z) != GroundCover.Natural ? 1f : 0f;

        private static void CreateRamp(MapLayout layout, int x, int z, RampDirection direction, Transform parent, int groundLayer,
            MapEnvironmentData environment)
        {
            Mesh mesh = environment != null ? environment.RampMesh : null;
            if (mesh == null)
            {
                Debug.LogWarning($"[MapWorldBuilder] Pas de maillage de rampe dans l'environnement : rampe ({x}, {z}) absente.");
                return;
            }
            var ramp = new GameObject($"Ramp_{x}_{z}") { layer = groundLayer };
            ramp.transform.SetParent(parent, false);
            ramp.transform.SetPositionAndRotation(CellCenter(layout, x, z), Quaternion.Euler(0f, RampYaw(direction), 0f));
            ramp.transform.localScale = new Vector3(1f, LevelHeight, 1f);
            ramp.AddComponent<MeshFilter>().sharedMesh = StructureMeshes.WithWorldUv(mesh, ramp.transform.localToWorldMatrix);
            ramp.AddComponent<MeshRenderer>().sharedMaterial = environment.RampMaterial;
            ramp.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>Rotation à appliquer au maillage de rampe (qui monte vers le nord) selon sa direction.</summary>
        private static float RampYaw(RampDirection direction)
        {
            switch (direction)
            {
                case RampDirection.East: return 90f;
                case RampDirection.South: return 180f;
                case RampDirection.West: return 270f;
                default: return 0f;
            }
        }

        // ------------------------------------------------------------------
        // Eau et lave (étape 40c)
        // ------------------------------------------------------------------

        /// <summary>Hauteur de la surface de l'eau et de la lave au-dessus du sol, en mètres (sous le voile du brouillard de guerre).</summary>
        public const float LiquidSurfaceHeight = 0.03f;
        private const float LiquidTextureSize = 4f;
        private const int MaxLavaLights = 8;
        private const int LavaLightSpacing = 6;

        /// <summary>
        /// Surfaces de l'eau et de la lave du plan (une par sorte), sur le calque liquidLayer : le scan de la grille y lit les cases
        /// infranchissables, la vue et les tirs les traversent. Les bords suivent les centres des cases (coins coupés en biais),
        /// pour des rives moins carrées. Des lumières orangées sont posées au-dessus de la lave.
        /// </summary>
        public static Transform BuildLiquids(MapLayout layout, MapEnvironmentData environment, int liquidLayer)
        {
            var root = new GameObject("Liquids").transform;
            if (layout == null)
            {
                return root;
            }
            Material water = environment != null ? environment.WaterMaterial : null;
            Material lava = environment != null ? environment.LavaMaterial : null;
            BuildLiquidSurface(layout, MapLayout.WaterSymbol, "Water", water, liquidLayer, root);
            if (BuildLiquidSurface(layout, MapLayout.LavaSymbol, "Lava", lava, liquidLayer, root) != null)
            {
                PlaceLavaLights(layout, environment != null ? environment.LavaLightColor : new Color(1f, 0.45f, 0.12f), root);
            }
            return root;
        }

        private static GameObject BuildLiquidSurface(MapLayout layout, char symbol, string objectName, Material material, int layer, Transform parent)
        {
            Mesh mesh = BuildLiquidMesh(layout, symbol, LiquidSurfaceHeight);
            if (mesh == null)
            {
                return null;
            }
            if (material == null)
            {
                Debug.LogWarning($"[MapWorldBuilder] Pas de matériau pour « {objectName} » dans l'environnement : surface grise.");
            }
            var surface = new GameObject(objectName) { layer = layer };
            surface.transform.SetParent(parent, false);
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            surface.AddComponent<MeshCollider>().sharedMesh = mesh;
            return surface;
        }

        /// <summary>
        /// Maillage plat de toutes les cases d'une sorte de liquide (null s'il n'y en a pas). Méthode des « carrés qui marchent » :
        /// chaque carré relie les centres de 4 cases voisines ; la surface couvre les centres des cases liquides et s'arrête
        /// à mi-chemin des autres. Le centre d'une case liquide est donc toujours couvert, celui d'une case sèche jamais.
        /// </summary>
        public static Mesh BuildLiquidMesh(MapLayout layout, char symbol, float height)
        {
            if (!HasAnyObject(layout, symbol))
            {
                return null;
            }
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var polygon = new List<Vector2>(8);
            for (int j = -1; j < layout.Depth; j++)
            {
                for (int i = -1; i < layout.Width; i++)
                {
                    // Coins du carré : centres des cases (i, j), (i+1, j), (i+1, j+1), (i, j+1). Hors de la carte : la case du bord.
                    bool bottomLeft = IsObjectClamped(layout, i, j, symbol);
                    bool bottomRight = IsObjectClamped(layout, i + 1, j, symbol);
                    bool topRight = IsObjectClamped(layout, i + 1, j + 1, symbol);
                    bool topLeft = IsObjectClamped(layout, i, j + 1, symbol);
                    if (!bottomLeft && !bottomRight && !topRight && !topLeft)
                    {
                        continue;
                    }
                    float left = i + 0.5f, right = i + 1.5f, bottom = j + 0.5f, top = j + 1.5f;
                    float middleX = i + 1f, middleZ = j + 1f;
                    polygon.Clear();
                    // Tour du carré dans le sens inverse des aiguilles d'une montre (vu du dessus) : coins couverts et milieux des côtés
                    // où la surface s'arrête. Le polygone obtenu est toujours convexe.
                    AddCorner(polygon, bottomLeft, left, bottom);
                    AddCrossing(polygon, bottomLeft, bottomRight, middleX, bottom);
                    AddCorner(polygon, bottomRight, right, bottom);
                    AddCrossing(polygon, bottomRight, topRight, right, middleZ);
                    AddCorner(polygon, topRight, right, top);
                    AddCrossing(polygon, topRight, topLeft, middleX, top);
                    AddCorner(polygon, topLeft, left, top);
                    AddCrossing(polygon, topLeft, bottomLeft, left, middleZ);
                    AddPolygon(polygon, layout.Width, layout.Depth, height, vertices, triangles);
                }
            }
            if (triangles.Count == 0)
            {
                return null;
            }

            var mesh = new Mesh { name = "Liquid_" + symbol };
            if (vertices.Count > 65000)
            {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }
            var uvs = new List<Vector2>(vertices.Count);
            var normals = new List<Vector3>(vertices.Count);
            foreach (Vector3 vertex in vertices)
            {
                uvs.Add(new Vector2(vertex.x, vertex.z) / LiquidTextureSize);
                normals.Add(Vector3.up);
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void AddCorner(List<Vector2> polygon, bool covered, float x, float z)
        {
            if (covered)
            {
                polygon.Add(new Vector2(x, z));
            }
        }

        private static void AddCrossing(List<Vector2> polygon, bool from, bool to, float x, float z)
        {
            if (from != to)
            {
                polygon.Add(new Vector2(x, z));
            }
        }

        /// <summary>Ajoute un polygone convexe (ramené dans les limites de la carte) en éventail de triangles tournés vers le haut.</summary>
        private static void AddPolygon(List<Vector2> polygon, int width, int depth, float height, List<Vector3> vertices, List<int> triangles)
        {
            if (polygon.Count < 3)
            {
                return;
            }
            int first = vertices.Count;
            foreach (Vector2 point in polygon)
            {
                vertices.Add(new Vector3(Mathf.Clamp(point.x, 0f, width), height, Mathf.Clamp(point.y, 0f, depth)));
            }
            for (int k = 1; k < polygon.Count - 1; k++)
            {
                Vector3 a = vertices[first], b = vertices[first + k], c = vertices[first + k + 1];
                // Triangle aplati par les limites de la carte : inutile.
                if (Mathf.Abs((b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x)) < 0.0001f)
                {
                    continue;
                }
                // Sens des aiguilles d'une montre vu du dessus : face visible vers le haut (convention de Unity).
                triangles.Add(first);
                triangles.Add(first + k + 1);
                triangles.Add(first + k);
            }
        }

        private static bool IsObjectClamped(MapLayout layout, int x, int z, char symbol)
        {
            x = Mathf.Clamp(x, 0, layout.Width - 1);
            z = Mathf.Clamp(z, 0, layout.Depth - 1);
            return layout.GetObject(x, z) == symbol;
        }

        private static bool HasAnyObject(MapLayout layout, char symbol)
        {
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    if (layout.GetObject(x, z) == symbol)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Lumières orangées au-dessus de la lave, espacées (8 au plus) : la lave éclaire ses abords, surtout la nuit.</summary>
        private static void PlaceLavaLights(MapLayout layout, Color color, Transform parent)
        {
            var placed = new List<Vector2Int>();
            for (int z = 0; z < layout.Depth && placed.Count < MaxLavaLights; z++)
            {
                for (int x = 0; x < layout.Width && placed.Count < MaxLavaLights; x++)
                {
                    if (layout.GetObject(x, z) != MapLayout.LavaSymbol || IsNearAny(placed, x, z, LavaLightSpacing))
                    {
                        continue;
                    }
                    placed.Add(new Vector2Int(x, z));
                    var lightObject = new GameObject($"LavaLight_{x}_{z}");
                    lightObject.transform.SetParent(parent, false);
                    lightObject.transform.position = new Vector3(x + 0.5f, 1f, z + 0.5f);
                    var lavaLight = lightObject.AddComponent<Light>();
                    lavaLight.type = LightType.Point;
                    lavaLight.color = color;
                    lavaLight.range = 6f;
                    lavaLight.intensity = 2f;
                    lavaLight.shadows = LightShadows.None;
                }
            }
        }

        private static bool IsNearAny(List<Vector2Int> cells, int x, int z, int distance)
        {
            foreach (Vector2Int cell in cells)
            {
                if (Mathf.Abs(cell.x - x) < distance && Mathf.Abs(cell.y - z) < distance)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Largeur permise à un obstacle depuis le centre de sa case : au-delà, la grille le détecterait dans la case voisine.</summary>
        private const float MaxObstacleHalfWidth = 0.57f;
        /// <summary>Inclinaison maximale (degrés) d'un obstacle large par rapport à la grille.</summary>
        private const float MaxWideObstacleTilt = 15f;

        /// <summary>Arbres et rochers du plan, au centre de leur case, tournés au hasard (toujours de la même façon pour une graine).</summary>
        public static Transform PlaceObstacles(MapLayout layout, MapEnvironmentData environment, int seed)
        {
            var parent = new GameObject("Obstacles").transform;
            if (environment == null)
            {
                return parent;
            }
            var random = new MapRandom(unchecked(seed * 17 + 1234));
            int trees = 0, rocks = 0;
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    char symbol = layout.GetObject(x, z);
                    GameObject prefab;
                    string name;
                    int maxYaw;
                    if (symbol == MapLayout.TreeSymbol)
                    {
                        prefab = Pick(environment.TreePrefabs, random);
                        name = "Tree_" + (++trees).ToString("000");
                        maxYaw = 180;
                    }
                    else if (symbol == MapLayout.RockSymbol)
                    {
                        prefab = Pick(environment.RockPrefabs, random);
                        name = "Rock_" + (++rocks).ToString("000");
                        maxYaw = 15; // petite rotation : le rocher reste dans sa case
                    }
                    else
                    {
                        continue;
                    }
                    if (prefab == null)
                    {
                        continue;
                    }
                    float yaw = random.Next(-maxYaw, maxYaw + 1);
                    GameObject instance = Object.Instantiate(prefab, CellCenter(layout, x, z), Quaternion.Euler(0f, yaw, 0f), parent);
                    instance.name = name;
                    KeepInsideCell(instance.transform, yaw);
                }
            }
            return parent;
        }

        /// <summary>
        /// Un objet carré et large (piton rocheux) tourné en diagonale déborderait sur les cases voisines, que la grille croirait bloquées :
        /// il est ramené près du quart de tour le plus proche. Les objets fins (troncs) gardent leur rotation.
        /// </summary>
        private static void KeepInsideCell(Transform obstacle, float yaw)
        {
            if (GetHalfWidth(obstacle) <= MaxObstacleHalfWidth)
            {
                return;
            }
            float quarterTurn = Mathf.Round(yaw / 90f) * 90f;
            obstacle.rotation = Quaternion.Euler(0f, quarterTurn + (yaw - quarterTurn) * MaxWideObstacleTilt / 45f, 0f);
        }

        /// <summary>Plus grande distance, le long des axes de la grille, entre le centre de l'objet et le bord de ses colliders en boîte.</summary>
        private static float GetHalfWidth(Transform obstacle)
        {
            float halfWidth = 0f;
            foreach (BoxCollider box in obstacle.GetComponentsInChildren<BoxCollider>())
            {
                for (int corner = 0; corner < 4; corner++)
                {
                    var side = new Vector3((corner & 1) == 0 ? -0.5f : 0.5f, 0f, (corner & 2) == 0 ? -0.5f : 0.5f);
                    Vector3 offset = box.transform.TransformPoint(box.center + Vector3.Scale(box.size, side)) - obstacle.position;
                    halfWidth = Mathf.Max(halfWidth, Mathf.Abs(offset.x), Mathf.Abs(offset.z));
                }
            }
            return halfWidth;
        }

        private static GameObject Pick(GameObject[] prefabs, MapRandom random)
        {
            if (prefabs == null || prefabs.Length == 0)
            {
                return null;
            }
            return prefabs[random.Next(0, prefabs.Length)];
        }

        /// <summary>
        /// Porte des étoiles au centre de sa rangée, tournée vers la zone d'arrivée, et DHD tourné vers la porte.
        /// Retourne la porte (null si la carte n'en a pas).
        /// </summary>
        public static GameObject PlaceGate(MapLayout layout, GameObject stargatePrefab, GameObject dialDevicePrefab)
        {
            if (!layout.HasGate || stargatePrefab == null)
            {
                return null;
            }
            Vector3 gatePosition = CellCenter(layout, layout.GateCell.x, layout.GateCell.y);
            GameObject gate = Object.Instantiate(stargatePrefab, gatePosition, Quaternion.Euler(0f, FacingYaw(layout.GateFacing), 0f));
            gate.name = "Stargate";

            if (layout.HasDialDevice && dialDevicePrefab != null)
            {
                Vector3 position = CellCenter(layout, layout.DialDeviceCell.x, layout.DialDeviceCell.y);
                Vector3 towardGate = gatePosition - position;
                towardGate.y = 0f;
                Quaternion rotation = towardGate.sqrMagnitude > 0.01f ? Quaternion.LookRotation(towardGate) : Quaternion.identity;
                GameObject dial = Object.Instantiate(dialDevicePrefab, position, rotation);
                dial.name = "DialDevice";
            }
            return gate;
        }
    }
}
