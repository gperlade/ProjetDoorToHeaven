using System.Collections.Generic;
using DoorToHeaven.Campaign;
using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>
    /// Présentation : construit la base en 3D au lancement de la scène, d'après la partie en cours
    /// (les salles viennent de la sauvegarde, elles ne sont donc pas posées à l'avance dans la scène).
    /// Un objet par étage ; seul l'étage regardé est affiché. Chaque emplacement mesure slotSize × slotSize mètres.
    /// Après une construction, Rebuild() reconstruit tout (la base est petite : 3 × 40 emplacements).
    /// Les chantiers sont affichés avec leur nom et le temps restant (RefreshProjectLabels).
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
        [Tooltip("Emplacement creusé, encore vide.")]
        [SerializeField] private GameObject excavatedPrefab;
        [Tooltip("Chantier en cours (un par emplacement couvert).")]
        [SerializeField] private GameObject sitePrefab;
        [Tooltip("Matériau gris des salles désactivées faute d'énergie.")]
        [SerializeField] private Material disabledMaterial;
        [SerializeField] private Color disabledLabelColor = new Color(0.55f, 0.55f, 0.55f);
        [Tooltip("Hauteur des blocs de roche, en mètres (le survol vise leur dessus).")]
        [SerializeField, Min(0f)] private float rockHeight = 2.5f;
        [Tooltip("Côté d'un emplacement, en mètres.")]
        [SerializeField, Min(1f)] private float slotSize = 6f;
        [Tooltip("Écart de hauteur entre deux étages, en mètres.")]
        [SerializeField, Min(1f)] private float floorSpacing = 8f;
        [SerializeField] private float labelHeight = 3.2f;
        [SerializeField] private Color labelColor = new Color(0.95f, 0.97f, 1f);
        [SerializeField] private Color siteLabelColor = new Color(1f, 0.80f, 0.30f);

        private readonly List<GameObject> floors = new List<GameObject>();
        private Material labelMaterial;
        private Material labelShadowMaterial;
        private Font labelFont;
        private int shownFloor;

        /// <summary>Texte d'un chantier, mis à jour quand le temps passe.</summary>
        private readonly struct ProjectLabel
        {
            public ProjectLabel(BaseProject project, BaseLabel label)
            {
                Project = project;
                Label = label;
            }

            public BaseProject Project { get; }
            public BaseLabel Label { get; }
        }

        private readonly List<ProjectLabel> projectLabels = new List<ProjectLabel>();
        private readonly List<BaseRoomRecord> disabledRooms = new List<BaseRoomRecord>();

        public bool IsBuilt { get; private set; }
        public int FloorCount => floors.Count;
        public float SlotSize => slotSize;
        public float RockHeight => rockHeight;
        public int ShownFloor => shownFloor;

        /// <summary>Prévient juste avant que les objets de la base soient détruits pour être reconstruits.</summary>
        public event System.Action Rebuilding;

        /// <summary>Prévient que la base vient d'être reconstruite.</summary>
        public event System.Action Rebuilt;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, GameObject rock, GameObject corridor, GameObject elevator, GameObject stairs,
            GameObject excavated, GameObject site, Material disabled)
        {
            disabledMaterial = disabled;
            excavatedPrefab = excavated;
            sitePrefab = site;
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
            shownFloor = floor;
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
            CampaignRules.EnsureBaseLayout(state);

            // Salles arrêtées faute d'énergie (calculées à chaque construction de la base : elles ne changent qu'avec les salles).
            BaseRules.GetDisabledRooms(state.facility.rooms, settings.FindRoom, disabledRooms);
            int floorCount = Mathf.Max(1, state.facility.floorCount);
            for (int floor = 0; floor < floorCount; floor++)
            {
                var floorRoot = new GameObject("Floor_" + (floor + 1));
                floorRoot.transform.SetParent(transform, false);
                floorRoot.transform.localPosition = new Vector3(0f, GetFloorHeight(floor), 0f);
                floors.Add(floorRoot);
                BuildFloor(state.facility, floor, floorRoot.transform);
            }
            IsBuilt = true;
        }

        /// <summary>Salle affichée d'une salle sauvegardée (null : pas construite).</summary>
        public BaseRoomView FindRoom(BaseRoomRecord room)
        {
            foreach (GameObject floor in floors)
            {
                foreach (BaseRoomView view in floor.GetComponentsInChildren<BaseRoomView>(true)) // l'étage peut être caché
                {
                    if (view.Room == room)
                    {
                        return view;
                    }
                }
            }
            return null;
        }

        /// <summary>Reconstruit toute la base (après un chantier lancé, terminé ou une démolition), en gardant l'étage regardé.</summary>
        public void Rebuild()
        {
            Rebuilding?.Invoke();
            foreach (GameObject floor in floors)
            {
                if (floor == null)
                {
                    continue;
                }
                floor.SetActive(false); // caché tout de suite : Destroy n'agit qu'à la fin de l'image
                if (Application.isPlaying)
                {
                    Destroy(floor);
                }
                else
                {
                    DestroyImmediate(floor);
                }
            }
            floors.Clear();
            projectLabels.Clear();
            IsBuilt = false;
            int floorToShow = shownFloor;
            Build();
            if (IsBuilt)
            {
                ShowFloor(BaseLayout.ClampFloor(floorToShow, floors.Count));
            }
            Rebuilt?.Invoke();
        }

        /// <summary>Met à jour le temps restant affiché au-dessus des chantiers.</summary>
        public void RefreshProjectLabels()
        {
            foreach (ProjectLabel label in projectLabels)
            {
                if (label.Label != null)
                {
                    label.Label.SetText(FormatProjectLabel(label.Project));
                }
            }
        }

        /// <summary>« CASERNE\n3 j 4 h » : nom du chantier et temps restant.</summary>
        public string FormatProjectLabel(BaseProject project)
        {
            return GetProjectName(project).ToUpperInvariant() + "\n" + BaseConstruction.FormatDuration(project.hoursRemaining);
        }

        /// <summary>Nom d'un chantier : « Creusement », « Couloir » ou le nom de la salle.</summary>
        public string GetProjectName(BaseProject project)
        {
            if (project == null)
            {
                return string.Empty;
            }
            switch (project.kind)
            {
                case ProjectKind.Dig: return "Creusement";
                case ProjectKind.Corridor: return "Couloir";
                case ProjectKind.Demolish:
                    RoomData demolished = settings != null ? settings.FindRoom(project.roomType) : null;
                    return "Démolition : " + (demolished != null ? demolished.DisplayName : project.roomType.ToString());
                default:
                    RoomData data = settings != null ? settings.FindRoom(project.roomType) : null;
                    return data != null ? data.DisplayName : project.roomType.ToString();
            }
        }

        private void BuildFloor(BaseFacility facility, int floor, Transform floorRoot)
        {
            // Circulation, roche, emplacements creusés et chantiers, emplacement par emplacement.
            for (int x = 0; x < BaseLayout.Width; x++)
            {
                for (int z = 0; z < BaseLayout.Depth; z++)
                {
                    BaseSlotKind kind = BaseLayout.GetSlotKind(facility, floor, x, z);
                    bool underConstruction = facility.FindProjectAt(floor, x, z) != null;
                    GameObject prefab = underConstruction && sitePrefab != null ? sitePrefab : kind switch
                    {
                        BaseSlotKind.Rock => rockPrefab,
                        BaseSlotKind.Corridor => corridorPrefab,
                        BaseSlotKind.Elevator => elevatorPrefab,
                        BaseSlotKind.Stairs => stairsPrefab,
                        BaseSlotKind.Excavated => excavatedPrefab,
                        _ => null
                    };
                    if (prefab != null)
                    {
                        GameObject piece = Instantiate(prefab, floorRoot);
                        piece.name = $"{(underConstruction ? "Site" : kind.ToString())}_{x}_{z}";
                        piece.transform.localPosition = new Vector3(x * slotSize, 0f, z * slotSize);
                    }
                }
            }

            // Salles : intérieur, zone cliquable et nom.
            foreach (BaseRoomRecord room in facility.rooms)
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
                // Salle en démolition : seul le chantier est affiché (elle n'est plus cliquable).
                if (facility.FindProjectAt(room.floor, room.x, room.z) != null)
                {
                    continue;
                }
                CreateRoom(room, data, floorRoot);
            }

            // Chantiers : nom et temps restant au-dessus.
            foreach (BaseProject project in facility.projects)
            {
                if (project == null || project.floor != floor)
                {
                    continue;
                }
                Vector2Int size = project.Size;
                var position = new Vector3((project.x + size.x / 2f) * slotSize, labelHeight, (project.z + size.y / 2f) * slotSize);
                BaseLabel label = CreateLabel(floorRoot, "SiteLabel", position, FormatProjectLabel(project), siteLabelColor);
                if (label != null)
                {
                    projectLabels.Add(new ProjectLabel(project, label));
                }
            }
        }

        /// <summary>
        /// Texte flottant tourné vers la caméra, toujours visible (jamais caché par un meuble ou un mur), avec une ombre
        /// sombre décalée qui le garde lisible sur un fond clair. Retourne null si la police intégrée manque.
        /// </summary>
        public BaseLabel CreateLabel(Transform parent, string objectName, Vector3 localPosition, string content, Color color)
        {
            if (labelFont == null)
            {
                labelFont = Resources.GetBuiltinResource<Font>(BuiltinFontName);
                if (labelFont == null)
                {
                    return null;
                }
            }
            var root = new GameObject(objectName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.AddComponent<FaceCamera>();
            TextMesh shadow = CreateLabelText(root.transform, "Shadow", content, labelFont, Color.black, new Vector3(0.05f, -0.05f, 0f), GetLabelMaterial(labelFont, true));
            TextMesh text = CreateLabelText(root.transform, "Text", content, labelFont, color, Vector3.zero, GetLabelMaterial(labelFont, false));
            var label = root.AddComponent<BaseLabel>();
            label.Configure(shadow, text);
            return label;
        }

        /// <summary>Matériau des textes flottants : toujours dessiné par-dessus.</summary>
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

        private static TextMesh CreateLabelText(Transform parent, string objectName, string content, Font font, Color color, Vector3 offset, Material material)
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
            return text;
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

        private void CreateRoom(BaseRoomRecord room, RoomData data, Transform floorRoot)
        {
            bool disabled = disabledRooms.Contains(room);
            Vector2Int size = room.Size;
            var root = new GameObject("Room_" + room.type);
            root.transform.SetParent(floorRoot, false);
            root.transform.localPosition = new Vector3(room.x * slotSize, 0f, room.z * slotSize);

            if (data.InteriorPrefab != null)
            {
                GameObject interior = Instantiate(data.InteriorPrefab, root.transform);
                interior.name = "Interior";
                if (disabled && disabledMaterial != null)
                {
                    // Salle grisée : tout l'intérieur (sol, murs, meubles) prend le matériau gris.
                    foreach (Renderer part in interior.GetComponentsInChildren<Renderer>())
                    {
                        part.sharedMaterial = disabledMaterial;
                    }
                }
            }

            // Zone cliquable : toute la salle, jusqu'à hauteur des murs.
            var area = root.AddComponent<BoxCollider>();
            area.center = new Vector3(size.x * slotSize / 2f, 1f, size.y * slotSize / 2f);
            area.size = new Vector3(size.x * slotSize, 2f, size.y * slotSize);
            root.AddComponent<BaseRoomView>().Configure(room, data, disabled);

            CreateLabel(root.transform, "Label", new Vector3(size.x * slotSize / 2f, labelHeight, size.y * slotSize / 2f),
                BaseRules.FormatRoomLabel(data.DisplayName, size.x) + (disabled ? "\nDÉSACTIVÉE" : room.specialist ? "\n+ spécialiste" : string.Empty),
                disabled ? disabledLabelColor : labelColor);
        }
    }
}
