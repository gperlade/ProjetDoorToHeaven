using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Objets des missions à objectif (étape 40d) : artefact sur son socle, générateur au naquadah, cage du prisonnier.
    /// Modèles provisoires faits de formes simples, créés s'ils n'existent pas : un prefab remplacé à la main est gardé.
    /// </summary>
    internal static class MissionObjectivesBuilder
    {
        private const string Folder = "Assets/Prefabs/Environment";
        private const string ArtifactPath = Folder + "/Objective_Artifact.prefab";
        private const string DevicePath = Folder + "/Objective_Generator.prefab";
        private const string CagePath = Folder + "/Objective_Cage.prefab";

        /// <summary>Artefact : socle de pierre (couverture partielle) et petite pyramide dorée qui disparaît quand un soldat la prend.</summary>
        internal static GameObject GetOrCreateArtifact(int obstacleLayer)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(ArtifactPath);
            if (existing != null)
            {
                return existing;
            }
            Material stone = MissionMapAssetsBuilder.GetOrCreateLitMaterial("M_ObjectivePedestal", new Color(0.42f, 0.38f, 0.32f), 0f, 0.25f);
            Material gold = MissionMapAssetsBuilder.GetOrCreateLitMaterial("M_ObjectiveGold", new Color(0.86f, 0.62f, 0.20f), 0.9f, 0.7f);
            Material glow = CombatTestSceneBuilder.GetOrCreateMaterial("M_ObjectiveGlow",
                CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Unlit"), new Color(0.5f, 1.7f, 2.4f));

            var root = new GameObject("Objective_Artifact");
            root.AddComponent<CoverProvider>().Configure(CoverLevel.Partial);
            MissionMapAssetsBuilder.CreateBox("Base", root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.8f, 0.16f, 0.8f), stone, withCollider: false);
            MissionMapAssetsBuilder.CreateBox("Pedestal", root.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.55f, 0.9f, 0.55f), stone, withCollider: true);
            MissionMapAssetsBuilder.CreateBox("Top", root.transform, new Vector3(0f, 0.92f, 0f), new Vector3(0.66f, 0.08f, 0.66f), gold, withCollider: false);

            var artifact = new GameObject("Artifact").transform;
            artifact.SetParent(root.transform, false);
            artifact.localPosition = new Vector3(0f, 1.12f, 0f);
            CreateShape(PrimitiveType.Cylinder, "Ring", artifact, new Vector3(0f, -0.06f, 0f), new Vector3(0.34f, 0.05f, 0.34f), gold, Quaternion.identity);
            CreateShape(PrimitiveType.Cube, "Core", artifact, new Vector3(0f, 0.14f, 0f), Vector3.one * 0.2f, glow, Quaternion.Euler(45f, 0f, 35.3f));

            root.AddComponent<ArtifactObjective>().Configure(artifact);
            return MissionMapAssetsBuilder.SavePrefab(root, ArtifactPath, obstacleLayer);
        }

        /// <summary>Générateur au naquadah : bloc de métal de plus de 1,5 m (couverture totale) au cœur orange.</summary>
        internal static GameObject GetOrCreateGenerator(int obstacleLayer)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(DevicePath);
            if (existing != null)
            {
                return existing;
            }
            Material metal = MissionMapAssetsBuilder.GetOrCreateLitMaterial("M_ObjectiveMetal", new Color(0.24f, 0.24f, 0.27f), 0.8f, 0.5f);
            Material gold = MissionMapAssetsBuilder.GetOrCreateLitMaterial("M_ObjectiveGold", new Color(0.86f, 0.62f, 0.20f), 0.9f, 0.7f);
            Material core = CombatTestSceneBuilder.GetOrCreateMaterial("M_ObjectiveCore",
                CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Unlit"), new Color(2.4f, 0.9f, 0.2f));

            var root = new GameObject("Objective_Generator");
            root.AddComponent<CoverProvider>().Configure(CoverLevel.Full);
            MissionMapAssetsBuilder.CreateBox("Base", root.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.9f, 0.4f, 0.9f), metal, withCollider: true);
            MissionMapAssetsBuilder.CreateBox("Body", root.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 1.1f, 0.6f), metal, withCollider: true);
            MissionMapAssetsBuilder.CreateBox("Cap", root.transform, new Vector3(0f, 1.52f, 0f), new Vector3(0.8f, 0.16f, 0.8f), gold, withCollider: true);
            for (int i = 0; i < 4; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 90f * i, 0f);
                GameObject slit = MissionMapAssetsBuilder.CreateBox("Slit_" + i, root.transform, turn * new Vector3(0f, 0.92f, 0.31f),
                    new Vector3(0.2f, 0.8f, 0.02f), core, withCollider: false);
                slit.transform.localRotation = turn;
                GameObject pillar = MissionMapAssetsBuilder.CreateBox("Pillar_" + i, root.transform, turn * new Vector3(0.36f, 0.85f, 0.36f),
                    new Vector3(0.1f, 1.3f, 0.1f), gold, withCollider: false);
                pillar.transform.localRotation = turn;
            }
            root.AddComponent<SabotageObjective>();
            return MissionMapAssetsBuilder.SavePrefab(root, DevicePath, obstacleLayer);
        }

        /// <summary>Cage du prisonnier : socle et barreaux d'énergie, sans collider (le prisonnier occupe la case).</summary>
        internal static GameObject GetOrCreateCage()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(CagePath);
            if (existing != null)
            {
                return existing;
            }
            Material metal = MissionMapAssetsBuilder.GetOrCreateLitMaterial("M_ObjectiveMetal", new Color(0.24f, 0.24f, 0.27f), 0.8f, 0.5f);
            Material bars = CombatTestSceneBuilder.GetOrCreateTransparentUnlitMaterial("M_ObjectiveBars", new Color(1f, 0.55f, 0.15f, 0.75f));

            var root = new GameObject("Objective_Cage");
            MissionMapAssetsBuilder.CreateBox("Floor", root.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.96f, 0.04f, 0.96f), metal, withCollider: false);
            MissionMapAssetsBuilder.CreateBox("Roof", root.transform, new Vector3(0f, 2.15f, 0f), new Vector3(0.96f, 0.08f, 0.96f), metal, withCollider: false);
            const int barsPerSide = 3;
            for (int side = 0; side < 4; side++)
            {
                Quaternion turn = Quaternion.Euler(0f, 90f * side, 0f);
                for (int i = 0; i < barsPerSide; i++)
                {
                    bool corner = i == 0;
                    MissionMapAssetsBuilder.CreateBox($"Bar_{side}_{i}", root.transform, turn * new Vector3(-0.44f + i * 0.29f, 1.08f, 0.44f),
                        corner ? new Vector3(0.08f, 2.1f, 0.08f) : new Vector3(0.03f, 2.1f, 0.03f), corner ? metal : bars, withCollider: false);
                }
            }
            root.AddComponent<CaptiveObjective>();
            return MissionMapAssetsBuilder.SavePrefab(root, CagePath, 0);
        }

        private static void CreateShape(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material, Quaternion rotation)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localRotation = rotation;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
