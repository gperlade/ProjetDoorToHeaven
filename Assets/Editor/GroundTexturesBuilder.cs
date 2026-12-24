using System.IO;
using DoorToHeaven.Maps;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Vraies textures de sol et de roche (étape 40c, partie D) : remplace les couleurs unies provisoires de la forêt, du désert
    /// et de la neige par les textures CC0 de Poly Haven (voir Assets/Art/Environments/Ground/CREDITS.md).
    /// Ne touche qu'aux couches et matériaux encore provisoires : un réglage fait à la main dans Unity est gardé.
    /// </summary>
    internal static class GroundTexturesBuilder
    {
        private const string LogPrefix = "[GroundTexturesBuilder] ";
        private const string TexturesFolder = "Assets/Art/Environments/Ground/Textures";
        private const string EnvironmentsArt = "Assets/Art/Environments";
        private const string SharedMaterials = "Assets/Materials";
        private const string EnvironmentMaterials = "Assets/Materials/Environments";

        /// <summary>Taille d'une répétition des textures de sol, en mètres.</summary>
        private const float GroundTileMeters = 5f;
        /// <summary>Taille d'une répétition des textures de roche, en mètres.</summary>
        private const float RockTileMeters = 3f;

        /// <summary>À appeler une fois les environnements créés (outil de construction de la scène).</summary>
        internal static void Apply()
        {
            if (!AssetDatabase.IsValidFolder(TexturesFolder))
            {
                Debug.LogWarning(LogPrefix + "Dossier des textures de sol introuvable : les sols restent de couleur unie. " + TexturesFolder);
                return;
            }
            ConfigureImports();

            var grass = new Color(0.80f, 1.02f, 0.66f);
            ApplyLayer("Forest/TL_ForestGround", "grass_ground", grass);
            ApplyMaterial(SharedMaterials + "/M_Grass.mat", "grass_ground", grass, GroundTileMeters, 0f);
            ApplyMaterial(SharedMaterials + "/M_Ramp.mat", "grass_ground", new Color(0.92f, 0.84f, 0.68f), GroundTileMeters, 0f);
            ApplyMaterial(SharedMaterials + "/M_Cliff.mat", "rock_08", new Color(0.86f, 0.84f, 0.80f), RockTileMeters, 0.08f);

            var sand = new Color(1.18f, 1.18f, 1.12f);
            ApplyLayer("Desert/TL_DesertGround", "sandy_gravel_02", sand);
            ApplyMaterial(EnvironmentMaterials + "/M_Desert_Top.mat", "sandy_gravel_02", sand, GroundTileMeters, 0f);
            ApplyMaterial(EnvironmentMaterials + "/M_Desert_Ramp.mat", "sandy_gravel_02", new Color(1.02f, 0.98f, 0.90f), GroundTileMeters, 0f);
            ApplyMaterial(EnvironmentMaterials + "/M_Desert_Cliff.mat", "rock_face_03", new Color(1.1f, 0.98f, 0.86f), RockTileMeters, 0.08f);

            var snow = new Color(1.22f, 1.25f, 1.28f);
            ApplyLayer("Snow/TL_SnowGround", "snow_02", snow);
            ApplyMaterial(EnvironmentMaterials + "/M_Snow_Top.mat", "snow_02", snow, GroundTileMeters, 0.05f);
            ApplyMaterial(EnvironmentMaterials + "/M_Snow_Ramp.mat", "snow_02", new Color(1.08f, 1.10f, 1.14f), GroundTileMeters, 0.05f);
            ApplyMaterial(EnvironmentMaterials + "/M_Snow_Cliff.mat", "rock_08", new Color(0.74f, 0.77f, 0.84f), RockTileMeters, 0.1f);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Cartes de relief (« _nor_ ») importées comme cartes normales, filtrage anisotrope pour les sols vus de biais.</summary>
        private static void ConfigureImports()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                {
                    continue;
                }
                TextureImporterType type = Path.GetFileNameWithoutExtension(path).Contains("_nor_")
                    ? TextureImporterType.NormalMap
                    : TextureImporterType.Default;
                const int anisotropicLevel = 4;
                if (importer.textureType != type || importer.maxTextureSize != 1024 || importer.anisoLevel != anisotropicLevel)
                {
                    importer.textureType = type;
                    importer.maxTextureSize = 1024;
                    importer.anisoLevel = anisotropicLevel;
                    importer.SaveAndReimport();
                }
            }
        }

        /// <summary>Remplace la texture unie provisoire (4 × 4 points) d'une couche de terrain ; une vraie texture déjà posée est gardée.</summary>
        private static void ApplyLayer(string layerName, string textureName, Color tint)
        {
            string path = $"{EnvironmentsArt}/{layerName}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            Texture2D albedo = Load(textureName, "_diff_1k");
            const int provisionalTextureSize = 4;
            if (layer == null || albedo == null || (layer.diffuseTexture != null && layer.diffuseTexture.width > provisionalTextureSize))
            {
                return;
            }
            layer.diffuseTexture = albedo;
            layer.normalMapTexture = Load(textureName, "_nor_gl_1k");
            layer.normalScale = 1f;
            layer.tileSize = new Vector2(GroundTileMeters, GroundTileMeters);
            layer.diffuseRemapMin = Vector4.zero;
            // La couche multiplie la texture par cette valeur sans la convertir ; un matériau, lui, convertit sa couleur :
            // tint.linear donne la même teinte des deux côtés (sol et dessus des blocs).
            Color linear = tint.linear;
            layer.diffuseRemapMax = new Vector4(linear.r, linear.g, linear.b, 1f);
            // Sol mat : par défaut Unity lit la brillance dans la transparence de l'image (1 sur une image opaque).
            layer.smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly;
            layer.smoothness = 0f;
            EditorUtility.SetDirty(layer);
            Debug.Log(LogPrefix + "Texture de sol posée : " + path);
        }

        /// <summary>
        /// Pose une texture sur un matériau encore de couleur unie. Les maillages des blocs répètent la texture d'après la position
        /// dans la scène (MapWorldBuilder.TextureMeters) : la même taille que la couche de terrain garde les motifs alignés.
        /// </summary>
        private static void ApplyMaterial(string path, string textureName, Color tint, float tileMeters, float smoothness)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Texture2D albedo = Load(textureName, "_diff_1k");
            if (material == null || albedo == null || material.GetTexture("_BaseMap") != null)
            {
                return;
            }
            Texture2D normal = Load(textureName, "_nor_gl_1k");
            Vector2 tiling = Vector2.one * (MapWorldBuilder.TextureMeters / tileMeters);
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_MainTex", albedo);
            material.SetTextureScale("_BaseMap", tiling);
            material.SetTextureScale("_MainTex", tiling);
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", smoothness);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(material);
            Debug.Log(LogPrefix + "Texture posée : " + path);
        }

        private static Texture2D Load(string textureName, string suffix)
        {
            string path = $"{TexturesFolder}/{textureName}/{textureName}{suffix}.jpg";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                Debug.LogWarning(LogPrefix + "Texture introuvable : " + path);
            }
            return texture;
        }
    }
}
