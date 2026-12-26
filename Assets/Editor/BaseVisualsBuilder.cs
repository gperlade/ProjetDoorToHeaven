using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur : fiches des salles (Assets/Data/Rooms) et pièces 3D de la base (Assets/Prefabs/Base) :
    /// roche, couloir, ascenseur, escalier, et intérieur de chaque salle en formes simples (lits, râteliers, anneau de la porte…).
    /// Un fichier existant est gardé tel quel (il a peut-être été modifié à la main).
    /// Chaque pièce a son origine au coin de l'emplacement et s'étend vers +x et +z (emplacement de 6 m).
    /// </summary>
    internal static class BaseVisualsBuilder
    {
        private const string LogPrefix = "[BaseVisualsBuilder] ";
        private const string RoomsDataFolder = "Assets/Data/Rooms";
        private const string PrefabsFolder = "Assets/Prefabs/Base";
        private const float S = 6f;              // côté d'un emplacement
        private const float FloorTop = 0.2f;     // dessus des dalles
        private const float WallHeight = 1.2f;   // murs bas : on voit l'intérieur depuis la caméra
        private const float WallThickness = 0.3f;
        private const float DoorWidth = 2f;

        /// <summary>Pièces d'un emplacement, pour BaseView.</summary>
        internal struct SlotPrefabs
        {
            public GameObject Rock;
            public GameObject Corridor;
            public GameObject Elevator;
            public GameObject Stairs;
            public GameObject Excavated;
            public GameObject Site;
        }

        private sealed class Palette
        {
            public Material Rock, Concrete, Wall, Metal, DarkMetal, Olive, Mattress, Blanket, Medical, Screen, Glow, Gate, Horizon, Wood, Stripe;
        }

        private static Palette palette;

        /// <summary>Matériau du cadre de sélection d'une salle.</summary>
        internal static Material GetOrCreateSelectionMaterial()
        {
            return CombatTestSceneBuilder.GetOrCreateMaterial("M_Base_Selection",
                CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Unlit"), new Color(1f, 0.82f, 0.25f));
        }

        /// <summary>Matériaux de l'aperçu de construction : vert (possible) et rouge (impossible).</summary>
        internal static (Material valid, Material invalid) GetOrCreatePreviewMaterials()
        {
            Shader unlit = CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Unlit");
            return (CombatTestSceneBuilder.GetOrCreateMaterial("M_Base_PreviewValid", unlit, new Color(0.30f, 0.95f, 0.40f)),
                CombatTestSceneBuilder.GetOrCreateMaterial("M_Base_PreviewInvalid", unlit, new Color(0.95f, 0.25f, 0.20f)));
        }

        /// <summary>Matériau gris des salles désactivées faute d'énergie.</summary>
        internal static Material GetOrCreateDisabledMaterial()
        {
            return CombatTestSceneBuilder.GetOrCreateMaterial("M_Base_Disabled",
                CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Lit"), new Color(0.32f, 0.32f, 0.33f));
        }

        internal static SlotPrefabs GetOrCreateSlotPrefabs()
        {
            EnsureFolders();
            Palette colors = GetPalette();
            return new SlotPrefabs
            {
                Rock = GetOrCreatePrefab("Slot_Rock", root => Box(root, "Rock", new Vector3(S / 2f, 1.25f, S / 2f), new Vector3(S, 2.5f, S), colors.Rock)),
                Corridor = GetOrCreatePrefab("Slot_Corridor", root => BuildCorridor(root, colors)),
                Elevator = GetOrCreatePrefab("Slot_Elevator", root => BuildElevator(root, colors)),
                Stairs = GetOrCreatePrefab("Slot_Stairs", root => BuildStairs(root, colors)),
                Excavated = GetOrCreatePrefab("Slot_Excavated", root => BuildExcavated(root, colors)),
                Site = GetOrCreatePrefab("Slot_Site", root => BuildSite(root, colors))
            };
        }

        /// <summary>
        /// Les 7 fiches de salles (valeurs proposées le 2026-12-22, modifiables dans l'Inspector).
        /// Prix et durées de construction (étape 28) : caserne 150 000 $ / 5 j, armurerie 120 000 $ / 4 j,
        /// infirmerie 180 000 $ / 6 j, générateur 200 000 $ / 6 j ; la porte et le commandement ne se construisent pas.
        /// Entretien mensuel (étape 29) : caserne et armurerie 10 000 $, infirmerie 15 000 $, générateur 20 000 $,
        /// porte 50 000 $, commandement 25 000 $.
        /// Étape 35 : super-ordinateur 160 000 $ / 5 j, énergie −2, entretien 15 000 $ ; générateur porté à +14 (au lieu de +12)
        /// pour que la base de départ, avec son super-ordinateur, ait encore 1 point d'énergie libre (13 / 14).
        /// </summary>
        internal static RoomData[] GetOrCreateRooms()
        {
            EnsureFolders();
            Palette colors = GetPalette();
            return new[]
            {
                GetOrCreateRoom(RoomType.Barracks, "Caserne",
                    "Logement des soldats. Le nombre de lits limite le nombre de soldats de la base (recrutement).",
                    8, "lits", -2, 150000, 5, 10000, new Color(0.36f, 0.40f, 0.32f), root => BuildBarracks(root, colors)),
                GetOrCreateRoom(RoomType.Armory, "Armurerie",
                    "Stock des armes, armures et grenades. Les soldats y sont équipés avant une mission.",
                    0, string.Empty, -2, 120000, 4, 10000, new Color(0.42f, 0.36f, 0.30f), root => BuildArmory(root, colors)),
                GetOrCreateRoom(RoomType.Infirmary, "Infirmerie",
                    "Soins des soldats blessés au retour de mission.",
                    2, "lits", -2, 180000, 6, 15000, new Color(0.55f, 0.62f, 0.66f), root => BuildInfirmary(root, colors)),
                GetOrCreateRoom(RoomType.Generator, "Générateur",
                    "Produit l'énergie de la base. Chaque salle en consomme.",
                    0, string.Empty, 14, 200000, 6, 20000, new Color(0.40f, 0.34f, 0.22f), root => BuildGenerator(root, colors)),
                GetOrCreateRoom(RoomType.GateRoom, "Salle de la porte",
                    "La porte des étoiles : départ et retour des missions.",
                    0, string.Empty, -4, 0, 0, 50000, new Color(0.30f, 0.33f, 0.40f), root => BuildGateRoom(root, colors)),
                GetOrCreateRoom(RoomType.CommandCenter, "Salle de commandement",
                    "Composition des adresses, suivi des missions, rapports et budget.",
                    0, string.Empty, -1, 0, 0, 25000, new Color(0.25f, 0.32f, 0.38f), root => BuildCommandCenter(root, colors)),
                GetOrCreateRoom(RoomType.Supercomputer, "Super-ordinateur",
                    "Calcule de nouvelles adresses de la porte. Plusieurs super-ordinateurs calculent plus vite.",
                    0, string.Empty, -2, 160000, 5, 15000, new Color(0.20f, 0.24f, 0.30f), root => BuildSupercomputer(root, colors)),
                // Étape 46 (valeurs choisies par le développeur le 2026-12-24).
                GetOrCreateRoom(RoomType.Laboratory, "Laboratoire",
                    "Étudie les matériaux et les armes rapportés des missions. Les Scientifiques disponibles accélèrent le travail.",
                    0, string.Empty, -3, 180000, 6, 20000, new Color(0.45f, 0.55f, 0.58f), root => BuildLaboratory(root, colors)),
                GetOrCreateRoom(RoomType.TrainingCenter, "Entraînement",
                    "Programmes pour tous les soldats : équipes plus grandes, tir, endurance.",
                    0, string.Empty, -1, 125000, 5, 10000, new Color(0.38f, 0.33f, 0.24f), root => BuildTrainingCenter(root, colors)),
                // Étape 47.
                GetOrCreateRoom(RoomType.Workshop, "Atelier",
                    "Fabrique des armes, des protections et des grenades avec le naquadah et le trinium. Le laboratoire en trouve les plans.",
                    0, string.Empty, -2, 150000, 5, 15000, new Color(0.36f, 0.34f, 0.32f), root => BuildWorkshop(root, colors)),
                // Étape 72.
                GetOrCreateRoom(RoomType.SecurityPost, "Poste de sécurité",
                    "Quand la base est visée : date exacte de l'attaque, deux gardes de plus, et l'iris peut être fermé une fois sur une vague ennemie. "
                    + "Deux cellules : les ennemis capturés y sont interrogés.",
                    0, string.Empty, -1, 120000, 5, 10000, new Color(0.30f, 0.32f, 0.36f), root => BuildSecurityPost(root, colors))
            };
        }

        // ------------------------------------------------------------------
        // Fichiers
        // ------------------------------------------------------------------

        private static RoomData GetOrCreateRoom(RoomType type, string name, string description, int capacity, string capacityLabel,
            int energy, long buildCost, int buildDays, long upkeep, Color floorColor, Action<GameObject> buildInterior)
        {
            string path = RoomsDataFolder + "/Room_" + type + ".asset";
            var room = AssetDatabase.LoadAssetAtPath<RoomData>(path);
            Material floor = CombatTestSceneBuilder.GetOrCreateMaterial("M_Base_Floor_" + type,
                CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Lit"), floorColor);
            GameObject interior = GetOrCreatePrefab("Room_" + type, root =>
            {
                Vector2Int size = BaseLayout.GetRoomSize(type);
                BuildShell(root, size, floor, GetPalette());
                buildInterior(root);
            });

            if (room != null)
            {
                if (room.InteriorPrefab == null)
                {
                    room.SetInteriorPrefab(interior);
                    EditorUtility.SetDirty(room);
                }
                // Fiche créée avant l'étape 29 : on ajoute l'entretien mensuel (une valeur déjà réglée est gardée).
                if (room.Upkeep <= 0 && upkeep > 0)
                {
                    room.SetUpkeep(upkeep);
                    EditorUtility.SetDirty(room);
                }
                // Fiche créée avant l'étape 28 : on ajoute le prix de construction (un prix déjà réglé est gardé).
                if (room.BuildCost <= 0 && buildCost > 0)
                {
                    room.SetConstruction(buildCost, buildDays);
                    EditorUtility.SetDirty(room);
                }
                return room;
            }

            room = ScriptableObject.CreateInstance<RoomData>();
            room.Configure(type, name, description, capacity, capacityLabel, energy, floorColor, interior);
            room.SetConstruction(buildCost, buildDays);
            room.SetUpkeep(upkeep);
            AssetDatabase.CreateAsset(room, path);
            Debug.Log(LogPrefix + "Fiche de salle créée : " + path);
            return room;
        }

        private static GameObject GetOrCreatePrefab(string name, Action<GameObject> build)
        {
            string path = PrefabsFolder + "/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            var root = new GameObject(name);
            build(root);
            // Les clics sont captés par la zone de la salle (BaseView) : les formes n'ont pas de collider.
            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            if (prefab == null)
            {
                throw new InvalidOperationException("Impossible de créer le prefab " + path);
            }
            return prefab;
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder(RoomsDataFolder))
            {
                AssetDatabase.CreateFolder("Assets/Data", "Rooms");
            }
            if (!AssetDatabase.IsValidFolder(PrefabsFolder))
            {
                AssetDatabase.CreateFolder("Assets/Prefabs", "Base");
            }
        }

        private static Palette GetPalette()
        {
            if (palette != null && palette.Rock != null)
            {
                return palette;
            }
            Shader lit = CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Lit");
            Shader unlit = CombatTestSceneBuilder.FindShaderOrThrow("Universal Render Pipeline/Unlit");
            Material Lit(string name, Color color) => CombatTestSceneBuilder.GetOrCreateMaterial("M_Base_" + name, lit, color);
            palette = new Palette
            {
                Rock = Lit("Rock", new Color(0.21f, 0.19f, 0.17f)),
                Concrete = Lit("Concrete", new Color(0.46f, 0.47f, 0.49f)),
                Wall = Lit("Wall", new Color(0.64f, 0.65f, 0.67f)),
                Metal = Lit("Metal", new Color(0.38f, 0.41f, 0.45f)),
                DarkMetal = Lit("DarkMetal", new Color(0.14f, 0.15f, 0.17f)),
                Olive = Lit("Olive", new Color(0.30f, 0.34f, 0.22f)),
                Mattress = Lit("Mattress", new Color(0.86f, 0.86f, 0.82f)),
                Blanket = Lit("Blanket", new Color(0.24f, 0.32f, 0.22f)),
                Medical = Lit("Medical", new Color(0.93f, 0.95f, 0.96f)),
                Wood = Lit("Wood", new Color(0.40f, 0.29f, 0.19f)),
                // Écrans, lumières et horizon des événements : sans ombrage, pour qu'ils paraissent lumineux.
                Screen = CombatTestSceneBuilder.GetOrCreateMaterial("M_Base_Screen", unlit, new Color(0.30f, 0.70f, 1f)),
                Glow = CombatTestSceneBuilder.GetOrCreateMaterial("M_Base_Glow", unlit, new Color(1f, 0.62f, 0.22f)),
                Gate = Lit("Gate", new Color(0.46f, 0.46f, 0.48f)),
                Horizon = CombatTestSceneBuilder.GetOrCreateMaterial("M_Base_Horizon", unlit, new Color(0.38f, 0.66f, 1f)),
                Stripe = CombatTestSceneBuilder.GetOrCreateMaterial("M_Base_Stripe", unlit, new Color(0.85f, 0.70f, 0.20f))
            };
            return palette;
        }

        // ------------------------------------------------------------------
        // Formes
        // ------------------------------------------------------------------

        private static GameObject Box(GameObject parent, string name, Vector3 center, Vector3 size, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent.transform, false);
            box.transform.localPosition = center;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }

        private static GameObject Cylinder(GameObject parent, string name, Vector3 center, float diameter, float height, Material material)
        {
            GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = name;
            cylinder.transform.SetParent(parent.transform, false);
            cylinder.transform.localPosition = center;
            cylinder.transform.localScale = new Vector3(diameter, height / 2f, diameter); // le cylindre Unity fait 2 m de haut
            cylinder.GetComponent<Renderer>().sharedMaterial = material;
            return cylinder;
        }

        private static void Slab(GameObject root, float width, float depth, Material material)
        {
            Box(root, "Floor", new Vector3(width / 2f, FloorTop / 2f, depth / 2f), new Vector3(width, FloorTop, depth), material);
        }

        /// <summary>Sol coloré et murs bas, avec une ouverture au milieu des côtés nord et sud (vers le couloir).</summary>
        private static void BuildShell(GameObject root, Vector2Int size, Material floor, Palette colors)
        {
            float width = size.x * S;
            float depth = size.y * S;
            Slab(root, width, depth, floor);
            float y = FloorTop + WallHeight / 2f;
            float half = WallThickness / 2f;
            // Côtés est et ouest : murs pleins.
            Box(root, "Wall_W", new Vector3(half, y, depth / 2f), new Vector3(WallThickness, WallHeight, depth), colors.Wall);
            Box(root, "Wall_E", new Vector3(width - half, y, depth / 2f), new Vector3(WallThickness, WallHeight, depth), colors.Wall);
            // Côtés sud et nord : deux morceaux de part et d'autre de la porte.
            float piece = (width - DoorWidth) / 2f;
            foreach ((string side, float z) in new[] { ("S", half), ("N", depth - half) })
            {
                Box(root, "Wall_" + side + "1", new Vector3(piece / 2f, y, z), new Vector3(piece, WallHeight, WallThickness), colors.Wall);
                Box(root, "Wall_" + side + "2", new Vector3(width - piece / 2f, y, z), new Vector3(piece, WallHeight, WallThickness), colors.Wall);
            }
        }

        private static void BuildCorridor(GameObject root, Palette colors)
        {
            Slab(root, S, S, colors.Concrete);
            Box(root, "Stripe_S", new Vector3(S / 2f, FloorTop + 0.01f, 1.2f), new Vector3(S, 0.02f, 0.12f), colors.Stripe);
            Box(root, "Stripe_N", new Vector3(S / 2f, FloorTop + 0.01f, S - 1.2f), new Vector3(S, 0.02f, 0.12f), colors.Stripe);
            Box(root, "Lamp", new Vector3(S / 2f, 2.6f, S / 2f), new Vector3(1.6f, 0.08f, 0.3f), colors.Glow);
        }

        /// <summary>Emplacement creusé, encore vide : sol de roche brute, gravats dans les coins, bord de roche bas.</summary>
        private static void BuildExcavated(GameObject root, Palette colors)
        {
            Box(root, "Ground", new Vector3(S / 2f, 0.05f, S / 2f), new Vector3(S, 0.1f, S), colors.Rock);
            foreach ((float x, float z, float size) in new[] { (0.8f, 0.9f, 0.9f), (5.1f, 0.7f, 0.6f), (5.2f, 5.0f, 1.0f), (1.0f, 5.2f, 0.5f), (1.6f, 1.5f, 0.4f) })
            {
                GameObject rubble = Box(root, "Rubble", new Vector3(x, size / 2f, z), new Vector3(size, size, size * 0.8f), colors.Rock);
                rubble.transform.localRotation = Quaternion.Euler(0f, x * 40f, 12f);
            }
            // Projecteur de chantier : on voit que l'emplacement est prêt.
            Box(root, "LightPost", new Vector3(0.4f, 1f, 3f), new Vector3(0.12f, 2f, 0.12f), colors.DarkMetal);
            Box(root, "LightLamp", new Vector3(0.55f, 2f, 3f), new Vector3(0.3f, 0.2f, 0.4f), colors.Glow);
        }

        /// <summary>Chantier en cours : dalle, bordure jaune et noire, échafaudage, caisses et projecteur.</summary>
        private static void BuildSite(GameObject root, Palette colors)
        {
            Box(root, "Ground", new Vector3(S / 2f, 0.05f, S / 2f), new Vector3(S, 0.1f, S), colors.Concrete);
            // Bordure de balisage : alternance jaune / noir.
            const int segments = 6;
            float segment = S / segments;
            for (int i = 0; i < segments; i++)
            {
                Material color = i % 2 == 0 ? colors.Stripe : colors.DarkMetal;
                float offset = segment * (i + 0.5f);
                Box(root, "Barrier_S" + i, new Vector3(offset, 0.5f, 0.15f), new Vector3(segment, 0.15f, 0.08f), color);
                Box(root, "Barrier_N" + i, new Vector3(offset, 0.5f, S - 0.15f), new Vector3(segment, 0.15f, 0.08f), color);
                Box(root, "Barrier_W" + i, new Vector3(0.15f, 0.5f, offset), new Vector3(0.08f, 0.15f, segment), color);
                Box(root, "Barrier_E" + i, new Vector3(S - 0.15f, 0.5f, offset), new Vector3(0.08f, 0.15f, segment), color);
            }
            // Échafaudage : 4 poteaux et 2 planchers.
            foreach ((float x, float z) in new[] { (1.5f, 1.5f), (4.5f, 1.5f), (1.5f, 4.5f), (4.5f, 4.5f) })
            {
                Box(root, "ScaffoldPost", new Vector3(x, 1.25f, z), new Vector3(0.1f, 2.5f, 0.1f), colors.Metal);
            }
            Box(root, "ScaffoldDeck", new Vector3(3f, 1.2f, 3f), new Vector3(3.1f, 0.08f, 3.1f), colors.Wood);
            Box(root, "ScaffoldTop", new Vector3(3f, 2.4f, 3f), new Vector3(3.1f, 0.08f, 3.1f), colors.Wood);
            Box(root, "Crate1", new Vector3(0.9f, 0.35f, 4.9f), new Vector3(0.7f, 0.6f, 0.7f), colors.Olive);
            Box(root, "Crate2", new Vector3(5.0f, 0.35f, 1.0f), new Vector3(0.8f, 0.6f, 0.6f), colors.Olive);
            Box(root, "WarningLight", new Vector3(1.5f, 2.6f, 1.5f), new Vector3(0.3f, 0.3f, 0.3f), colors.Glow); // dans un coin : pas derrière le texte du chantier
        }

        private static void BuildElevator(GameObject root, Palette colors)
        {
            Slab(root, S, S, colors.Concrete);
            const float shaft = 3.4f;
            float min = (S - shaft) / 2f;
            float max = min + shaft;
            foreach ((float x, float z) in new[] { (min, min), (min, max), (max, min), (max, max) })
            {
                Box(root, "Post", new Vector3(x, 1.7f, z), new Vector3(0.3f, 3.4f, 0.3f), colors.DarkMetal);
            }
            Box(root, "Cabin", new Vector3(S / 2f, FloorTop + 1.2f, S / 2f), new Vector3(2.8f, 2.4f, 2.8f), colors.Metal);
            Box(root, "Door", new Vector3(S / 2f, FloorTop + 1.1f, S / 2f - 1.42f), new Vector3(1.4f, 2.1f, 0.04f), colors.DarkMetal);
            Box(root, "Light", new Vector3(S / 2f, FloorTop + 2.5f, S / 2f - 1.44f), new Vector3(0.5f, 0.12f, 0.04f), colors.Glow);
        }

        private static void BuildStairs(GameObject root, Palette colors)
        {
            Slab(root, S, S, colors.Concrete);
            const int steps = 10;
            const float stepDepth = 0.4f;
            const float stepHeight = 0.28f;
            for (int i = 0; i < steps; i++)
            {
                float height = (i + 1) * stepHeight;
                Box(root, "Step_" + i, new Vector3(1f + i * stepDepth + stepDepth / 2f, FloorTop + height / 2f, S / 2f),
                    new Vector3(stepDepth, height, 2f), colors.Concrete);
            }
            float length = steps * stepDepth;
            Box(root, "Rail_S", new Vector3(1f + length / 2f, FloorTop + steps * stepHeight / 2f + 0.9f, S / 2f - 1.05f),
                new Vector3(length, 0.06f, 0.06f), colors.Stripe).transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(stepHeight, stepDepth) * Mathf.Rad2Deg);
            Box(root, "Rail_N", new Vector3(1f + length / 2f, FloorTop + steps * stepHeight / 2f + 0.9f, S / 2f + 1.05f),
                new Vector3(length, 0.06f, 0.06f), colors.Stripe).transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(stepHeight, stepDepth) * Mathf.Rad2Deg);
        }

        // ------------------------------------------------------------------
        // Intérieurs (6 × 6 m par emplacement)
        // ------------------------------------------------------------------

        private static void BuildBarracks(GameObject root, Palette colors)
        {
            // 4 lits superposés = 8 lits.
            foreach ((float x, float z) in new[] { (1.1f, 1.7f), (4.9f, 1.7f), (1.1f, 4.3f), (4.9f, 4.3f) })
            {
                var bunk = new GameObject("Bunk");
                bunk.transform.SetParent(root.transform, false);
                bunk.transform.localPosition = new Vector3(x, FloorTop, z);
                foreach ((float dx, float dz) in new[] { (-0.45f, -1f), (0.45f, -1f), (-0.45f, 1f), (0.45f, 1f) })
                {
                    Box(bunk, "Post", new Vector3(dx, 0.9f, dz), new Vector3(0.06f, 1.8f, 0.06f), colors.DarkMetal);
                }
                foreach (float level in new[] { 0.45f, 1.35f })
                {
                    Box(bunk, "Mattress", new Vector3(0f, level, 0f), new Vector3(0.9f, 0.16f, 2f), colors.Mattress);
                    Box(bunk, "Blanket", new Vector3(0f, level + 0.09f, 0.25f), new Vector3(0.92f, 0.04f, 1.4f), colors.Blanket);
                }
            }
            // Casiers contre le mur ouest.
            Box(root, "Lockers", new Vector3(0.55f, FloorTop + 0.9f, 3f), new Vector3(0.5f, 1.8f, 1.6f), colors.Olive);
        }

        private static void BuildArmory(GameObject root, Palette colors)
        {
            for (int i = 0; i < 3; i++)
            {
                float z = 1.4f + i * 1.6f;
                Box(root, "Rack_" + i, new Vector3(0.6f, FloorTop + 0.8f, z), new Vector3(0.35f, 1.6f, 1.2f), colors.DarkMetal);
                for (int w = 0; w < 4; w++)
                {
                    Box(root, "Rifle", new Vector3(0.82f, FloorTop + 0.85f, z - 0.45f + w * 0.3f), new Vector3(0.06f, 1.1f, 0.12f), colors.Metal);
                }
            }
            Box(root, "Workbench", new Vector3(3.4f, FloorTop + 0.45f, 3f), new Vector3(1.2f, 0.9f, 2.4f), colors.Wood);
            foreach ((float x, float z) in new[] { (5.1f, 1.2f), (5.1f, 2.0f), (5.1f, 4.6f), (4.3f, 4.8f) })
            {
                Box(root, "AmmoCrate", new Vector3(x, FloorTop + 0.3f, z), new Vector3(0.7f, 0.6f, 0.6f), colors.Olive);
            }
        }

        private static void BuildInfirmary(GameObject root, Palette colors)
        {
            foreach (float x in new[] { 1.6f, 4.4f })
            {
                Box(root, "Bed", new Vector3(x, FloorTop + 0.35f, 2.6f), new Vector3(1f, 0.7f, 2.1f), colors.Medical);
                Box(root, "Sheet", new Vector3(x, FloorTop + 0.72f, 2.9f), new Vector3(1.02f, 0.05f, 1.4f), colors.Screen);
                Box(root, "Monitor", new Vector3(x + 0.8f, FloorTop + 1.2f, 1.6f), new Vector3(0.1f, 2.4f, 0.1f), colors.DarkMetal);
                Box(root, "Screen", new Vector3(x + 0.8f, FloorTop + 2f, 1.6f), new Vector3(0.5f, 0.35f, 0.08f), colors.Screen);
            }
            Box(root, "Cabinets", new Vector3(3f, FloorTop + 0.9f, 5.4f), new Vector3(3.6f, 1.8f, 0.5f), colors.Medical);
        }

        private static void BuildGenerator(GameObject root, Palette colors)
        {
            Cylinder(root, "Reactor", new Vector3(3f, FloorTop + 1.3f, 3f), 2.4f, 2.6f, colors.Metal);
            Cylinder(root, "Core", new Vector3(3f, FloorTop + 1.3f, 3f), 2.5f, 0.5f, colors.Glow);
            Cylinder(root, "Cap", new Vector3(3f, FloorTop + 2.7f, 3f), 1.6f, 0.3f, colors.DarkMetal);
            foreach ((float x, float z, float length, bool alongX) in new[] { (1.0f, 3f, 1.6f, true), (5.0f, 3f, 1.6f, true), (3f, 1.0f, 1.6f, false) })
            {
                Box(root, "Pipe", new Vector3(x, FloorTop + 0.6f, z), alongX ? new Vector3(length, 0.3f, 0.3f) : new Vector3(0.3f, 0.3f, length), colors.DarkMetal);
            }
            Box(root, "ControlPanel", new Vector3(3f, FloorTop + 0.6f, 5.3f), new Vector3(2.2f, 1.2f, 0.5f), colors.DarkMetal);
            Box(root, "PanelScreen", new Vector3(3f, FloorTop + 1.0f, 5.04f), new Vector3(1.6f, 0.4f, 0.04f), colors.Screen);
        }

        private static void BuildGateRoom(GameObject root, Palette colors)
        {
            // Salle de 12 × 12 m : la porte au nord, une rampe qui y monte depuis le sud.
            const float centerX = 6f;
            const float gateZ = 8.6f;
            const float radius = 2.3f;
            const float centerY = FloorTop + 0.6f + radius + 0.3f;
            const int segments = 28;

            var gate = new GameObject("Stargate");
            gate.transform.SetParent(root.transform, false);
            gate.transform.localPosition = new Vector3(centerX, centerY, gateZ);
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                var position = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                GameObject segment = Box(gate, "Ring_" + i, position, new Vector3(0.55f, 2f * Mathf.PI * radius / segments + 0.05f, 0.5f), colors.Gate);
                segment.transform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);
            }
            for (int i = 0; i < 9; i++)
            {
                float angle = Mathf.PI / 2f + i * Mathf.PI * 2f / 9f;
                var position = new Vector3(Mathf.Cos(angle) * (radius + 0.3f), Mathf.Sin(angle) * (radius + 0.3f), 0f);
                GameObject chevron = Box(gate, "Chevron_" + i, position, new Vector3(0.3f, 0.3f, 0.56f), colors.Glow);
                chevron.transform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);
            }
            GameObject horizon = Cylinder(gate, "EventHorizon", Vector3.zero, radius * 2f - 0.4f, 0.06f, colors.Horizon);
            horizon.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Socle et rampe.
            Box(root, "GateBase", new Vector3(centerX, FloorTop + 0.3f, gateZ), new Vector3(6f, 0.6f, 1.6f), colors.Concrete);
            GameObject ramp = Box(root, "Ramp", new Vector3(centerX, FloorTop + 0.3f, 5.5f), new Vector3(3f, 0.12f, 4.6f), colors.Metal);
            ramp.transform.localRotation = Quaternion.Euler(-7.5f, 0f, 0f);
            Box(root, "RampRail_W", new Vector3(centerX - 1.5f, FloorTop + 0.9f, 5.5f), new Vector3(0.06f, 0.06f, 4.6f), colors.Stripe).transform.localRotation = Quaternion.Euler(-7.5f, 0f, 0f);
            Box(root, "RampRail_E", new Vector3(centerX + 1.5f, FloorTop + 0.9f, 5.5f), new Vector3(0.06f, 0.06f, 4.6f), colors.Stripe).transform.localRotation = Quaternion.Euler(-7.5f, 0f, 0f);
            // Projecteurs aux coins.
            foreach ((float x, float z) in new[] { (1f, 1f), (11f, 1f), (1f, 11f), (11f, 11f) })
            {
                Box(root, "Floodlight", new Vector3(x, FloorTop + 1f, z), new Vector3(0.4f, 2f, 0.4f), colors.DarkMetal);
                Box(root, "FloodlightLamp", new Vector3(x, FloorTop + 2.05f, z), new Vector3(0.6f, 0.2f, 0.6f), colors.Glow);
            }
        }

        /// <summary>Salle de 6 × 6 m : deux rangées de baies de calcul de part et d'autre de l'allée qui relie les deux portes.</summary>
        private static void BuildSupercomputer(GameObject root, Palette colors)
        {
            foreach ((float x, float innerFace) in new[] { (1.3f, 1.77f), (4.7f, 4.23f) })
            {
                for (int i = 0; i < 3; i++)
                {
                    float z = 1.5f + i * 1.5f;
                    Box(root, "Rack", new Vector3(x, FloorTop + 1.0f, z), new Vector3(0.9f, 2.0f, 1.2f), colors.DarkMetal);
                    // Voyants lumineux sur la face qui donne sur l'allée.
                    for (int light = 0; light < 4; light++)
                    {
                        Box(root, "RackLights", new Vector3(innerFace, FloorTop + 0.5f + light * 0.4f, z), new Vector3(0.04f, 0.08f, 0.9f),
                            light % 2 == 0 ? colors.Screen : colors.Glow);
                    }
                }
                Box(root, "CableTray", new Vector3(x, FloorTop + 2.1f, 3f), new Vector3(0.5f, 0.12f, 4.4f), colors.Metal);
            }
        }

        /// <summary>Laboratoire de 6 × 6 m : paillasses le long des murs, échantillon lumineux sous une cloche au centre, écrans.</summary>
        private static void BuildLaboratory(GameObject root, Palette colors)
        {
            foreach ((float x, float inner) in new[] { (0.85f, 1.2f), (5.15f, 4.8f) })
            {
                Box(root, "Bench", new Vector3(x, FloorTop + 0.45f, 3f), new Vector3(0.9f, 0.9f, 4.2f), colors.Medical);
                for (int i = 0; i < 3; i++)
                {
                    float z = 1.6f + i * 1.4f;
                    Box(root, "Screen", new Vector3(x, FloorTop + 1.2f, z), new Vector3(0.08f, 0.5f, 0.8f), colors.Screen);
                    Cylinder(root, "Flask", new Vector3(inner, FloorTop + 1.02f, z + 0.6f), 0.16f, 0.24f, i == 1 ? colors.Glow : colors.Horizon);
                }
            }
            Cylinder(root, "Pedestal", new Vector3(3f, FloorTop + 0.4f, 3f), 1.1f, 0.8f, colors.DarkMetal);
            Box(root, "Sample", new Vector3(3f, FloorTop + 1.15f, 3f), new Vector3(0.35f, 0.5f, 0.35f), colors.Glow).transform.localRotation = Quaternion.Euler(20f, 35f, 15f);
            foreach ((float x, float z) in new[] { (2.55f, 2.55f), (3.45f, 2.55f), (2.55f, 3.45f), (3.45f, 3.45f) })
            {
                Box(root, "CasePost", new Vector3(x, FloorTop + 1.3f, z), new Vector3(0.06f, 1f, 0.06f), colors.Metal);
            }
            Box(root, "CaseTop", new Vector3(3f, FloorTop + 1.82f, 3f), new Vector3(1f, 0.06f, 1f), colors.Metal);
        }

        /// <summary>Centre d'entraînement de 6 × 6 m : pas de tir avec cibles au fond, tapis, sac de frappe et haltères.</summary>
        private static void BuildTrainingCenter(GameObject root, Palette colors)
        {
            for (int i = 0; i < 3; i++)
            {
                float z = 1.4f + i * 1.6f;
                Box(root, "Lane", new Vector3(1.3f, FloorTop + 0.5f, z + 0.7f), new Vector3(1.4f, 1f, 0.08f), colors.Olive);
                Box(root, "Target", new Vector3(0.45f, FloorTop + 0.95f, z), new Vector3(0.06f, 1.1f, 0.6f), colors.Mattress);
                Cylinder(root, "TargetCenter", new Vector3(0.5f, FloorTop + 1.1f, z), 0.24f, 0.05f, colors.Glow).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            Box(root, "Mat", new Vector3(4.4f, FloorTop + 0.04f, 3.9f), new Vector3(2.4f, 0.08f, 2.4f), colors.Blanket);
            Box(root, "BagPost", new Vector3(4.9f, FloorTop + 1.2f, 1.2f), new Vector3(0.1f, 2.4f, 0.1f), colors.DarkMetal);
            Box(root, "BagArm", new Vector3(4.5f, FloorTop + 2.35f, 1.2f), new Vector3(0.9f, 0.1f, 0.1f), colors.DarkMetal);
            Cylinder(root, "Bag", new Vector3(4.1f, FloorTop + 1.4f, 1.2f), 0.45f, 1.3f, colors.Wood);
            Box(root, "WeightRack", new Vector3(5.35f, FloorTop + 0.4f, 2.4f), new Vector3(0.4f, 0.8f, 1.2f), colors.Metal);
        }

        /// <summary>Atelier de 6 × 6 m : établis, machine-outil, presse et étagère de pièces.</summary>
        private static void BuildWorkshop(GameObject root, Palette colors)
        {
            Box(root, "Bench", new Vector3(0.9f, FloorTop + 0.45f, 3f), new Vector3(1f, 0.9f, 4.2f), colors.Wood);
            for (int i = 0; i < 3; i++)
            {
                Box(root, "Part", new Vector3(0.9f, FloorTop + 1f, 1.5f + i * 1.4f), new Vector3(0.5f, 0.2f, 0.7f), i == 1 ? colors.Glow : colors.Metal);
            }
            Box(root, "MachineBase", new Vector3(3.2f, FloorTop + 0.5f, 4.4f), new Vector3(1.6f, 1f, 1.1f), colors.DarkMetal);
            Box(root, "MachineHead", new Vector3(3.2f, FloorTop + 1.7f, 4.7f), new Vector3(0.9f, 1.2f, 0.5f), colors.Metal);
            Cylinder(root, "Drill", new Vector3(3.2f, FloorTop + 1.2f, 4.3f), 0.16f, 0.5f, colors.Glow);
            Box(root, "Press", new Vector3(3.1f, FloorTop + 0.7f, 1.4f), new Vector3(1.2f, 1.4f, 0.9f), colors.Olive);
            for (int i = 0; i < 3; i++)
            {
                Box(root, "Shelf", new Vector3(5.4f, FloorTop + 0.4f + i * 0.6f, 3f), new Vector3(0.6f, 0.08f, 3.8f), colors.Metal);
                Box(root, "Crate", new Vector3(5.4f, FloorTop + 0.62f + i * 0.6f, 1.9f + i * 0.9f), new Vector3(0.5f, 0.35f, 0.8f), colors.Olive);
            }
        }

        /// <summary>Poste de sécurité de 6 × 6 m : mur d'écrans et son pupitre, râtelier d'armes, casiers des gardes.</summary>
        private static void BuildSecurityPost(GameObject root, Palette colors)
        {
            Box(root, "Desk", new Vector3(3f, FloorTop + 0.45f, 4.1f), new Vector3(3.6f, 0.9f, 0.8f), colors.Metal);
            Box(root, "ScreenWall", new Vector3(3f, FloorTop + 1.25f, 5.45f), new Vector3(4.2f, 2.3f, 0.12f), colors.DarkMetal);
            for (int i = 0; i < 8; i++)
            {
                Box(root, "Screen", new Vector3(1.5f + i % 4, FloorTop + (i < 4 ? 0.95f : 1.75f), 5.36f), new Vector3(0.85f, 0.65f, 0.06f), i == 5 ? colors.Glow : colors.Screen);
            }
            Box(root, "Chair", new Vector3(2.2f, FloorTop + 0.3f, 3.2f), new Vector3(0.5f, 0.6f, 0.5f), colors.Olive);
            Box(root, "Chair", new Vector3(3.8f, FloorTop + 0.3f, 3.2f), new Vector3(0.5f, 0.6f, 0.5f), colors.Olive);
            Box(root, "Rack", new Vector3(0.5f, FloorTop + 0.8f, 2.2f), new Vector3(0.3f, 1.6f, 2.4f), colors.Wood);
            for (int i = 0; i < 5; i++)
            {
                Box(root, "Rifle", new Vector3(0.72f, FloorTop + 0.85f, 1.3f + i * 0.45f), new Vector3(0.08f, 1.1f, 0.12f), colors.DarkMetal);
                Box(root, "Locker", new Vector3(5.45f, FloorTop + 0.95f, 0.9f + i * 0.62f), new Vector3(0.5f, 1.9f, 0.56f), i % 2 == 0 ? colors.Olive : colors.Metal);
            }
        }

        private static void BuildCommandCenter(GameObject root, Palette colors)
        {
            // Salle de 12 × 6 m : postes de contrôle à l'ouest, table de briefing à l'est.
            for (int i = 0; i < 3; i++)
            {
                float z = 1.4f + i * 1.6f;
                Box(root, "Desk_" + i, new Vector3(2.4f, FloorTop + 0.4f, z), new Vector3(3.2f, 0.8f, 0.8f), colors.DarkMetal);
                for (int s = 0; s < 3; s++)
                {
                    Box(root, "Screen", new Vector3(1.4f + s * 1f, FloorTop + 1.05f, z + 0.25f), new Vector3(0.8f, 0.5f, 0.06f), colors.Screen);
                }
            }
            Box(root, "BriefingTable", new Vector3(8.6f, FloorTop + 0.4f, 3f), new Vector3(3.6f, 0.8f, 1.6f), colors.Wood);
            for (int i = 0; i < 4; i++)
            {
                Box(root, "Chair", new Vector3(7.4f + i * 0.8f, FloorTop + 0.25f, 1.7f), new Vector3(0.5f, 0.5f, 0.5f), colors.Metal);
                Box(root, "Chair", new Vector3(7.4f + i * 0.8f, FloorTop + 0.25f, 4.3f), new Vector3(0.5f, 0.5f, 0.5f), colors.Metal);
            }
            Box(root, "WallScreen", new Vector3(11.5f, FloorTop + 1.5f, 3f), new Vector3(0.08f, 1.4f, 2.6f), colors.Screen);
        }
    }
}
