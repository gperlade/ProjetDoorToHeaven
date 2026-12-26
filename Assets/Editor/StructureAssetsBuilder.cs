using System;
using System.Collections.Generic;
using System.IO;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Fichiers des bâtiments des cartes générées (étape 40b), créés s'ils n'existent pas (un fichier existant est gardé tel quel) :
    /// réglages d'import des textures et modèles CC0 de Poly Haven (Assets/Art/Environments/Structures), matériaux de chaque style
    /// de mur, couche de terrain des chemins, prefabs des objets de décor (caisses, tonneaux, colonnes, obélisque, braseros, foyer)
    /// et kit de construction (Assets/Data/Maps/StructureKit.asset) lu par MissionMapBuilder.
    /// </summary>
    internal static class StructureAssetsBuilder
    {
        private const string LogPrefix = "[StructureAssetsBuilder] ";
        private const string ArtFolder = "Assets/Art/Environments/Structures";
        private const string TexturesFolder = ArtFolder + "/Textures";
        private const string ModelsFolder = ArtFolder + "/Models";
        private const string MeshesFolder = ArtFolder + "/Meshes";
        private const string MaterialsFolder = "Assets/Materials/Structures";
        private const string PrefabsFolder = "Assets/Prefabs/Structures";
        private const string KitPath = "Assets/Data/Maps/StructureKit.asset";
        private const string PathLayerPath = MaterialsFolder + "/TL_Path.terrainlayer";

        /// <summary>Matériaux du kit.</summary>
        private sealed class Palette
        {
            public Material StoneWall, Plaster, PlasterRoof, Wood, WoodDark, ClayFloor, Sandstone, TempleWall, Pavement;
            public Material Gold, Iron, GoauldMetal, CorrugatedIron, MetalPlate, Canvas, Bark, Sandbag, PathTop, Fire;
            public Material WoodenCrate, MilitaryCrate, FuelDrum, FirePit;
        }

        /// <summary>Kit de construction des sites ; créé (avec ses matériaux et prefabs) s'il n'existe pas.</summary>
        internal static StructureKitData GetOrCreateKit(int obstacleLayer)
        {
            var kit = AssetDatabase.LoadAssetAtPath<StructureKitData>(KitPath);
            if (kit != null)
            {
                AddBasePillar(kit, obstacleLayer);
                AddExplosives(kit, obstacleLayer);
                AddCacheChest(kit);
                AddIrisConsole(kit);
                return kit; // fichier existant : ses réglages (peut-être modifiés à la main) sont gardés
            }

            CombatTestSceneBuilder.EnsureFolder(MaterialsFolder);
            CombatTestSceneBuilder.EnsureFolder(PrefabsFolder);
            CombatTestSceneBuilder.EnsureFolder(MeshesFolder);
            CombatTestSceneBuilder.EnsureFolder(Path.GetDirectoryName(KitPath).Replace('\\', '/'));
            ConfigureImports();

            Palette palette = CreatePalette();
            kit = ScriptableObject.CreateInstance<StructureKitData>();
            kit.Configure(CreateStyles(palette), palette.Wood, palette.MetalPlate, palette.Gold, palette.Wood, GetOrCreatePathLayer(), palette.PathTop);
            kit.ConfigureProps(
                GetOrCreatePrefab("Crate_Wood", obstacleLayer, () => BuildWoodenCrates(palette)),
                GetOrCreatePrefab("Crate_Goauld", obstacleLayer, () => BuildGoauldCrates(palette)),
                GetOrCreatePrefab("Crate_Military", obstacleLayer, () => BuildMilitaryCrates(palette)),
                GetOrCreatePrefab("Barrel_Wood", obstacleLayer, () => BuildWoodenBarrel(palette)),
                GetOrCreatePrefab("FuelDrum", obstacleLayer, () => BuildFuelDrum(palette)),
                GetOrCreatePrefab("Column_Sandstone", obstacleLayer, () => BuildColumn(palette)),
                GetOrCreatePrefab("Column_Temple", obstacleLayer, () => BuildTempleColumn(palette)),
                GetOrCreatePrefab("Obelisk", obstacleLayer, () => BuildObelisk(palette)),
                GetOrCreatePrefab("Brazier", obstacleLayer, () => BuildBrazier(palette)),
                GetOrCreatePrefab("FirePit", obstacleLayer, () => BuildFirePit(palette)));
            AssetDatabase.CreateAsset(kit, KitPath);
            AddBasePillar(kit, obstacleLayer);
            AddExplosives(kit, obstacleLayer);
            AddCacheChest(kit);
            AddIrisConsole(kit);
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "Kit de construction créé : " + KitPath);
            return kit;
        }

        /// <summary>Étape 56 : pilier de l'intérieur de la base, ajouté au kit s'il n'en a pas.</summary>
        private static void AddBasePillar(StructureKitData kit, int obstacleLayer)
        {
            if (kit.HasBasePillar)
            {
                return;
            }
            kit.ConfigureBasePillar(GetOrCreatePrefab("Pillar_Base", obstacleLayer, BuildBasePillar));
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "Pilier de la base ajouté au kit.");
        }

        /// <summary>Étape 69 : le fût de carburant peut exploser, et le kit reçoit le conteneur de naquadah.</summary>
        private static void AddExplosives(StructureKitData kit, int obstacleLayer)
        {
            if (kit.FuelDrum != null)
            {
                AddExplosive(kit.FuelDrum, "Fût de carburant", 3, 1);
            }
            if (kit.HasNaquadahContainer)
            {
                return;
            }
            GameObject container = GetOrCreatePrefab("Container_Naquadah", obstacleLayer, () => BuildNaquadahContainer(CreatePalette()));
            AddExplosive(container, "Conteneur de naquadah", 4, 2);
            kit.ConfigureNaquadahContainer(container);
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "Conteneur de naquadah ajouté au kit.");
        }

        /// <summary>
        /// Étape 71 : coffre des caches ennemies, sans boîte de collision (il ne gêne ni les déplacements ni les tirs), avec un losange
        /// lumineux qui tourne au-dessus pour le voir de loin.
        /// </summary>
        private static void AddCacheChest(StructureKitData kit)
        {
            if (kit.CacheChest != null)
            {
                return;
            }
            const string path = PrefabsFolder + "/CacheChest.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Palette p = CreatePalette();
                Material light = Unlit("M_CacheLight", new Color(3f, 1.2f, 0.25f));
                var root = new GameObject("CacheChest");
                AddCube(root.transform, "Body", new Vector3(0f, 0.17f, 0f), new Vector3(0.62f, 0.3f, 0.4f), p.GoauldMetal);
                AddCube(root.transform, "Lid", new Vector3(0f, 0.36f, 0f), new Vector3(0.66f, 0.08f, 0.44f), p.Gold);
                AddCube(root.transform, "BandLeft", new Vector3(-0.2f, 0.2f, 0f), new Vector3(0.06f, 0.34f, 0.43f), p.Gold);
                AddCube(root.transform, "BandRight", new Vector3(0.2f, 0.2f, 0f), new Vector3(0.06f, 0.34f, 0.43f), p.Gold);
                GameObject slit = AddCube(root.transform, "Slit", new Vector3(0f, 0.2f, 0f), new Vector3(0.24f, 0.08f, 0.44f), light);
                Transform beacon = Group(root.transform, "Beacon", new Vector3(0f, 1.35f, 0f), 0f);
                GameObject gem = AddCube(beacon, "Gem", Vector3.zero, new Vector3(0.2f, 0.2f, 0.2f), light);
                gem.transform.localRotation = Quaternion.Euler(45f, 0f, 35.26f); // un cube posé sur sa pointe
                root.AddComponent<MissionCache>().Configure(beacon, new Renderer[] { slit.GetComponent<Renderer>(), gem.GetComponent<Renderer>() });
                prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
            }
            kit.ConfigureCacheChest(prefab);
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "Coffre des caches ennemies ajouté au kit.");
        }

        /// <summary>
        /// Étape 72 : commande de l'iris, un pupitre bas contre la vitre de la salle de contrôle, sans boîte de collision (on peut se tenir
        /// sur sa case, et tirer par-dessus).
        /// </summary>
        private static void AddIrisConsole(StructureKitData kit)
        {
            if (kit.IrisConsole != null)
            {
                return;
            }
            const string path = PrefabsFolder + "/IrisConsole.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Palette p = CreatePalette();
                Material screen = Unlit("M_IrisScreen", new Color(0.4f, 1.5f, 2.6f));
                Material hand = Unlit("M_IrisHand", new Color(3f, 0.7f, 0.2f));
                var root = new GameObject("IrisConsole");
                AddCube(root.transform, "Desk", new Vector3(0f, 0.42f, -0.33f), new Vector3(1.7f, 0.84f, 0.3f), p.GoauldMetal);
                Transform top = Group(root.transform, "Top", new Vector3(0f, 0.9f, -0.33f), 0f);
                top.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                AddCube(top, "Panel", Vector3.zero, new Vector3(1.74f, 0.05f, 0.36f), p.MetalPlate);
                AddCube(top, "ScreenLeft", new Vector3(-0.52f, 0.04f, 0f), new Vector3(0.5f, 0.02f, 0.24f), screen);
                AddCube(top, "ScreenRight", new Vector3(0.52f, 0.04f, 0f), new Vector3(0.5f, 0.02f, 0.24f), screen);
                AddCube(top, "Hand", new Vector3(0f, 0.05f, 0f), new Vector3(0.24f, 0.03f, 0.24f), hand);
                root.AddComponent<IrisConsole>();
                prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
            }
            kit.ConfigureIrisConsole(prefab);
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "Commande de l'iris ajoutée au kit.");
        }

        /// <summary>Ajoute ExplosiveCover à un prefab qui n'en a pas ; des réglages déjà faits à la main sont gardés.</summary>
        private static void AddExplosive(GameObject prefab, string label, int damage, int radius)
        {
            if (prefab.TryGetComponent(out ExplosiveCover _))
            {
                return;
            }
            string path = AssetDatabase.GetAssetPath(prefab);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            root.AddComponent<ExplosiveCover>().Configure(label, damage, radius, 50);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>Conteneur de naquadah (90 cm) : colonne de métal sombre cerclée d'or, avec des fentes lumineuses orange.</summary>
        private static PropShape BuildNaquadahContainer(Palette p)
        {
            var root = new GameObject();
            AddCylinder(root.transform, "Core", new Vector3(0f, 0.45f, 0f), 0.5f, 0.7f, p.Fire);
            AddCylinder(root.transform, "Foot", new Vector3(0f, 0.08f, 0f), 0.66f, 0.16f, p.GoauldMetal);
            AddCylinder(root.transform, "Top", new Vector3(0f, 0.82f, 0f), 0.66f, 0.16f, p.GoauldMetal);
            AddCylinder(root.transform, "Ring", new Vector3(0f, 0.45f, 0f), 0.6f, 0.08f, p.Gold);
            for (int i = 0; i < 4; i++)
            {
                Transform side = Group(root.transform, "Side", Vector3.zero, 90f * i + 45f);
                AddCube(side, "Bar", new Vector3(0f, 0.45f, 0.26f), new Vector3(0.3f, 0.66f, 0.1f), p.GoauldMetal);
            }
            return new PropShape { Root = root, ColliderSize = new Vector3(0.66f, 0.9f, 0.66f), Cover = CoverLevel.Partial, Destructible = true };
        }

        /// <summary>Pilier carré de béton, à la hauteur des murs de la base : couverture totale, résiste aux grenades.</summary>
        private static PropShape BuildBasePillar()
        {
            var root = new GameObject();
            Material concrete = EnvironmentAssetsBuilder.GetOrCreateBaseWall();
            Material trim = EnvironmentAssetsBuilder.GetOrCreateBaseTrim();
            AddCube(root.transform, "Shaft", new Vector3(0f, 1.3f, 0f), new Vector3(0.6f, 2.6f, 0.6f), concrete);
            AddCube(root.transform, "Foot", new Vector3(0f, 0.12f, 0f), new Vector3(0.72f, 0.24f, 0.72f), trim);
            AddCube(root.transform, "Top", new Vector3(0f, 2.55f, 0f), new Vector3(0.72f, 0.12f, 0.72f), trim);
            return new PropShape { Root = root, ColliderSize = new Vector3(0.62f, 2.6f, 0.62f), Cover = CoverLevel.Full };
        }

        // ------------------------------------------------------------------
        // Import des fichiers téléchargés
        // ------------------------------------------------------------------

        /// <summary>
        /// Cartes de relief (« _nor_ ») importées comme cartes normales, textures limitées à 1024 points ;
        /// modèles importés sans leurs matériaux (ceux du kit les remplacent), sans animation, caméra ni lumière.
        /// </summary>
        private static void ConfigureImports()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                {
                    continue;
                }
                TextureImporterType type = Path.GetFileNameWithoutExtension(path).Contains("_nor_")
                    ? TextureImporterType.NormalMap
                    : TextureImporterType.Default;
                if (importer.textureType != type || importer.maxTextureSize != 1024)
                {
                    importer.textureType = type;
                    importer.maxTextureSize = 1024;
                    importer.SaveAndReimport();
                }
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
                {
                    continue;
                }
                if (importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.importAnimation || importer.importCameras
                    || importer.importLights)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.None;
                    importer.importAnimation = false;
                    importer.importCameras = false;
                    importer.importLights = false;
                    importer.SaveAndReimport();
                }
            }
        }

        // ------------------------------------------------------------------
        // Matériaux
        // ------------------------------------------------------------------

        private static Palette CreatePalette()
        {
            // Texture répétée tous les 2 m sur les murs (tiling 1), plus grande pour les gros blocs de grès et les chemins.
            var one = Vector2.one;
            return new Palette
            {
                StoneWall = Textured("M_Struct_StoneWall", TexturesFolder, "stone_wall", Color.white, 0.12f, 0f, one),
                Plaster = Textured("M_Struct_Plaster", TexturesFolder, "clay_plaster", new Color(1f, 0.97f, 0.92f), 0.1f, 0f, one),
                PlasterRoof = Textured("M_Struct_PlasterRoof", TexturesFolder, "clay_plaster", new Color(0.80f, 0.74f, 0.66f), 0.08f, 0f, one),
                Wood = Textured("M_Struct_Wood", TexturesFolder, "weathered_planks", Color.white, 0.15f, 0f, one),
                WoodDark = Textured("M_Struct_WoodDark", TexturesFolder, "weathered_planks", new Color(0.58f, 0.52f, 0.46f), 0.15f, 0f, one),
                ClayFloor = Textured("M_Struct_ClayFloor", TexturesFolder, "clay_floor_001", Color.white, 0.1f, 0f, one),
                Sandstone = Textured("M_Struct_Sandstone", TexturesFolder, "large_sandstone_blocks_01", Color.white, 0.1f, 0f, new Vector2(0.75f, 0.75f)),
                TempleWall = Textured("M_Struct_TempleWall", TexturesFolder, "large_sandstone_blocks_01", new Color(1f, 0.92f, 0.78f), 0.18f, 0f,
                    new Vector2(0.75f, 0.75f)),
                Pavement = Textured("M_Struct_Pavement", TexturesFolder, "red_sandstone_pavement", Color.white, 0.15f, 0f, one),
                Gold = Plain("M_Struct_Gold", new Color(1f, 0.74f, 0.32f), 0.7f, 1f),
                Iron = Textured("M_Struct_Iron", TexturesFolder, "metal_plate", new Color(0.36f, 0.36f, 0.38f), 0.45f, 0.8f, one),
                GoauldMetal = Textured("M_Struct_GoauldMetal", TexturesFolder, "metal_plate", new Color(0.30f, 0.23f, 0.15f), 0.55f, 0.85f, one),
                CorrugatedIron = Textured("M_Struct_CorrugatedIron", TexturesFolder, "corrugated_iron_02", Color.white, 0.35f, 0.6f, one),
                MetalPlate = Textured("M_Struct_MetalPlate", TexturesFolder, "metal_plate", new Color(0.72f, 0.74f, 0.70f), 0.4f, 0.7f, one),
                Canvas = Textured("M_Struct_Canvas", TexturesFolder, "brown_leather", new Color(0.86f, 0.76f, 0.62f), 0.2f, 0f, one),
                Bark = Textured("M_Struct_Bark", TexturesFolder, "bark_brown_01", Color.white, 0.08f, 0f, new Vector2(1f, 3f)),
                Sandbag = Textured("M_Struct_Sandbag", TexturesFolder, "clay_plaster", new Color(0.72f, 0.64f, 0.46f), 0.05f, 0f, new Vector2(2f, 2f)),
                PathTop = Textured("M_Struct_Path", TexturesFolder, "stony_dirt_path", Color.white, 0.05f, 0f, new Vector2(0.67f, 0.67f)),
                Fire = Unlit("M_Struct_Fire", new Color(3.2f, 1.35f, 0.35f)),
                WoodenCrate = Textured("M_Struct_WoodenCrate", ModelsFolder + "/wooden_crate_01", "wooden_crate_01", Color.white, 0.2f, 0f, one),
                MilitaryCrate = Textured("M_Struct_MilitaryCrate", ModelsFolder + "/old_military_crate", "old_military_crate", Color.white, 0.2f, 0f, one),
                FuelDrum = Textured("M_Struct_FuelDrum", ModelsFolder + "/Barrel_01", "Barrel_01_explosive", Color.white, 0.35f, 0.4f, one),
                FirePit = Textured("M_Struct_FirePit", ModelsFolder + "/stone_fire_pit", "stone_fire_pit", Color.white, 0.1f, 0f, one)
            };
        }

        /// <summary>Matériaux de chaque style (sol vide : le sol de la carte reste visible, sous les tentes par exemple).</summary>
        private static StructureKitData.StyleMaterials[] CreateStyles(Palette p)
        {
            return new[]
            {
                Style(StructureStyle.Stone, p.StoneWall, p.ClayFloor, p.PlasterRoof, p.Wood),
                Style(StructureStyle.Adobe, p.Plaster, p.ClayFloor, p.PlasterRoof, p.Wood),
                Style(StructureStyle.Wood, p.Wood, p.WoodDark, p.WoodDark, p.WoodDark),
                Style(StructureStyle.Sandstone, p.Sandstone, p.Pavement, p.Sandstone, p.Sandstone),
                Style(StructureStyle.Temple, p.TempleWall, p.Pavement, p.TempleWall, p.Gold),
                Style(StructureStyle.Canvas, p.Canvas, null, p.Canvas, p.WoodDark),
                Style(StructureStyle.Palisade, p.Bark, null, null, p.Bark),
                Style(StructureStyle.Metal, p.CorrugatedIron, p.MetalPlate, p.MetalPlate, p.Iron),
                Style(StructureStyle.Sandbags, p.Sandbag, null, null, null)
            };
        }

        private static StructureKitData.StyleMaterials Style(StructureStyle style, Material wall, Material floor, Material roof, Material trim)
        {
            return new StructureKitData.StyleMaterials { style = style, wall = wall, floor = floor, roof = roof, trim = trim };
        }

        /// <summary>Matériau éclairé (URP Lit) avec sa texture et sa carte de relief, créé s'il n'existe pas.</summary>
        private static Material Textured(string name, string folder, string stem, Color tint, float smoothness, float metallic, Vector2 tiling)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }
            material = new Material(CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Lit"));
            // Textures de Poly Haven : un sous-dossier par texture (Textures/stone_wall/stone_wall_diff_1k.jpg).
            string textureFolder = AssetDatabase.IsValidFolder($"{folder}/{stem}") ? $"{folder}/{stem}" : folder;
            Texture2D albedo = LoadTexture(textureFolder, stem + "_diff_1k");
            Texture2D normal = LoadTexture(textureFolder, stem + "_nor_gl_1k");
            if (albedo != null)
            {
                material.SetTexture("_BaseMap", albedo);
                material.SetTexture("_MainTex", albedo);
            }
            material.SetTextureScale("_BaseMap", tiling);
            material.SetTextureScale("_MainTex", tiling);
            material.SetColor("_BaseColor", tint);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material Plain(string name, Color color, float smoothness, float metallic)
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
            material.SetFloat("_Metallic", metallic);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Matériau non éclairé, couleur très lumineuse (le post-traitement la fait rayonner) : braises et flammes.</summary>
        private static Material Unlit(string name, Color hdrColor)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }
            material = new Material(CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", hdrColor);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Texture2D LoadTexture(string folder, string stem)
        {
            foreach (string extension in new[] { ".jpg", ".png", ".exr" })
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{stem}{extension}");
                if (texture != null)
                {
                    return texture;
                }
            }
            Debug.LogWarning(LogPrefix + $"Texture introuvable : {folder}/{stem}");
            return null;
        }

        /// <summary>Couche de terrain des chemins (terre caillouteuse), répétée tous les 3 m comme le dessus des blocs.</summary>
        private static TerrainLayer GetOrCreatePathLayer()
        {
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(PathLayerPath);
            if (layer != null)
            {
                return layer;
            }
            layer = new TerrainLayer
            {
                diffuseTexture = LoadTexture(TexturesFolder + "/stony_dirt_path", "stony_dirt_path_diff_1k"),
                normalMapTexture = LoadTexture(TexturesFolder + "/stony_dirt_path", "stony_dirt_path_nor_gl_1k"),
                tileSize = new Vector2(3f, 3f),
                normalScale = 0.8f,
                // Brillance fixe : par défaut Unity la lit dans la transparence de l'image,
                // qui vaut 1 sur une image opaque, et le chemin brillerait comme un miroir.
                smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly,
                smoothness = 0.05f
            };
            AssetDatabase.CreateAsset(layer, PathLayerPath);
            return layer;
        }

        // ------------------------------------------------------------------
        // Prefabs des objets de décor
        // ------------------------------------------------------------------

        /// <summary>Description d'un objet de décor : son modèle, la boîte qui occupe sa case et la couverture qu'il donne.</summary>
        private sealed class PropShape
        {
            public GameObject Root;
            public Vector3 ColliderSize;
            public CoverLevel Cover;
            public bool Destructible;
        }

        /// <summary>
        /// Prefab d'un objet de décor : une boîte de collision posée au sol (calque des obstacles, lue par le scan de la grille),
        /// sa couverture (CoverProvider) et, s'il le faut, DestructibleCover (une grenade le détruit). Un prefab existant est gardé.
        /// </summary>
        private static GameObject GetOrCreatePrefab(string name, int obstacleLayer, Func<PropShape> build)
        {
            string path = $"{PrefabsFolder}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            PropShape shape = build();
            GameObject root = shape.Root;
            root.name = name;
            var box = root.AddComponent<BoxCollider>();
            box.size = shape.ColliderSize;
            box.center = new Vector3(0f, shape.ColliderSize.y / 2f, 0f);
            root.AddComponent<CoverProvider>().Configure(shape.Cover);
            if (shape.Destructible)
            {
                root.AddComponent<DestructibleCover>();
            }
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = obstacleLayer;
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            if (prefab == null)
            {
                throw new InvalidOperationException("Impossible de créer le prefab " + path);
            }
            Debug.Log(LogPrefix + "Prefab créé : " + path);
            return prefab;
        }

        /// <summary>Caisses en bois (modèle Poly Haven, 33 cm de haut) : deux côte à côte, une troisième dessus (79 cm).</summary>
        private static PropShape BuildWoodenCrates(Palette p)
        {
            var root = new GameObject();
            GameObject model = LoadModel("wooden_crate_01");
            const float scale = 1.15f;
            const float layer = 0.342f * scale; // dessus du couvercle
            AddModel(root.transform, model, p.WoodenCrate, new Vector3(0f, 0f, -0.235f), 2f, scale);
            AddModel(root.transform, model, p.WoodenCrate, new Vector3(0f, 0f, 0.235f), 177f, scale);
            AddModel(root.transform, model, p.WoodenCrate, new Vector3(0.02f, layer, 0f), 96f, scale);
            return new PropShape { Root = root, ColliderSize = new Vector3(0.92f, 2f * layer, 0.92f), Cover = CoverLevel.Partial, Destructible = true };
        }

        /// <summary>Caisses militaires de l'avant-poste (modèle Poly Haven, caisse fermée) : deux rangs croisés et une au sommet (90 cm).</summary>
        private static PropShape BuildMilitaryCrates(Palette p)
        {
            var root = new GameObject();
            GameObject model = LoadModel("old_military_crate");
            const float layer = 0.30f;
            // Le modèle contient deux caisses côte à côte (x = ±0,5 m) : seule la caisse fermée « _a » est gardée, recentrée.
            Func<string, bool> closedCrate = childName => childName.EndsWith("_a", StringComparison.Ordinal);
            var center = new Vector3(-0.5f, 0f, 0f);
            AddModel(root.transform, model, p.MilitaryCrate, new Vector3(0f, 0f, -0.225f), 0f, 1f, closedCrate, center);
            AddModel(root.transform, model, p.MilitaryCrate, new Vector3(0f, 0f, 0.225f), 180f, 1f, closedCrate, center);
            AddModel(root.transform, model, p.MilitaryCrate, new Vector3(-0.225f, layer, 0f), 90f, 1f, closedCrate, center);
            AddModel(root.transform, model, p.MilitaryCrate, new Vector3(0.225f, layer, 0f), 272f, 1f, closedCrate, center);
            AddModel(root.transform, model, p.MilitaryCrate, new Vector3(0f, 2f * layer, 0.02f), 6f, 1f, closedCrate, center);
            return new PropShape { Root = root, ColliderSize = new Vector3(0.9f, 3f * layer, 0.9f), Cover = CoverLevel.Partial, Destructible = true };
        }

        /// <summary>Caisses goa'uld : métal bronze sombre cerclé d'or, une petite posée sur une grande (1 m).</summary>
        private static PropShape BuildGoauldCrates(Palette p)
        {
            var root = new GameObject();
            Transform big = Group(root.transform, "Big", Vector3.zero, 0f);
            AddCube(big, "Body", new Vector3(0f, 0.275f, 0f), new Vector3(0.88f, 0.55f, 0.62f), p.GoauldMetal);
            AddCube(big, "Lid", new Vector3(0f, 0.575f, 0f), new Vector3(0.9f, 0.05f, 0.64f), p.Gold);
            foreach (float x in new[] { -0.3f, 0.3f })
            {
                AddCube(big, "Band", new Vector3(x, 0.275f, 0f), new Vector3(0.06f, 0.56f, 0.64f), p.Gold);
            }
            Transform small = Group(root.transform, "Small", new Vector3(0.05f, 0.6f, 0f), 14f);
            AddCube(small, "Body", new Vector3(0f, 0.18f, 0f), new Vector3(0.58f, 0.36f, 0.46f), p.GoauldMetal);
            AddCube(small, "Band", new Vector3(0f, 0.18f, 0f), new Vector3(0.06f, 0.37f, 0.48f), p.Gold);
            AddCube(small, "Lid", new Vector3(0f, 0.38f, 0f), new Vector3(0.6f, 0.04f, 0.48f), p.Gold);
            return new PropShape { Root = root, ColliderSize = new Vector3(0.9f, 1f, 0.9f), Cover = CoverLevel.Partial, Destructible = true };
        }

        /// <summary>Tonneau en bois cerclé de fer (88 cm).</summary>
        private static PropShape BuildWoodenBarrel(Palette p)
        {
            var root = new GameObject();
            AddCylinder(root.transform, "Body", new Vector3(0f, 0.44f, 0f), 0.56f, 0.88f, p.WoodDark);
            foreach (float y in new[] { 0.16f, 0.72f })
            {
                AddCylinder(root.transform, "Hoop", new Vector3(0f, y, 0f), 0.585f, 0.05f, p.Iron);
            }
            return new PropShape { Root = root, ColliderSize = new Vector3(0.6f, 0.9f, 0.6f), Cover = CoverLevel.Partial, Destructible = true };
        }

        /// <summary>Fût métallique (modèle Poly Haven, 88 cm) : carburant de l'avant-poste.</summary>
        private static PropShape BuildFuelDrum(Palette p)
        {
            var root = new GameObject();
            AddModel(root.transform, LoadModel("Barrel_01"), p.FuelDrum, Vector3.zero, 20f, 1f);
            return new PropShape { Root = root, ColliderSize = new Vector3(0.6f, 0.9f, 0.6f), Cover = CoverLevel.Partial, Destructible = true };
        }

        /// <summary>Colonne de grès brisée (2,45 m) : couverture totale, résiste aux grenades.</summary>
        private static PropShape BuildColumn(Palette p)
        {
            var root = new GameObject();
            AddCube(root.transform, "Base", new Vector3(0f, 0.11f, 0f), new Vector3(0.72f, 0.22f, 0.72f), p.Sandstone);
            AddCylinder(root.transform, "Shaft", new Vector3(0f, 1.32f, 0f), 0.5f, 2.2f, p.Sandstone);
            GameObject chunk = AddCube(root.transform, "Broken", new Vector3(0.05f, 2.45f, 0f), new Vector3(0.42f, 0.16f, 0.3f), p.Sandstone);
            chunk.transform.localRotation = Quaternion.Euler(16f, 35f, 0f);
            return new PropShape { Root = root, ColliderSize = new Vector3(0.62f, 2.5f, 0.62f), Cover = CoverLevel.Full };
        }

        /// <summary>Colonne du temple intact (3,8 m, jusqu'au plafond) : grès clair, bagues et chapiteau dorés.</summary>
        private static PropShape BuildTempleColumn(Palette p)
        {
            var root = new GameObject();
            AddCube(root.transform, "Base", new Vector3(0f, 0.125f, 0f), new Vector3(0.78f, 0.25f, 0.78f), p.TempleWall);
            AddCylinder(root.transform, "Shaft", new Vector3(0f, 1.875f, 0f), 0.54f, 3.25f, p.TempleWall);
            foreach (float y in new[] { 0.3f, 3.44f })
            {
                AddCylinder(root.transform, "Ring", new Vector3(0f, y, 0f), 0.62f, 0.08f, p.Gold);
            }
            AddCube(root.transform, "Capital", new Vector3(0f, 3.65f, 0f), new Vector3(0.8f, 0.3f, 0.8f), p.TempleWall);
            AddCube(root.transform, "CapitalBand", new Vector3(0f, 3.53f, 0f), new Vector3(0.82f, 0.06f, 0.82f), p.Gold);
            return new PropShape { Root = root, ColliderSize = new Vector3(0.66f, 3.8f, 0.66f), Cover = CoverLevel.Full };
        }

        /// <summary>Obélisque goa'uld sur son socle (2,75 m), pointe dorée.</summary>
        private static PropShape BuildObelisk(Palette p)
        {
            var root = new GameObject();
            AddCube(root.transform, "Pedestal", new Vector3(0f, 0.175f, 0f), new Vector3(0.85f, 0.35f, 0.85f), p.TempleWall);
            AddMesh(root.transform, "Shaft", new Vector3(0f, 0.35f, 0f), GetOrCreateFrustum("Obelisk_Shaft", 0.25f, 0.16f, 2.1f), p.TempleWall);
            AddMesh(root.transform, "Tip", new Vector3(0f, 2.45f, 0f), GetOrCreateFrustum("Obelisk_Tip", 0.16f, 0f, 0.3f), p.Gold);
            return new PropShape { Root = root, ColliderSize = new Vector3(0.7f, 2.75f, 0.7f), Cover = CoverLevel.Full };
        }

        /// <summary>Brasero : pied de fer, coupe dorée, braises et flammes, lumière qui vacille. Trop fin pour protéger.</summary>
        private static PropShape BuildBrazier(Palette p)
        {
            var root = new GameObject();
            AddCylinder(root.transform, "Foot", new Vector3(0f, 0.02f, 0f), 0.42f, 0.04f, p.Iron);
            AddCylinder(root.transform, "Pole", new Vector3(0f, 0.465f, 0f), 0.09f, 0.85f, p.Iron);
            AddCylinder(root.transform, "Bowl", new Vector3(0f, 0.97f, 0f), 0.56f, 0.16f, p.Gold);
            AddCylinder(root.transform, "Embers", new Vector3(0f, 1.05f, 0f), 0.46f, 0.02f, p.Fire);
            AddFire(root.transform, new Vector3(0f, 1.05f, 0f), 0.32f, 0.42f, 1.5f, 6f, 2.5f, p.Fire);
            return new PropShape { Root = root, ColliderSize = new Vector3(0.5f, 1.05f, 0.5f), Cover = CoverLevel.None };
        }

        /// <summary>Foyer du camp (modèle Poly Haven réduit à une case) : bûches, braises, flammes et lumière. On ne marche pas dans le feu.</summary>
        private static PropShape BuildFirePit(Palette p)
        {
            var root = new GameObject();
            AddModel(root.transform, LoadModel("stone_fire_pit"), p.FirePit, new Vector3(0f, 0.08f, 0f), 0f, 0.65f);
            AddCylinder(root.transform, "Embers", new Vector3(0f, 0.07f, 0f), 0.55f, 0.02f, p.Fire);
            for (int i = 0; i < 3; i++)
            {
                GameObject log = AddCylinder(root.transform, "Log", new Vector3(0f, 0.12f, 0f), 0.08f, 0.5f, p.WoodDark);
                log.transform.localRotation = Quaternion.Euler(0f, i * 120f, 90f) * Quaternion.Euler(0f, 0f, -12f);
            }
            AddFire(root.transform, new Vector3(0f, 0.1f, 0f), 0.4f, 0.55f, 0.8f, 7f, 3f, p.Fire);
            return new PropShape { Root = root, ColliderSize = new Vector3(0.9f, 0.3f, 0.9f), Cover = CoverLevel.None };
        }

        /// <summary>Flammes (trois plans croisés) et lumière orangée qui vacille (FireFlicker).</summary>
        private static void AddFire(Transform parent, Vector3 basePosition, float width, float height, float lightHeight, float range, float intensity,
            Material fire)
        {
            Transform flames = Group(parent, "Flames", basePosition, 0f);
            for (int i = 0; i < 3; i++)
            {
                float size = i == 2 ? 0.65f : 1f;
                GameObject flame = AddCube(flames, "Flame", new Vector3(0f, height * size / 2f, 0f), new Vector3(width * size, height * size, 0.02f), fire);
                flame.transform.localRotation = Quaternion.Euler(0f, i * 60f, 0f);
            }
            var lightObject = new GameObject("FireLight");
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.localPosition = new Vector3(0f, lightHeight, 0f);
            var fireLight = lightObject.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.58f, 0.25f);
            fireLight.range = range;
            fireLight.intensity = intensity;
            fireLight.shadows = LightShadows.None;
            parent.gameObject.AddComponent<FireFlicker>().Configure(fireLight, flames);
        }

        // ------------------------------------------------------------------
        // Outils de construction
        // ------------------------------------------------------------------

        private static GameObject LoadModel(string id)
        {
            string path = $"{ModelsFolder}/{id}/{id}.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null)
            {
                throw new InvalidOperationException("Modèle introuvable : " + path);
            }
            return model;
        }

        /// <summary>
        /// Copie d'un modèle importé, avec le matériau du kit, posée à la position et à l'angle donnés (sa propre orientation
        /// d'import est gardée). keep : parties du modèle à garder (par nom) ; offset : décalage du modèle avant de le tourner.
        /// </summary>
        private static void AddModel(Transform parent, GameObject model, Material material, Vector3 position, float yaw, float scale,
            Func<string, bool> keep = null, Vector3 offset = default)
        {
            Transform holder = Group(parent, model.name, position, yaw);
            holder.localScale = Vector3.one * scale;
            GameObject instance = Object.Instantiate(model);
            instance.name = model.name;
            instance.transform.SetParent(holder, false);
            instance.transform.localPosition += offset;
            if (keep != null)
            {
                var removed = new List<GameObject>();
                foreach (Transform child in instance.transform)
                {
                    if (!keep(child.name))
                    {
                        removed.Add(child.gameObject);
                    }
                }
                foreach (GameObject part in removed)
                {
                    Object.DestroyImmediate(part);
                }
            }
            foreach (Renderer partRenderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                partRenderer.sharedMaterial = material;
            }
            foreach (Collider partCollider in instance.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(partCollider);
            }
        }

        private static Transform Group(Transform parent, string name, Vector3 position, float yaw)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = position;
            group.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return group;
        }

        private static GameObject AddCube(Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            return AddPrimitive(PrimitiveType.Cube, parent, name, center, size, material);
        }

        /// <summary>Cylindre debout (diamètre, hauteur), centré sur center.</summary>
        private static GameObject AddCylinder(Transform parent, string name, Vector3 center, float diameter, float height, Material material)
        {
            return AddPrimitive(PrimitiveType.Cylinder, parent, name, center, new Vector3(diameter, height / 2f, diameter), material);
        }

        private static GameObject AddPrimitive(PrimitiveType type, Transform parent, string name, Vector3 center, Vector3 scale, Material material)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            Object.DestroyImmediate(primitive.GetComponent<Collider>()); // une seule boîte de collision, sur la racine
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = center;
            primitive.transform.localScale = scale;
            primitive.GetComponent<Renderer>().sharedMaterial = material;
            return primitive;
        }

        private static void AddMesh(Transform parent, string name, Vector3 position, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>Tronc de pyramide à base carrée (pointe si topHalf = 0), base sur l'origine ; enregistré une fois pour toutes.</summary>
        private static Mesh GetOrCreateFrustum(string name, float bottomHalf, float topHalf, float height)
        {
            string path = $"{MeshesFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
            {
                return mesh;
            }

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            Vector3[] bottom =
            {
                new Vector3(-bottomHalf, 0f, -bottomHalf), new Vector3(bottomHalf, 0f, -bottomHalf),
                new Vector3(bottomHalf, 0f, bottomHalf), new Vector3(-bottomHalf, 0f, bottomHalf)
            };
            Vector3[] top =
            {
                new Vector3(-topHalf, height, -topHalf), new Vector3(topHalf, height, -topHalf),
                new Vector3(topHalf, height, topHalf), new Vector3(-topHalf, height, topHalf)
            };
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                AddQuad(vertices, uvs, triangles, bottom[i], bottom[next], top[next], top[i], height);
            }
            if (topHalf > 0f)
            {
                AddQuad(vertices, uvs, triangles, top[0], top[1], top[2], top[3], 2f * topHalf);
            }

            mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); // chaque face a ses propres sommets : arêtes vives
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Face a-b-c-d (a, b en bas de gauche à droite vus de dehors) : deux triangles dans le sens attendu par Unity.</summary>
        private static void AddQuad(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            float uvHeight)
        {
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            float width = Vector3.Distance(a, b);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(width / 2f, 0f));
            uvs.Add(new Vector2(width / 2f, uvHeight / 2f));
            uvs.Add(new Vector2(0f, uvHeight / 2f));
            triangles.Add(start);
            triangles.Add(start + 3);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 1);
        }
    }
}
