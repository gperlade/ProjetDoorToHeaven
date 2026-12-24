using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Fichiers des cartes de mission générées (étape 40), créés s'ils n'existent pas (un fichier existant est gardé tel quel) :
    /// environnement « Forêt », porte des étoiles et DHD posés sur les cartes, destination de la mission de test.
    /// Utilisé par CombatTestSceneBuilder (scène de mission) et CampaignScenesBuilder (liste des destinations de la porte).
    /// </summary>
    internal static class MissionMapAssetsBuilder
    {
        private const string LogPrefix = "[MissionMapAssetsBuilder] ";
        private const string MapsDataFolder = "Assets/Data/Maps";
        private const string ForestEnvironmentPath = MapsDataFolder + "/Environment_Forest.asset";
        private const string EnvironmentPrefabsFolder = "Assets/Prefabs/Environment";
        private const string StargatePrefabPath = EnvironmentPrefabsFolder + "/Stargate_Mission.prefab";
        private const string DialDevicePrefabPath = EnvironmentPrefabsFolder + "/DialDevice.prefab";
        private const string DestinationsFolder = "Assets/Data/Destinations";
        private const string TestDestinationPath = DestinationsFolder + "/Destination_TEST.asset";
        private const string MaterialsFolder = "Assets/Materials";

        // Anneau de la porte : 6 m de diamètre, posé sur le sol, centré sur sa case ; il bloque les 7 cases de sa rangée
        // (MapLayout.GateHalfWidth = 3 de chaque côté) et aucune autre (0,5 m d'épaisseur dans une case de 1 m).
        private const float RingRadius = 2.7f;     // milieu de l'anneau
        private const float RingThickness = 0.6f;  // de l'intérieur à l'extérieur
        private const float RingDepth = 0.5f;
        private const int RingSegments = 36;
        // Bas de l'anneau (moins de 1 m de haut) : couverture partielle, comme un muret ; les côtés : couverture totale.
        private const float LowRingTop = 1f;
        private const int ChevronCount = 9;

        private static readonly int[] TestAddress = { 7, 21, 35, 2, 16, 29 };

        /// <summary>Environnement « Forêt » des cartes générées : matériaux du relief, sol, arbres et rochers de la scène de test.</summary>
        internal static MapEnvironmentData GetOrCreateForestEnvironment(TerrainLayer ground, Material terrain, Material cliff, Material top,
            Material ramp, Mesh rampMesh, GameObject[] trees, GameObject[] rocks)
        {
            var environment = AssetDatabase.LoadAssetAtPath<MapEnvironmentData>(ForestEnvironmentPath);
            if (environment != null)
            {
                return environment; // fichier existant : ses réglages (peut-être modifiés à la main) sont gardés
            }
            environment = ScriptableObject.CreateInstance<MapEnvironmentData>();
            environment.Configure(MissionPlanner.DefaultEnvironment, "Forêt", ground, terrain, cliff, top, ramp, rampMesh, trees, rocks);
            AssetDatabase.CreateAsset(environment, ForestEnvironmentPath);
            Debug.Log(LogPrefix + "Environnement créé : " + ForestEnvironmentPath);
            return environment;
        }

        /// <summary>Destination de la mission de test (provisoire) ajoutée à la liste de la porte, si elle n'y est pas encore.</summary>
        internal static void EnsureTestDestination(CampaignSettings settings)
        {
            if (settings == null || settings.TestDestination != null)
            {
                return;
            }
            var destination = AssetDatabase.LoadAssetAtPath<GateDestination>(TestDestinationPath);
            if (destination == null)
            {
                if (!AssetDatabase.IsValidFolder(DestinationsFolder))
                {
                    AssetDatabase.CreateFolder("Assets/Data", "Destinations");
                }
                destination = ScriptableObject.CreateInstance<GateDestination>();
                destination.Configure("TEST", "Mission de test (provisoire) : la carte faite à la main ForestTest, toujours la même, "
                    + "pour comparer avec les cartes générées. Elle sera retirée plus tard.", TestAddress, string.Empty);
                destination.SetTestMap(true);
                AssetDatabase.CreateAsset(destination, TestDestinationPath);
                Debug.Log(LogPrefix + "Destination de test créée : " + TestDestinationPath);
            }
            settings.SetTestDestination(destination);
            EditorUtility.SetDirty(settings);
        }

        // ------------------------------------------------------------------
        // Porte des étoiles
        // ------------------------------------------------------------------

        /// <summary>
        /// Porte des étoiles des cartes de mission : anneau de pierre et de métal, 9 chevrons, vortex (ouvert pendant l'arrivée
        /// de l'escouade, StargateView). L'avant du modèle (+Z) est tourné vers la zone d'arrivée.
        /// </summary>
        internal static GameObject GetOrCreateStargatePrefab(int obstacleLayer)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(StargatePrefabPath);
            if (existing != null)
            {
                return existing;
            }

            Material ringMaterial = GetOrCreateLitMaterial("M_StargateRing", new Color(0.36f, 0.36f, 0.38f), 0.7f, 0.45f);
            Material trackMaterial = GetOrCreateLitMaterial("M_StargateTrack", new Color(0.22f, 0.22f, 0.24f), 0.6f, 0.35f);
            Material chevronIdle = GetOrCreateLitMaterial("M_StargateChevron", new Color(0.45f, 0.20f, 0.10f), 0.3f, 0.5f);
            Material chevronLit = CombatTestSceneBuilder.GetOrCreateMaterial("M_StargateChevron_Lit",
                CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Unlit"), new Color(2.6f, 1.0f, 0.3f));
            Material horizonMaterial = CombatTestSceneBuilder.GetOrCreateTransparentUnlitMaterial("M_EventHorizon", new Color(0.35f, 0.62f, 1.0f, 0.72f));
            Material slabMaterial = GetOrCreateLitMaterial("M_StargateSlab", new Color(0.30f, 0.29f, 0.27f), 0f, 0.2f);

            var root = new GameObject("Stargate_Mission");
            float centerHeight = RingRadius + RingThickness / 2f; // bas de l'anneau au niveau du sol
            var ring = new GameObject("Ring").transform;
            ring.SetParent(root.transform, false);
            ring.localPosition = new Vector3(0f, centerHeight, 0f);

            // Couverture lue par le scan de la grille (CoverProvider du parent du collider touché).
            Transform lowPart = CreateCoverGroup(ring, "RingLow", CoverLevel.Partial);
            Transform highPart = CreateCoverGroup(ring, "RingHigh", CoverLevel.Full);
            float segmentLength = 2f * Mathf.PI * RingRadius / RingSegments + 0.04f;
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i * 360f / RingSegments;
                Vector3 position = OnCircle(angle, RingRadius);
                bool isLow = centerHeight + position.y < LowRingTop;
                GameObject segment = CreateBox("Segment_" + i, isLow ? lowPart : highPart, position,
                    new Vector3(RingThickness, segmentLength, RingDepth), ringMaterial, withCollider: true);
                segment.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                // Piste intérieure (celle des symboles), plus sombre, sans collider.
                GameObject track = CreateBox("Track_" + i, ring, OnCircle(angle, RingRadius - 0.18f),
                    new Vector3(0.18f, segmentLength, RingDepth + 0.06f), trackMaterial, withCollider: false);
                track.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            }

            var chevrons = new Renderer[ChevronCount];
            for (int i = 0; i < ChevronCount; i++)
            {
                float angle = 90f + i * 360f / ChevronCount; // le premier en haut
                GameObject chevron = CreateBox("Chevron_" + (i + 1), ring, OnCircle(angle, RingRadius + RingThickness / 2f),
                    new Vector3(0.32f, 0.36f, RingDepth + 0.14f), chevronIdle, withCollider: false);
                chevron.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                chevrons[i] = chevron.GetComponent<Renderer>();
            }

            // Vortex : disque bleu translucide, sans collider (il ne bloque ni la vue ni le scan).
            GameObject horizon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            horizon.name = "EventHorizon";
            Object.DestroyImmediate(horizon.GetComponent<Collider>());
            horizon.transform.SetParent(ring, false);
            horizon.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float horizonDiameter = 2f * (RingRadius - RingThickness / 2f) + 0.05f;
            horizon.transform.localScale = new Vector3(horizonDiameter, 0.02f, horizonDiameter);
            var horizonRenderer = horizon.GetComponent<MeshRenderer>();
            horizonRenderer.sharedMaterial = horizonMaterial;
            horizonRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            horizonRenderer.receiveShadows = false;
            horizon.SetActive(false);

            // Dalle de pierre sous l'anneau, sans collider, assez fine pour ne pas changer la hauteur du sol.
            CreateBox("Slab", root.transform, new Vector3(0f, 0.02f, 0f), new Vector3(2f * MapLayout.GateHalfWidth + 1f, 0.04f, 1.2f),
                slabMaterial, withCollider: false);

            root.AddComponent<StargateView>().Configure(horizon, chevrons, chevronIdle, chevronLit);
            return SavePrefab(root, StargatePrefabPath, obstacleLayer);
        }

        /// <summary>DHD : socle de pierre (une case, couverture partielle) avec son pupitre incliné et son cristal rouge.</summary>
        internal static GameObject GetOrCreateDialDevicePrefab(int obstacleLayer)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(DialDevicePrefabPath);
            if (existing != null)
            {
                return existing;
            }

            Material stone = GetOrCreateLitMaterial("M_DialDevice", new Color(0.36f, 0.33f, 0.29f), 0.2f, 0.3f);
            Material panel = GetOrCreateLitMaterial("M_DialDevicePanel", new Color(0.30f, 0.30f, 0.32f), 0.6f, 0.45f);
            Material crystal = CombatTestSceneBuilder.GetOrCreateMaterial("M_DialDeviceCrystal",
                CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Unlit"), new Color(2.2f, 0.25f, 0.15f));

            var root = new GameObject("DialDevice");
            root.AddComponent<CoverProvider>().Configure(CoverLevel.Partial);
            CreateBox("Pedestal", root.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.55f, 0.9f, 0.55f), stone, withCollider: true);

            // Pupitre incliné vers celui qui compose l'adresse (à l'opposé de la porte : l'avant +Z regarde la porte).
            GameObject console = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            console.name = "Console";
            Object.DestroyImmediate(console.GetComponent<Collider>());
            console.transform.SetParent(root.transform, false);
            console.transform.localPosition = new Vector3(0f, 0.98f, 0f);
            console.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            console.transform.localScale = new Vector3(0.95f, 0.06f, 0.95f);
            console.GetComponent<Renderer>().sharedMaterial = panel;

            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "Crystal";
            Object.DestroyImmediate(dome.GetComponent<Collider>());
            dome.transform.SetParent(console.transform, false);
            dome.transform.localPosition = new Vector3(0f, 1f, 0f);
            dome.transform.localScale = new Vector3(0.3f, 2.5f, 0.3f);
            dome.GetComponent<Renderer>().sharedMaterial = crystal;

            return SavePrefab(root, DialDevicePrefabPath, obstacleLayer);
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        private static Vector3 OnCircle(float angleDegrees, float radius)
        {
            float radians = angleDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(radians) * radius, Mathf.Sin(radians) * radius, 0f);
        }

        private static Transform CreateCoverGroup(Transform parent, string name, CoverLevel cover)
        {
            var group = new GameObject(name);
            group.transform.SetParent(parent, false);
            group.AddComponent<CoverProvider>().Configure(cover);
            return group.transform;
        }

        internal static GameObject CreateBox(string name, Transform parent, Vector3 localPosition, Vector3 size, Material material, bool withCollider)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            if (!withCollider)
            {
                Object.DestroyImmediate(box.GetComponent<Collider>());
            }
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPosition;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }

        /// <summary>Matériau éclairé (URP Lit) avec son aspect métallique, créé s'il n'existe pas (un fichier existant est gardé).</summary>
        internal static Material GetOrCreateLitMaterial(string materialName, Color color, float metallic, float smoothness)
        {
            string path = MaterialsFolder + "/" + materialName + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                return material;
            }
            material = new Material(CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        internal static GameObject SavePrefab(GameObject root, string path, int layer)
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
            Debug.Log(LogPrefix + "Prefab créé : " + path);
            return prefab;
        }
    }
}
