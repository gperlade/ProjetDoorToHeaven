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

        private static Mesh cubeMesh;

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
            for (int z = 0; z < layout.Depth; z++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    int level = layout.GetLevel(x, z);
                    RampDirection ramp = layout.GetRamp(x, z);
                    if (level > 0)
                    {
                        bool withTop = ramp == RampDirection.None && !HasBuildingFloor(layout, kit, x, z);
                        bool pathTop = withTop && kit != null && kit.PathTop != null && layout.IsPath(x, z);
                        CreateBlockColumn(layout, x, z, level, withTop && !pathTop, relief, groundLayer, environment);
                        if (pathTop)
                        {
                            CreatePathTop(relief, groundLayer, x, z, level * LevelHeight, kit.PathTop);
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
            MapEnvironmentData environment)
        {
            float height = level * LevelHeight;
            Vector3 center = new Vector3(x + 0.5f, 0f, z + 0.5f);

            GameObject column = CreateCube($"Block_{x}_{z}", parent, groundLayer, environment != null ? environment.CliffMaterial : null);
            column.transform.position = center + new Vector3(0f, height / 2f, 0f);
            column.transform.localScale = new Vector3(1f, height, 1f);
            column.AddComponent<BoxCollider>();

            if (!withTop)
            {
                return;
            }
            float thickness = GroundOverlay.DecorationThickness;
            GameObject top = CreateCube("Top", column.transform, groundLayer, environment != null ? environment.TopMaterial : null);
            top.transform.position = center + new Vector3(0f, height + thickness / 2f, 0f);
            top.transform.localScale = new Vector3(1f, thickness / height, 1f);
        }

        /// <summary>Vrai si un bâtiment pose son propre sol sur cette case (l'herbe du bloc passerait au travers).</summary>
        private static bool HasBuildingFloor(MapLayout layout, StructureKitData kit, int x, int z)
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
            StructureKitData.StyleMaterials materials = kit.GetStyle(layout.Structures[index].Style);
            return materials != null && materials.floor != null;
        }

        /// <summary>Dessus en terre battue d'un bloc traversé par un chemin (texture continue d'une case à l'autre).</summary>
        private static void CreatePathTop(Transform parent, int groundLayer, int x, int z, float height, Material material)
        {
            float thickness = GroundOverlay.DecorationThickness;
            var top = new GameObject($"PathTop_{x}_{z}") { layer = groundLayer };
            top.transform.SetParent(parent, false);
            top.transform.position = new Vector3(x + 0.5f, height + thickness / 2f, z + 0.5f);
            top.AddComponent<MeshFilter>().sharedMesh = StructureMeshes.Box(new Vector3(1f, thickness, 1f), Vector3.zero, top.transform.localToWorldMatrix);
            top.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>
        /// Peint les chemins du plan sur le terrain (étape 40b) : seconde couche de texture (terre battue du kit),
        /// bords adoucis et un peu irréguliers. Sans chemin ou sans kit, le terrain garde sa seule couche.
        /// </summary>
        public static void PaintPaths(Terrain terrain, MapLayout layout, MapEnvironmentData environment, StructureKitData kit)
        {
            if (terrain == null || layout == null || kit == null || kit.PathLayer == null || environment == null || environment.GroundLayer == null
                || !HasAnyPath(layout))
            {
                return;
            }

            TerrainData data = terrain.terrainData;
            data.terrainLayers = new[] { environment.GroundLayer, kit.PathLayer };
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
                    if (layout.IsPath(x, z))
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

        private static float PathValue(MapLayout layout, int x, int z) => layout.IsPath(x, z) ? 1f : 0f;

        private static GameObject CreateCube(string name, Transform parent, int layer, Material material)
        {
            if (cubeMesh == null)
            {
                cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            }
            var cube = new GameObject(name) { layer = layer };
            cube.transform.SetParent(parent, false);
            cube.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
            cube.AddComponent<MeshRenderer>().sharedMaterial = material;
            return cube;
        }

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
            ramp.AddComponent<MeshFilter>().sharedMesh = mesh;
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
                }
            }
            return parent;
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
