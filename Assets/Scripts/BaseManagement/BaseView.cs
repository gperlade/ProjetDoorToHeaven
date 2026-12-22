using System.Collections.Generic;
using DoorToHeaven.Campaign;
using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>
    /// Présentation : construit la base en 3D au lancement de la scène, d'après la partie en cours
    /// (les salles viennent de la sauvegarde, elles ne sont donc pas posées à l'avance dans la scène).
    /// Un objet par étage ; seul l'étage regardé est affiché. Chaque emplacement mesure slotSize × slotSize mètres.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseView : MonoBehaviour
    {
        private const string LogPrefix = "[BaseView] ";
        private const string BuiltinFontName = "LegacyRuntime.ttf";

        [SerializeField] private CampaignSettings settings;
        [Tooltip("Pièces d'un emplacement (origine au coin de l'emplacement).")]
        [SerializeField] private GameObject rockPrefab;
        [SerializeField] private GameObject corridorPrefab;
        [SerializeField] private GameObject elevatorPrefab;
        [SerializeField] private GameObject stairsPrefab;
        [Tooltip("Côté d'un emplacement, en mètres.")]
        [SerializeField, Min(1f)] private float slotSize = 6f;
        [Tooltip("Écart de hauteur entre deux étages, en mètres.")]
        [SerializeField, Min(1f)] private float floorSpacing = 8f;
        [SerializeField] private float labelHeight = 3.2f;
        [SerializeField] private Color labelColor = new Color(0.95f, 0.97f, 1f);

        private readonly List<GameObject> floors = new List<GameObject>();
        private Material labelMaterial;
        private Material labelShadowMaterial;

        public bool IsBuilt { get; private set; }
        public int FloorCount => floors.Count;
        public float SlotSize => slotSize;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, GameObject rock, GameObject corridor, GameObject elevator, GameObject stairs)
        {
            settings = campaignSettings;
            rockPrefab = rock;
            corridorPrefab = corridor;
            elevatorPrefab = elevator;
            stairsPrefab = stairs;
        }

        /// <summary>Hauteur du sol d'un étage (l'étage 0, le plus haut, est à 0 ; les suivants sont plus bas).</summary>
        public float GetFloorHeight(int floor)
        {
            return -floor * floorSpacing;
        }

        /// <summary>Zone couverte par un étage, en mètres (x, z).</summary>
        public Rect GetFloorArea()
        {
            return new Rect(0f, 0f, BaseLayout.Width * slotSize, BaseLayout.Depth * slotSize);
        }

        /// <summary>Affiche cet étage et cache les autres.</summary>
        public void ShowFloor(int floor)
        {
            for (int i = 0; i < floors.Count; i++)
            {
                floors[i].SetActive(i == floor);
            }
        }

        private void Start()
        {
            Build();
        }

        /// <summary>Construit la base (une seule fois) d'après la partie en cours.</summary>
        public void Build()
        {
            if (IsBuilt)
            {
                return;
            }
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null)
            {
                Debug.LogError(LogPrefix + "Aucune partie en cours ou réglages manquants : la base n'est pas construite.", this);
                return;
            }

            Font font = Resources.GetBuiltinResource<Font>(BuiltinFontName);
            int floorCount = Mathf.Max(1, state.floorCount);
            for (int floor = 0; floor < floorCount; floor++)
            {
                var floorRoot = new GameObject("Floor_" + (floor + 1));
                floorRoot.transform.SetParent(transform, false);
                floorRoot.transform.localPosition = new Vector3(0f, GetFloorHeight(floor), 0f);
                floors.Add(floorRoot);
                BuildFloor(state, floor, floorRoot.transform, font);
            }
            IsBuilt = true;
        }

        private void BuildFloor(CampaignState state, int floor, Transform floorRoot, Font font)
        {
            // Circulation et roche, emplacement par emplacement.
            for (int x = 0; x < BaseLayout.Width; x++)
            {
                for (int z = 0; z < BaseLayout.Depth; z++)
                {
                    BaseSlotKind kind = BaseLayout.GetSlotKind(state.rooms, floor, x, z);
                    GameObject prefab = kind switch
                    {
                        BaseSlotKind.Rock => rockPrefab,
                        BaseSlotKind.Corridor => corridorPrefab,
                        BaseSlotKind.Elevator => elevatorPrefab,
                        BaseSlotKind.Stairs => stairsPrefab,
                        _ => null
                    };
                    if (prefab != null)
                    {
                        GameObject piece = Instantiate(prefab, floorRoot);
                        piece.name = $"{kind}_{x}_{z}";
                        piece.transform.localPosition = new Vector3(x * slotSize, 0f, z * slotSize);
                    }
                }
            }

            // Salles : intérieur, zone cliquable et nom.
            foreach (BaseRoomRecord room in state.rooms)
            {
                if (room == null || room.floor != floor)
                {
                    continue;
                }
                RoomData data = settings.FindRoom(room.type);
                if (data == null)
                {
                    Debug.LogWarning(LogPrefix + $"Fiche de salle manquante pour {room.type}.", this);
                    continue;
                }
                CreateRoom(room, data, floorRoot, font);
            }
        }

        /// <summary>Matériau des noms de salles : toujours dessiné par-dessus (jamais caché par un meuble ou un mur).</summary>
        private Material GetLabelMaterial(Font font, bool shadow)
        {
            ref Material material = ref shadow ? ref labelShadowMaterial : ref labelMaterial;
            if (material == null)
            {
                material = new Material(font.material) { name = shadow ? "RoomLabelShadow" : "RoomLabel" };
                material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                material.renderQueue = shadow ? 3999 : 4000;
            }
            return material;
        }

        private static void CreateLabelText(Transform parent, string objectName, string content, Font font, Color color, Vector3 offset, Material material)
        {
            var textObject = new GameObject(objectName);
            textObject.transform.SetParent(parent, false);
            textObject.transform.localPosition = offset;
            var text = textObject.AddComponent<TextMesh>();
            text.font = font;
            text.text = content;
            text.fontSize = 96;
            text.characterSize = 0.08f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            textObject.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void OnDestroy()
        {
            if (labelMaterial != null)
            {
                Destroy(labelMaterial);
            }
            if (labelShadowMaterial != null)
            {
                Destroy(labelShadowMaterial);
            }
        }

        private void CreateRoom(BaseRoomRecord room, RoomData data, Transform floorRoot, Font font)
        {
            Vector2Int size = room.Size;
            var root = new GameObject("Room_" + room.type);
            root.transform.SetParent(floorRoot, false);
            root.transform.localPosition = new Vector3(room.x * slotSize, 0f, room.z * slotSize);

            if (data.InteriorPrefab != null)
            {
                Instantiate(data.InteriorPrefab, root.transform).name = "Interior";
            }

            // Zone cliquable : toute la salle, jusqu'à hauteur des murs.
            var area = root.AddComponent<BoxCollider>();
            area.center = new Vector3(size.x * slotSize / 2f, 1f, size.y * slotSize / 2f);
            area.size = new Vector3(size.x * slotSize, 2f, size.y * slotSize);
            root.AddComponent<BaseRoomView>().Configure(room, data);

            if (font != null)
            {
                var label = new GameObject("Label");
                label.transform.SetParent(root.transform, false);
                label.transform.localPosition = new Vector3(size.x * slotSize / 2f, labelHeight, size.y * slotSize / 2f);
                label.AddComponent<FaceCamera>();
                string labelText = data.DisplayName.ToUpperInvariant();
                // Ombre sombre décalée, dessinée juste avant : le nom reste lisible sur un fond clair.
                CreateLabelText(label.transform, "Shadow", labelText, font, Color.black, new Vector3(0.05f, -0.05f, 0f), GetLabelMaterial(font, true));
                CreateLabelText(label.transform, "Text", labelText, font, labelColor, Vector3.zero, GetLabelMaterial(font, false));
            }
        }
    }
}
