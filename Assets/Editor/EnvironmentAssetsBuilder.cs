using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Étape 40c : fichiers des environnements désert et neige (Assets/Data/Maps/Environment_Desert.asset, Environment_Snow.asset),
    /// créés par la construction de la scène de mission, et l'eau, la lave et le ciel communs aux trois environnements.
    /// Formes simples en attendant de vrais modèles : cactus et pitons rocheux, pins, rochers teintés.
    /// Sols de couleur unie en attendant de vraies textures (suite prévue au plan de développement).
    /// Un fichier existant est gardé tel quel (ses réglages ont peut-être été retouchés à la main dans l'Inspector).
    /// </summary>
    internal static class EnvironmentAssetsBuilder
    {
        private const string LogPrefix = "[EnvironmentAssetsBuilder] ";
        private const string MapsDataFolder = "Assets/Data/Maps";
        private const string DesertPath = MapsDataFolder + "/Environment_Desert.asset";
        private const string SnowPath = MapsDataFolder + "/Environment_Snow.asset";
        private const string BasePath = MapsDataFolder + "/Environment_Base.asset";
        private const string ShipPath = MapsDataFolder + "/Environment_Ship.asset";
        private const string ArtFolder = "Assets/Art/Environments";
        private const string DesertArtFolder = ArtFolder + "/Desert";
        private const string SnowArtFolder = ArtFolder + "/Snow";
        private const string BaseArtFolder = ArtFolder + "/Base";
        private const string LiquidsArtFolder = ArtFolder + "/Liquids";
        private const string MaterialsFolder = "Assets/Materials/Environments";
        private const string PrefabsFolder = "Assets/Prefabs/Environment";
        private static readonly Color LavaLight = new Color(1f, 0.45f, 0.12f);

        /// <summary>Les environnements, forêt d'abord (elle sert aussi à la carte de test), et le modèle du ciel.</summary>
        internal sealed class Result
        {
            public MapEnvironmentData[] Environments;
            public Material Sky;
        }

        /// <summary>
        /// Crée ce qui manque : environnements du désert et de la neige, eau, lave, ciel. La forêt existante reçoit son eau et sa lave
        /// si elle ne les a pas encore (le reste de ses réglages est gardé).
        /// </summary>
        internal static Result Build(MapEnvironmentData forest, StructureKitData kit, int obstacleLayer)
        {
            CombatTestSceneBuilder.EnsureFolder(MapsDataFolder);
            CombatTestSceneBuilder.EnsureFolder(DesertArtFolder);
            CombatTestSceneBuilder.EnsureFolder(SnowArtFolder);
            CombatTestSceneBuilder.EnsureFolder(BaseArtFolder);
            CombatTestSceneBuilder.EnsureFolder(LiquidsArtFolder);
            CombatTestSceneBuilder.EnsureFolder(MaterialsFolder);
            CombatTestSceneBuilder.EnsureFolder(PrefabsFolder);

            Material lava = GetOrCreateLava();
            Material sky = GetOrCreateSkyTemplate();
            if (forest != null && forest.WaterMaterial == null)
            {
                forest.ConfigureLiquids(GetOrCreateWater("M_Water_Forest", new Color(0.10f, 0.19f, 0.20f)), lava, LavaLight);
                EditorUtility.SetDirty(forest);
                Debug.Log(LogPrefix + "Eau et lave ajoutées à l'environnement de la forêt.");
            }
            Mesh rampMesh = forest != null ? forest.RampMesh : null;
            Material terrainMaterial = forest != null ? forest.TerrainMaterial : null;

            MapEnvironmentData desert = GetOrCreateDesert(kit, obstacleLayer, rampMesh, terrainMaterial, lava);
            MapEnvironmentData snow = GetOrCreateSnow(kit, obstacleLayer, rampMesh, terrainMaterial, lava);
            MapEnvironmentData insideBase = GetOrCreateBase(rampMesh, terrainMaterial);
            LinkShip(insideBase);
            AssetDatabase.SaveAssets();
            return new Result { Environments = new[] { forest, desert, snow, insideBase }, Sky = sky };
        }

        // ------------------------------------------------------------------
        // Désert
        // ------------------------------------------------------------------

        private static MapEnvironmentData GetOrCreateDesert(StructureKitData kit, int obstacleLayer, Mesh rampMesh, Material terrainMaterial,
            Material lava)
        {
            var environment = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>(DesertPath);
            if (environment != null)
            {
                return environment;
            }

            var sand = new Color(0.76f, 0.61f, 0.42f);
            TerrainLayer ground = GetOrCreateGroundLayer(DesertArtFolder + "/TL_DesertGround.terrainlayer", DesertArtFolder + "/T_DesertGround.asset",
                sand);
            Material cliff = GetOrCreateLit("M_Desert_Cliff", new Color(0.60f, 0.43f, 0.29f), 0.08f);
            Material top = GetOrCreateLit("M_Desert_Top", sand, 0f);
            Material ramp = GetOrCreateLit("M_Desert_Ramp", new Color(0.70f, 0.55f, 0.37f), 0f);
            Material cactusMaterial = GetOrCreateLit("M_Desert_Cactus", new Color(0.28f, 0.40f, 0.20f), 0.25f);
            Material pillarMaterial = GetOrCreateLit("M_Desert_RockPillar", new Color(0.62f, 0.45f, 0.30f), 0.08f);
            Material rockMaterial = GetOrCreateLit("M_Desert_Rock", new Color(0.58f, 0.46f, 0.33f), 0.08f);

            GameObject[] trees = { GetOrCreateCactus(obstacleLayer, cactusMaterial), GetOrCreateRockPillar(obstacleLayer, pillarMaterial) };
            GameObject[] rocks =
            {
                GetOrCreateRock("DesertRock_A", obstacleLayer, rockMaterial, null, false),
                GetOrCreateRock("DesertRock_B", obstacleLayer, rockMaterial, null, true)
            };

            environment = ScriptableObject.CreateInstance<MapEnvironmentData>();
            environment.Configure(EnvironmentChoice.Desert, "Désert", ground, terrainMaterial, cliff, top, ramp, rampMesh, trees, rocks);
            // Dunes basses (un seul niveau), quelques cactus et pitons rocheux, beaucoup de rochers.
            environment.ConfigureGeneration(0.18f, 0.15f, 1, 9f, 0.035f, 0.3f, 7f, 0.06f);
            environment.ConfigureLiquids(GetOrCreateWater("M_Water_Desert", new Color(0.11f, 0.27f, 0.30f)), lava, LavaLight);
            environment.ConfigureLighting(MapLightingPreset.CreateDefault(EnvironmentChoice.Desert, TimeOfDay.Day),
                MapLightingPreset.CreateDefault(EnvironmentChoice.Desert, TimeOfDay.Dusk),
                MapLightingPreset.CreateDefault(EnvironmentChoice.Desert, TimeOfDay.Night));

            // Temples et camps jaffas plus fréquents, avant-poste terrien rare ; village en terre crue ; tentes couleur sable.
            StructureKitData.StyleMaterials adobe = Style(kit, StructureStyle.Adobe);
            StructureKitData.StyleMaterials sandbags = Style(kit, StructureStyle.Sandbags);
            Material tent = GetOrCreateTinted("M_Desert_Tent", adobe != null ? adobe.wall : null, new Color(0.90f, 0.78f, 0.58f));
            var overrides = new[]
            {
                new StructureKitData.StyleMaterials { style = StructureStyle.Canvas, wall = tent, roof = tent },
                new StructureKitData.StyleMaterials
                {
                    style = StructureStyle.Adobe,
                    wall = GetOrCreateTinted("M_Desert_Adobe", adobe != null ? adobe.wall : null, new Color(0.90f, 0.71f, 0.52f)),
                    roof = GetOrCreateTinted("M_Desert_AdobeRoof", adobe != null ? adobe.roof : null, new Color(0.78f, 0.62f, 0.45f))
                },
                new StructureKitData.StyleMaterials
                {
                    style = StructureStyle.Sandbags,
                    wall = GetOrCreateTinted("M_Desert_Sandbag", sandbags != null ? sandbags.wall : null, new Color(0.86f, 0.73f, 0.53f))
                }
            };
            environment.ConfigureSites(new[] { 2, 3, 3, 3, 1 }, 0.25f, 0.75f, 0f, overrides,
                GetOrCreateTintedPathLayer(DesertArtFolder + "/TL_DesertPath.terrainlayer", kit != null ? kit.PathLayer : null,
                    new Color(1.1f, 0.95f, 0.75f)),
                GetOrCreateTinted("M_Desert_Path", kit != null ? kit.PathTop : null, new Color(1f, 0.88f, 0.70f)));

            AssetDatabase.CreateAsset(environment, DesertPath);
            Debug.Log(LogPrefix + "Environnement créé : " + DesertPath);
            return environment;
        }

        // ------------------------------------------------------------------
        // Neige
        // ------------------------------------------------------------------

        private static MapEnvironmentData GetOrCreateSnow(StructureKitData kit, int obstacleLayer, Mesh rampMesh, Material terrainMaterial,
            Material lava)
        {
            var environment = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>(SnowPath);
            if (environment != null)
            {
                return environment;
            }

            var snowColor = new Color(0.84f, 0.87f, 0.91f);
            TerrainLayer ground = GetOrCreateGroundLayer(SnowArtFolder + "/TL_SnowGround.terrainlayer", SnowArtFolder + "/T_SnowGround.asset",
                snowColor);
            Material cliff = GetOrCreateLit("M_Snow_Cliff", new Color(0.36f, 0.37f, 0.40f), 0.1f);
            Material top = GetOrCreateLit("M_Snow_Top", snowColor, 0.05f);
            Material ramp = GetOrCreateLit("M_Snow_Ramp", new Color(0.78f, 0.80f, 0.85f), 0.05f);
            Material trunkMaterial = GetOrCreateLit("M_Snow_PineTrunk", new Color(0.26f, 0.18f, 0.12f), 0.05f);
            Material needlesMaterial = GetOrCreateLit("M_Snow_PineNeedles", new Color(0.09f, 0.20f, 0.13f), 0.1f);
            Material snowCapMaterial = GetOrCreateLit("M_Snow_Cap", new Color(0.90f, 0.92f, 0.96f), 0.15f);
            Material rockMaterial = GetOrCreateLit("M_Snow_Rock", new Color(0.44f, 0.45f, 0.49f), 0.1f);
            Mesh cone = GetOrCreateConeMesh();

            GameObject[] trees =
            {
                GetOrCreatePine("Pine_A", obstacleLayer, cone, trunkMaterial, needlesMaterial, snowCapMaterial, 1f),
                GetOrCreatePine("Pine_B", obstacleLayer, cone, trunkMaterial, needlesMaterial, snowCapMaterial, 1.25f)
            };
            GameObject[] rocks =
            {
                GetOrCreateRock("SnowRock_A", obstacleLayer, rockMaterial, snowCapMaterial, false),
                GetOrCreateRock("SnowRock_B", obstacleLayer, rockMaterial, snowCapMaterial, true)
            };

            environment = ScriptableObject.CreateInstance<MapEnvironmentData>();
            environment.Configure(EnvironmentChoice.Snow, "Neige", ground, terrainMaterial, cliff, top, ramp, rampMesh, trees, rocks);
            // Collines douces (larges), pins clairsemés, rochers.
            environment.ConfigureGeneration(0.26f, 0.2f, 2, 14f, 0.05f, 0.5f, 10f, 0.04f);
            environment.ConfigureLiquids(GetOrCreateWater("M_Water_Snow", new Color(0.07f, 0.13f, 0.19f)), lava, LavaLight);
            environment.ConfigureLighting(MapLightingPreset.CreateDefault(EnvironmentChoice.Snow, TimeOfDay.Day),
                MapLightingPreset.CreateDefault(EnvironmentChoice.Snow, TimeOfDay.Dusk),
                MapLightingPreset.CreateDefault(EnvironmentChoice.Snow, TimeOfDay.Night));

            // Avant-poste terrien plus fréquent, temple intact rare ; maisons de bois sombre au toit enneigé ; tentes gris clair.
            StructureKitData.StyleMaterials adobe = Style(kit, StructureStyle.Adobe);
            StructureKitData.StyleMaterials wood = Style(kit, StructureStyle.Wood);
            StructureKitData.StyleMaterials sandbags = Style(kit, StructureStyle.Sandbags);
            Material tent = GetOrCreateTinted("M_Snow_Tent", adobe != null ? adobe.wall : null, new Color(0.80f, 0.81f, 0.82f));
            Material darkWood = GetOrCreateTinted("M_Snow_Wood", wood != null ? wood.wall : null, new Color(0.50f, 0.44f, 0.38f));
            Material darkerWood = GetOrCreateTinted("M_Snow_WoodDark", wood != null ? wood.floor : null, new Color(0.42f, 0.36f, 0.31f));
            var overrides = new[]
            {
                new StructureKitData.StyleMaterials { style = StructureStyle.Canvas, wall = tent, roof = tent },
                new StructureKitData.StyleMaterials
                {
                    style = StructureStyle.Wood,
                    wall = darkWood,
                    floor = darkerWood,
                    roof = top, // toit enneigé : la neige des hauteurs
                    trim = darkerWood
                },
                new StructureKitData.StyleMaterials
                {
                    style = StructureStyle.Sandbags,
                    wall = GetOrCreateTinted("M_Snow_Sandbag", sandbags != null ? sandbags.wall : null, new Color(0.66f, 0.66f, 0.62f))
                }
            };
            environment.ConfigureSites(new[] { 2, 2, 1, 2, 3 }, 0.3f, 0f, 0.7f, overrides,
                GetOrCreateTintedPathLayer(SnowArtFolder + "/TL_SnowPath.terrainlayer", kit != null ? kit.PathLayer : null,
                    new Color(1.2f, 1.2f, 1.3f)),
                GetOrCreateTinted("M_Snow_Path", kit != null ? kit.PathTop : null, new Color(1.15f, 1.15f, 1.25f)));

            AssetDatabase.CreateAsset(environment, SnowPath);
            Debug.Log(LogPrefix + "Environnement créé : " + SnowPath);
            return environment;
        }

        // ------------------------------------------------------------------
        // Intérieur de la base (étape 56)
        // ------------------------------------------------------------------

        internal static Material GetOrCreateBaseWall() => GetOrCreateLit("M_Base_Wall", new Color(0.52f, 0.55f, 0.57f), 0.2f);

        internal static Material GetOrCreateBaseTrim() => GetOrCreateLit("M_Base_Trim", new Color(0.24f, 0.29f, 0.36f), 0.35f);

        /// <summary>L'intérieur de la base : murs et sols de béton, roche sombre autour. Ni relief, ni arbre, ni eau : le plan vient de BaseMapPlanner.</summary>
        private static MapEnvironmentData GetOrCreateBase(Mesh rampMesh, Material terrainMaterial)
        {
            var environment = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>(BasePath);
            if (environment != null)
            {
                return environment;
            }

            var rock = new Color(0.12f, 0.12f, 0.13f);
            TerrainLayer ground = GetOrCreateGroundLayer(BaseArtFolder + "/TL_BaseRock.terrainlayer", BaseArtFolder + "/T_BaseRock.asset", rock);
            Material cliff = GetOrCreateLit("M_Base_Rock", rock, 0.05f);
            Material wall = GetOrCreateBaseWall();
            Material floor = GetOrCreateLit("M_Base_Floor", new Color(0.33f, 0.34f, 0.36f), 0.3f);
            Material trim = GetOrCreateBaseTrim();

            environment = ScriptableObject.CreateInstance<MapEnvironmentData>();
            environment.Configure(EnvironmentChoice.Base, "Base", ground, terrainMaterial, cliff, cliff, cliff, rampMesh, null, null);
            environment.ConfigureGeneration(0f, 0f, 0, 10f, 0f, 0f, 10f, 0f);
            MapLightingPreset lighting = MapLightingPreset.CreateDefault(EnvironmentChoice.Base, TimeOfDay.Day);
            environment.ConfigureLighting(lighting, lighting, lighting);
            environment.ConfigureSites(null, 0f, 0f, 0f, new[]
            {
                new StructureKitData.StyleMaterials { style = StructureStyle.Metal, wall = wall, floor = floor, roof = wall, trim = trim }
            }, null, null);

            AssetDatabase.CreateAsset(environment, BasePath);
            Debug.Log(LogPrefix + "Environnement créé : " + BasePath);
            return environment;
        }

        /// <summary>
        /// L'intérieur d'un vaisseau goa'uld (étape 84) : mêmes abords sombres que la base, murs du temple, lumière chaude. Il est trouvé par
        /// l'environnement de la base : la scène de mission n'a pas besoin d'être reconstruite.
        /// </summary>
        private static void LinkShip(MapEnvironmentData insideBase)
        {
            var ship = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>(ShipPath);
            if (ship == null)
            {
                ship = ScriptableObject.CreateInstance<MapEnvironmentData>();
                ship.Configure(EnvironmentChoice.Ship, "Vaisseau goa'uld", insideBase.GroundLayer, insideBase.TerrainMaterial, insideBase.CliffMaterial,
                    insideBase.TopMaterial, insideBase.RampMaterial, insideBase.RampMesh, null, null);
                ship.ConfigureGeneration(0f, 0f, 0, 10f, 0f, 0f, 10f, 0f);
                MapLightingPreset lighting = MapLightingPreset.CreateDefault(EnvironmentChoice.Ship, TimeOfDay.Day);
                ship.ConfigureLighting(lighting, lighting, lighting);
                ship.ConfigureSites(null, 0f, 0f, 0f, null, null, null);
                AssetDatabase.CreateAsset(ship, ShipPath);
                Debug.Log(LogPrefix + "Environnement créé : " + ShipPath);
            }
            if (insideBase.LinkedEnvironments.Count == 0)
            {
                insideBase.ConfigureLinks(ship);
                EditorUtility.SetDirty(insideBase);
            }
        }

        private static StructureKitData.StyleMaterials Style(StructureKitData kit, StructureStyle style)
        {
            return kit != null ? kit.GetStyle(style) : null;
        }

        // ------------------------------------------------------------------
        // Eau, lave, ciel
        // ------------------------------------------------------------------

        /// <summary>Eau profonde : couleur sombre légèrement variée, très lisse (elle reflète le ciel).</summary>
        private static Material GetOrCreateWater(string name, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }
            Texture2D texture = GetOrCreateNoiseTexture($"{LiquidsArtFolder}/T_{name.Substring(2)}.asset", 64, 211, (value, _) =>
                Color.Lerp(color * 0.9f, color * 1.12f, value));
            material = new Material(CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Lit"));
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.9f);
            material.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Lave : croûte sombre et coulées incandescentes (la couleur vive rayonne grâce au post-traitement).</summary>
        private static Material GetOrCreateLava()
        {
            string path = $"{MaterialsFolder}/M_Lava.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }
            var crust = new Color(0.09f, 0.07f, 0.06f);
            var molten = new Color(1f, 0.42f, 0.08f);
            Texture2D albedo = GetOrCreateNoiseTexture(LiquidsArtFolder + "/T_Lava.asset", 128, 307, (value, _) =>
                Color.Lerp(molten, crust, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.40f, 0.58f, value))));
            Texture2D glow = GetOrCreateNoiseTexture(LiquidsArtFolder + "/T_LavaGlow.asset", 128, 307, (value, _) =>
            {
                float heat = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.56f, value));
                return new Color(heat, heat * 0.55f, heat * 0.2f);
            });
            material = new Material(CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Lit"));
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_MainTex", albedo);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.3f);
            material.SetFloat("_Metallic", 0f);
            material.SetTexture("_EmissionMap", glow);
            material.SetColor("_EmissionColor", new Color(2.6f, 1.2f, 0.4f));
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Modèle du ciel (Skybox/Procedural), copié et teinté à chaque mission par MapLightingController.</summary>
        private static Material GetOrCreateSkyTemplate()
        {
            string path = $"{MaterialsFolder}/M_Sky_Mission.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }
            material = new Material(CombatTestSceneBuilder.FindShaderOrThrow("Skybox/Procedural"));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>
        /// Texture carrée qui se répète sans couture, tirée d'un bruit (valeur de 0 à 1 par point) : color donne la couleur d'un point.
        /// </summary>
        private static Texture2D GetOrCreateNoiseTexture(string path, int size, int seed, System.Func<float, Vector2, Color> color)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null)
            {
                return texture;
            }
            texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var uv = new Vector2((float)x / size, (float)y / size);
                    Color pixel = color(TileableNoise(uv.x, uv.y, seed), uv);
                    pixel.a = 1f;
                    pixels[y * size + x] = pixel;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true);
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        /// <summary>Bruit fractal qui se répète sur le carré 0-1 (quatre octaves), valeur de 0 à 1.</summary>
        private static float TileableNoise(float u, float v, int seed)
        {
            float sum = 0f, total = 0f, amplitude = 0.55f;
            int period = 4;
            for (int octave = 0; octave < 4; octave++)
            {
                sum += amplitude * PeriodicValueNoise(u * period, v * period, period, seed + octave * 17);
                total += amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }
            return sum / total;
        }

        private static float PeriodicValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float Lattice(int i, int j) => MapRandom.Hash01(((i % period) + period) % period, ((j % period) + period) % period, seed, 0);
            float bottom = Mathf.Lerp(Lattice(x0, y0), Lattice(x0 + 1, y0), tx);
            float top = Mathf.Lerp(Lattice(x0, y0 + 1), Lattice(x0 + 1, y0 + 1), tx);
            return Mathf.Lerp(bottom, top, ty);
        }

        // ------------------------------------------------------------------
        // Sols, matériaux
        // ------------------------------------------------------------------

        /// <summary>Couche de terrain de couleur unie (provisoire, comme celle de la forêt), mate.</summary>
        private static TerrainLayer GetOrCreateGroundLayer(string layerPath, string texturePath, Color color)
        {
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (layer != null)
            {
                return layer;
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                const int textureSize = 4;
                texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
                var pixels = new Color[textureSize * textureSize];
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = color;
                }
                texture.SetPixels(pixels);
                texture.Apply();
                AssetDatabase.CreateAsset(texture, texturePath);
            }
            layer = new TerrainLayer
            {
                diffuseTexture = texture,
                tileSize = new Vector2(2f, 2f),
                // Sol mat : par défaut Unity lit la brillance dans la transparence de l'image (1 sur une image opaque).
                smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly,
                smoothness = 0f
            };
            AssetDatabase.CreateAsset(layer, layerPath);
            return layer;
        }

        /// <summary>Couche des chemins : la texture de terre du kit, teintée comme le sol de l'environnement.</summary>
        private static TerrainLayer GetOrCreateTintedPathLayer(string path, TerrainLayer source, Color tint)
        {
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer != null || source == null)
            {
                return layer;
            }
            layer = new TerrainLayer
            {
                diffuseTexture = source.diffuseTexture,
                normalMapTexture = source.normalMapTexture,
                tileSize = source.tileSize,
                normalScale = source.normalScale,
                smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly,
                smoothness = source.smoothness,
                diffuseRemapMin = Vector4.zero,
                diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f)
            };
            AssetDatabase.CreateAsset(layer, path);
            return layer;
        }

        /// <summary>Matériau éclairé (URP Lit) de couleur unie, créé s'il n'existe pas.</summary>
        private static Material GetOrCreateLit(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }
            material = new Material(CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Copie teintée d'un matériau du kit (même texture) ; null si le kit n'a pas ce matériau.</summary>
        private static Material GetOrCreateTinted(string name, Material source, Color tint)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null || source == null)
            {
                return material;
            }
            material = new Material(source) { name = name };
            material.SetColor("_BaseColor", tint);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ------------------------------------------------------------------
        // Formes simples : cactus, pitons rocheux, pins, rochers
        // ------------------------------------------------------------------

        /// <summary>Cactus (couverture totale, comme un arbre) : tronc et deux bras.</summary>
        private static GameObject GetOrCreateCactus(int obstacleLayer, Material material)
        {
            string path = $"{PrefabsFolder}/Cactus.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }
            var root = new GameObject("Cactus");
            // Le tronc garde son collider : c'est lui que la grille détecte, et il arrête la vue.
            AddPrimitive(PrimitiveType.Cylinder, "Trunk", root.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.38f, 1.1f, 0.38f), Vector3.zero,
                material, true);
            AddPrimitive(PrimitiveType.Sphere, "Top", root.transform, new Vector3(0f, 2.2f, 0f), new Vector3(0.38f, 0.3f, 0.38f), Vector3.zero,
                material, false);
            AddPrimitive(PrimitiveType.Cylinder, "ArmRight", root.transform, new Vector3(0.3f, 1.15f, 0f), new Vector3(0.2f, 0.16f, 0.2f),
                new Vector3(0f, 0f, 90f), material, false);
            AddPrimitive(PrimitiveType.Cylinder, "ArmRightUp", root.transform, new Vector3(0.44f, 1.45f, 0f), new Vector3(0.2f, 0.34f, 0.2f),
                Vector3.zero, material, false);
            AddPrimitive(PrimitiveType.Cylinder, "ArmLeft", root.transform, new Vector3(-0.28f, 0.85f, 0f), new Vector3(0.18f, 0.14f, 0.18f),
                new Vector3(0f, 0f, 90f), material, false);
            AddPrimitive(PrimitiveType.Cylinder, "ArmLeftUp", root.transform, new Vector3(-0.4f, 1.1f, 0f), new Vector3(0.18f, 0.27f, 0.18f),
                Vector3.zero, material, false);
            root.AddComponent<CoverProvider>().Configure(CoverLevel.Full);
            return SavePrefab(root, path, obstacleLayer);
        }

        /// <summary>Piton rocheux (couverture totale, il résiste aux grenades) : trois blocs empilés, de plus en plus petits.</summary>
        private static GameObject GetOrCreateRockPillar(int obstacleLayer, Material material)
        {
            string path = $"{PrefabsFolder}/RockPillar.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }
            var root = new GameObject("RockPillar");
            AddPrimitive(PrimitiveType.Cube, "Base", root.transform, new Vector3(0f, 0.7f, 0f), new Vector3(0.9f, 1.4f, 0.82f), Vector3.zero,
                material, true);
            AddPrimitive(PrimitiveType.Cube, "Middle", root.transform, new Vector3(0.04f, 1.8f, -0.03f), new Vector3(0.7f, 0.85f, 0.64f),
                new Vector3(0f, 12f, 0f), material, true);
            AddPrimitive(PrimitiveType.Cube, "Top", root.transform, new Vector3(-0.02f, 2.4f, 0.02f), new Vector3(0.48f, 0.4f, 0.44f),
                new Vector3(0f, -9f, 0f), material, true);
            root.AddComponent<CoverProvider>().Configure(CoverLevel.Full);
            return SavePrefab(root, path, obstacleLayer);
        }

        /// <summary>Pin (couverture totale) : tronc et trois étages de cônes, avec une calotte de neige au sommet.</summary>
        private static GameObject GetOrCreatePine(string name, int obstacleLayer, Mesh cone, Material trunk, Material needles, Material snowCap,
            float scale)
        {
            string path = $"{PrefabsFolder}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }
            var root = new GameObject(name);
            AddPrimitive(PrimitiveType.Cylinder, "Trunk", root.transform, new Vector3(0f, 1.2f * scale, 0f), new Vector3(0.3f, 1.2f * scale, 0.3f),
                Vector3.zero, trunk, true);
            AddMesh("Tier1", root.transform, cone, new Vector3(0f, 0.8f * scale, 0f), new Vector3(1.9f, 1.6f * scale, 1.9f), needles);
            AddMesh("Tier2", root.transform, cone, new Vector3(0f, 1.7f * scale, 0f), new Vector3(1.5f, 1.4f * scale, 1.5f), needles);
            AddMesh("Tier3", root.transform, cone, new Vector3(0f, 2.5f * scale, 0f), new Vector3(1.05f, 1.2f * scale, 1.05f), needles);
            AddMesh("SnowCap", root.transform, cone, new Vector3(0f, 3.05f * scale, 0f), new Vector3(0.6f, 0.7f * scale, 0.6f), snowCap);
            root.AddComponent<CoverProvider>().Configure(CoverLevel.Full);
            return SavePrefab(root, path, obstacleLayer);
        }

        /// <summary>Rocher (couverture partielle, détruit par une grenade), avec une couche de neige dessus si snowCap est donné.</summary>
        private static GameObject GetOrCreateRock(string name, int obstacleLayer, Material material, Material snowCap, bool stacked)
        {
            string path = $"{PrefabsFolder}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }
            var root = new GameObject(name);
            float top;
            if (stacked)
            {
                AddPrimitive(PrimitiveType.Cube, "Body", root.transform, new Vector3(0f, 0.15f, 0f), new Vector3(0.88f, 0.42f, 0.8f),
                    new Vector3(0f, 8f, 0f), material, true);
                AddPrimitive(PrimitiveType.Cube, "Upper", root.transform, new Vector3(0.06f, 0.45f, -0.04f), new Vector3(0.55f, 0.26f, 0.5f),
                    new Vector3(0f, -14f, 0f), material, true);
                top = 0.58f;
            }
            else
            {
                AddPrimitive(PrimitiveType.Cube, "Body", root.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.85f, 0.55f, 0.75f), Vector3.zero,
                    material, true);
                top = 0.475f;
            }
            if (snowCap != null)
            {
                AddPrimitive(PrimitiveType.Cube, "Snow", root.transform, new Vector3(0f, top + 0.03f, 0f),
                    stacked ? new Vector3(0.5f, 0.06f, 0.45f) : new Vector3(0.8f, 0.06f, 0.7f), stacked ? new Vector3(0f, -14f, 0f) : Vector3.zero,
                    snowCap, false);
            }
            root.AddComponent<CoverProvider>().Configure(CoverLevel.Partial);
            root.AddComponent<DestructibleCover>();
            return SavePrefab(root, path, obstacleLayer);
        }

        /// <summary>Cône de 1 m de diamètre et 1 m de haut, base au sol (étages des pins), à facettes.</summary>
        private static Mesh GetOrCreateConeMesh()
        {
            string path = SnowArtFolder + "/Mesh_Cone.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
            {
                return mesh;
            }
            const int sides = 10;
            var vertices = new Vector3[sides * 6];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                int v = i * 6;
                // Flanc (sens des aiguilles d'une montre vu de l'extérieur) puis dessous.
                vertices[v] = Vector3.up;
                vertices[v + 1] = p1;
                vertices[v + 2] = p0;
                vertices[v + 3] = Vector3.zero;
                vertices[v + 4] = p0;
                vertices[v + 5] = p1;
                for (int k = 0; k < 6; k++)
                {
                    triangles[v + k] = v + k;
                }
            }
            mesh = new Mesh { name = "Mesh_Cone", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static GameObject AddPrimitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Vector3 euler,
            Material material, bool withCollider)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            if (!withCollider)
            {
                Object.DestroyImmediate(part.GetComponent<Collider>());
            }
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(euler);
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        private static void AddMesh(string name, Transform parent, Mesh mesh, Vector3 position, Vector3 scale, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static GameObject SavePrefab(GameObject root, string path, int layer)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = layer;
            }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            if (prefab == null)
            {
                throw new System.InvalidOperationException("Impossible de créer le prefab " + path);
            }
            return prefab;
        }
    }
}
