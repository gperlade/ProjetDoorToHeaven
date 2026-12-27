using System;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>
    /// Construction dans la base, à la souris (validé le 2026-12-22) :
    /// - survol de la roche : un symbole de pioche s'affiche à plat sur la case (vert si on peut creuser, rouge sinon, avec la raison) ;
    ///   un clic demande de valider le creusement (prix et durée) ;
    /// - bouton CONSTRUIRE puis un couloir ou une salle : aperçu vert ou rouge sous la souris, clic pour lancer le chantier ;
    ///   clic droit ou Échap annule ;
    /// - démolition d'une salle (depuis sa fiche), avec validation.
    /// Les règles sont dans BaseConstruction / CampaignConstruction ; ce script ne fait que l'affichage et les clics.
    /// Après chaque action, la partie est sauvegardée et la base reconstruite.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseConstructionController : MonoBehaviour
    {
        private const string LogPrefix = "[BaseConstructionController] ";
        private const string ActionMapName = "Tactical";
        private const float FrameThickness = 0.3f;
        private const float FrameHeight = 0.15f;
        private const float FloorTop = 0.2f;
        private const float SymbolLift = 0.03f;      // juste au-dessus de la roche : pas de scintillement avec sa surface
        private const float SymbolThickness = 0.02f;

        /// <summary>Ce que le joueur est en train de placer.</summary>
        public enum PlacementMode
        {
            None = 0,
            Corridor = 1,
            Room = 2
        }

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseView baseView;
        [SerializeField] private BaseFloorController floors;
        [SerializeField] private BaseRoomSelection selection;
        [SerializeField] private BaseClock clock;
        [SerializeField] private Camera viewCamera;
        [Tooltip("Matériau de l'aperçu quand la construction est possible.")]
        [SerializeField] private Material validMaterial;
        [Tooltip("Matériau de l'aperçu quand la construction est impossible.")]
        [SerializeField] private Material invalidMaterial;
        [SerializeField] private Color validTextColor = new Color(0.55f, 1f, 0.55f);
        [SerializeField] private Color invalidTextColor = new Color(1f, 0.5f, 0.45f);

        private InputAction selectAction;
        private InputAction cancelAction;
        private InputAction rightClickAction;
        private InputAction pointerPositionAction;

        private Transform frame;
        private readonly Transform[] frameSides = new Transform[4];
        private Renderer[] frameRenderers;
        private Transform pickaxe;
        private Renderer[] pickaxeRenderers;
        private BaseLabel hint;
        private readonly PlacementBonusMarks bonusMarks = new PlacementBonusMarks(); // étape 141
        private Action pendingAction;

        public PlacementMode Mode { get; private set; }

        /// <summary>Salle en cours de placement (mode Room).</summary>
        public RoomData PlacedRoom { get; private set; }

        /// <summary>Vrai pendant qu'une demande de validation attend la réponse du joueur.</summary>
        public bool IsAwaitingConfirmation => pendingAction != null;

        /// <summary>Prévient que la base a changé (chantier lancé ou terminé, démolition) : budget, énergie, chantiers.</summary>
        public event Action Changed;

        /// <summary>Prévient que le mode de placement a changé.</summary>
        public event Action<PlacementMode> ModeChanged;

        /// <summary>Demande au joueur de valider une action (le texte décrit l'action, son prix et sa durée).</summary>
        public event Action<string> ConfirmationRequested;

        /// <summary>Prévient que la demande de validation est close (acceptée ou refusée).</summary>
        public event Action ConfirmationClosed;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, BaseView view, BaseFloorController floorController, BaseRoomSelection roomSelection,
            BaseClock baseClock, Camera cameraForClicks, Material valid, Material invalid)
        {
            settings = campaignSettings;
            baseView = view;
            floors = floorController;
            selection = roomSelection;
            clock = baseClock;
            viewCamera = cameraForClicks;
            validMaterial = valid;
            invalidMaterial = invalid;
        }

        // ------------------------------------------------------------------
        // Commandes (boutons de l'interface)
        // ------------------------------------------------------------------

        public void BeginCorridorPlacement()
        {
            SetMode(PlacementMode.Corridor, null);
        }

        public void BeginRoomPlacement(RoomData room)
        {
            if (room == null)
            {
                return;
            }
            SetMode(PlacementMode.Room, room);
        }

        public void CancelPlacement()
        {
            SetMode(PlacementMode.None, null);
        }

        /// <summary>Demande de démolir une salle. Retourne la raison du refus (Ok : la validation est demandée).</summary>
        public ConstructionCheck RequestDemolish(BaseRoomView roomView)
        {
            CampaignState state = CampaignSession.Current;
            if (roomView == null || roomView.Room == null || state == null)
            {
                return ConstructionCheck.MissingData;
            }
            ConstructionCheck check = BaseConstruction.CheckDemolish(state.facility, roomView.Room, roomView.Data);
            if (check != ConstructionCheck.Ok)
            {
                return check;
            }
            BaseRoomRecord room = roomView.Room;
            RoomData data = roomView.Data;
            ConstructionPrices prices = settings.ConstructionPrices;
            long refund = BaseConstruction.GetRefund(data, prices);
            RequestConfirmation($"Démolir : {data.DisplayName} (étage {room.floor + 1}) ?\n"
                + $"Durée : {BaseConstruction.FormatDuration(prices.DemolishHours)} — Remboursement à la fin : {CampaignRules.FormatBudget(refund)}",
                () => Apply(CampaignConstruction.TryDemolish(CampaignSession.Current, room, data, settings.ConstructionPrices)));
            return ConstructionCheck.Ok;
        }

        /// <summary>Le joueur valide l'action demandée.</summary>
        public void Confirm()
        {
            Action action = pendingAction;
            pendingAction = null;
            ConfirmationClosed?.Invoke();
            action?.Invoke();
        }

        /// <summary>Le joueur refuse l'action demandée.</summary>
        public void CancelConfirmation()
        {
            if (pendingAction == null)
            {
                return;
            }
            pendingAction = null;
            ConfirmationClosed?.Invoke();
        }

        // ------------------------------------------------------------------
        // Cycle Unity
        // ------------------------------------------------------------------

        private void Awake()
        {
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }
            InputActionMap map = InputSystem.actions != null ? InputSystem.actions.FindActionMap(ActionMapName) : null;
            selectAction = map?.FindAction("Select");
            rightClickAction = map?.FindAction("MoveOrder");
            cancelAction = map?.FindAction("Cancel");
            pointerPositionAction = map?.FindAction("PointerPosition");
            if (settings == null || baseView == null)
            {
                Debug.LogError(LogPrefix + "Réglages ou vue de la base manquants : construction désactivée.", this);
                enabled = false;
                return;
            }
            CreateFrame();
            CreatePickaxe();
        }

        private void OnEnable()
        {
            selectAction?.actionMap.Enable();
            if (clock != null)
            {
                clock.TimeAdvanced += OnTimeAdvanced;
                clock.ProjectsCompleted += OnProjectsCompleted;
            }
        }

        private void OnDisable()
        {
            if (clock != null)
            {
                clock.TimeAdvanced -= OnTimeAdvanced;
                clock.ProjectsCompleted -= OnProjectsCompleted;
            }
        }

        private void Update()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || !baseView.IsBuilt)
            {
                HidePreview();
                return;
            }

            bool cancelPressed = (cancelAction != null && cancelAction.WasPressedThisFrame())
                || (rightClickAction != null && rightClickAction.WasPressedThisFrame());
            if (IsAwaitingConfirmation)
            {
                HidePreview();
                if (cancelAction != null && cancelAction.WasPressedThisFrame())
                {
                    DoorToHeaven.Core.UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                    CancelConfirmation();
                }
                return;
            }
            if (cancelPressed && Mode != PlacementMode.None)
            {
                DoorToHeaven.Core.UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                CancelPlacement();
            }

            bool overInterface = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (overInterface || pointerPositionAction == null || viewCamera == null
                || !TryGetHoveredSlot(state.facility, pointerPositionAction.ReadValue<Vector2>(), out Vector2Int slot))
            {
                HidePreview();
                ShowBonusMarks(state, null);
                return;
            }

            ShowBonusMarks(state, slot);
            bool clicked = selectAction != null && selectAction.WasPressedThisFrame();
            switch (Mode)
            {
                case PlacementMode.None:
                    UpdateDigHover(state, slot, clicked);
                    break;
                case PlacementMode.Corridor:
                    UpdateCorridorPlacement(state, slot, clicked);
                    break;
                case PlacementMode.Room:
                    UpdateRoomPlacement(state, slot, clicked);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Survol et clics
        // ------------------------------------------------------------------

        /// <summary>Sans placement en cours : la pioche sur la roche, et un mot d'aide sur un emplacement creusé.</summary>
        private void UpdateDigHover(CampaignState state, Vector2Int slot, bool clicked)
        {
            int floor = floors != null ? floors.CurrentFloor : 0;
            SetFrameVisible(false);
            if (state.facility.FindProjectAt(floor, slot.x, slot.y) != null)
            {
                HidePreview(); // le chantier a déjà son texte
                return;
            }

            BaseSlotKind kind = BaseLayout.GetSlotKind(state.facility, floor, slot.x, slot.y);
            if (kind == BaseSlotKind.Excavated)
            {
                SetPickaxeVisible(false);
                ShowHint(slot, Vector2Int.one, FloorTop + 2.2f, "EMPLACEMENT CREUSÉ\nCONSTRUIRE pour l'aménager", validTextColor);
                return;
            }
            if (kind != BaseSlotKind.Rock)
            {
                HidePreview();
                return;
            }

            ConstructionPrices prices = settings.ConstructionPrices;
            ConstructionCheck check = CampaignConstruction.CheckDig(state, prices, floor, slot.x, slot.y);
            bool ok = check == ConstructionCheck.Ok;
            ShowPickaxe(slot, ok);
            ShowHint(slot, Vector2Int.one, baseView.RockHeight + 2.6f,
                ok ? $"CREUSER\n{CampaignRules.FormatBudget(prices.DigCost)} · {BaseConstruction.FormatDuration(prices.DigHours)}"
                   : "CREUSER\n" + BaseConstruction.FormatCheck(check),
                ok ? validTextColor : invalidTextColor);

            if (clicked && ok)
            {
                RequestConfirmation(
                    $"Creuser cet emplacement (étage {floor + 1}) ?\nCoût : {CampaignRules.FormatBudget(prices.DigCost)} — Durée : {BaseConstruction.FormatDuration(prices.DigHours)}",
                    () => Apply(CampaignConstruction.TryDig(CampaignSession.Current, settings.ConstructionPrices, floor, slot.x, slot.y)));
            }
        }

        private void UpdateCorridorPlacement(CampaignState state, Vector2Int slot, bool clicked)
        {
            int floor = floors != null ? floors.CurrentFloor : 0;
            ConstructionPrices prices = settings.ConstructionPrices;
            ConstructionCheck check = CampaignConstruction.CheckCorridor(state, prices, floor, slot.x, slot.y);
            ShowPlacement(slot, Vector2Int.one, check, "COULOIR", prices.CorridorCost, prices.CorridorHours);
            // Le mode couloir reste actif après un clic : on en pose souvent plusieurs à la suite.
            if (clicked && check == ConstructionCheck.Ok)
            {
                Apply(CampaignConstruction.TryCorridor(state, prices, floor, slot.x, slot.y));
            }
        }

        private void UpdateRoomPlacement(CampaignState state, Vector2Int slot, bool clicked)
        {
            int floor = floors != null ? floors.CurrentFloor : 0;
            ConstructionCheck check = CampaignConstruction.CheckRoom(state, PlacedRoom, settings.FindRoom, floor, slot.x, slot.y);
            ShowPlacement(slot, PlacedRoom.Size, check, PlacedRoom.DisplayName.ToUpperInvariant(), PlacedRoom.BuildCost,
                PlacedRoom.BuildDays * BaseConstruction.HoursPerDay,
                RoomNeighbors.FormatPlacement(state.facility, PlacedRoom.Type, floor, slot.x, slot.y, settings.StaffRules, settings.FindRoom)); // étape 141
            if (clicked && check == ConstructionCheck.Ok)
            {
                RoomData room = PlacedRoom;
                CancelPlacement();
                Apply(CampaignConstruction.TryRoom(state, room, settings.FindRoom, floor, slot.x, slot.y));
            }
        }

        /// <summary>Pendant la pose d'une salle : un « + » sur les emplacements où elle serait bien entourée (étape 141).</summary>
        private void ShowBonusMarks(CampaignState state, Vector2Int? hovered)
        {
            if (Mode == PlacementMode.Room && PlacedRoom != null)
            {
                bonusMarks.Show(baseView, transform, state.facility, PlacedRoom, floors != null ? floors.CurrentFloor : 0, hovered, settings);
            }
        }

        /// <summary>Emplacements marqués d'un « + » (étape 141).</summary>
        internal System.Collections.Generic.IReadOnlyList<Vector2Int> BonusSlots => bonusMarks.Slots;

        /// <summary>Salle affichée d'une salle sauvegardée (null : pas construite).</summary>
        public BaseRoomView FindRoom(BaseRoomRecord room) => baseView.FindRoom(room);

        /// <summary>Une salle a changé sans travaux (spécialiste affecté, étape 108) : même suite qu'une construction.</summary>
        public void ApplyRoomChange()
        {
            Apply(ConstructionCheck.Ok);
        }

        /// <summary>Après une action : sauvegarde, reconstruction de la base, prévient l'interface.</summary>
        private void Apply(ConstructionCheck result)
        {
            if (result != ConstructionCheck.Ok)
            {
                Debug.LogWarning(LogPrefix + "Action refusée : " + BaseConstruction.FormatCheck(result), this);
                return;
            }
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
            baseView.Rebuild();
            Changed?.Invoke();
        }

        private void RequestConfirmation(string message, Action onConfirm)
        {
            pendingAction = onConfirm;
            HidePreview();
            ConfirmationRequested?.Invoke(message);
        }

        private void OnTimeAdvanced()
        {
            baseView.RefreshProjectLabels();
        }

        private void OnProjectsCompleted(System.Collections.Generic.IReadOnlyList<BaseProject> completed)
        {
            baseView.Rebuild();
            Changed?.Invoke();
        }

        private void SetMode(PlacementMode mode, RoomData room)
        {
            Mode = mode;
            PlacedRoom = mode == PlacementMode.Room ? room : null;
            if (selection != null)
            {
                selection.Suspended = mode != PlacementMode.None;
                if (mode != PlacementMode.None)
                {
                    selection.Select(null);
                }
            }
            HidePreview();
            bonusMarks.Hide();
            ModeChanged?.Invoke(Mode);
        }

        /// <summary>
        /// Emplacement sous la souris, à l'étage regardé : d'abord le dessus des blocs de roche (ils sont hauts),
        /// puis le sol. Calcul par intersection avec des plans horizontaux (les pièces n'ont pas de collider).
        /// </summary>
        private bool TryGetHoveredSlot(BaseFacility facility, Vector2 screenPosition, out Vector2Int slot)
        {
            int floor = floors != null ? floors.CurrentFloor : 0;
            Ray ray = viewCamera.ScreenPointToRay(screenPosition);
            float floorY = baseView.transform.position.y + baseView.GetFloorHeight(floor);

            if (TryGetSlotOnPlane(ray, floorY + baseView.RockHeight, out slot)
                && BaseLayout.GetSlotKind(facility, floor, slot.x, slot.y) == BaseSlotKind.Rock
                && facility.FindProjectAt(floor, slot.x, slot.y) == null)
            {
                return true;
            }
            return TryGetSlotOnPlane(ray, floorY + FloorTop, out slot);
        }

        private bool TryGetSlotOnPlane(Ray ray, float height, out Vector2Int slot)
        {
            slot = default;
            var plane = new Plane(Vector3.up, new Vector3(0f, height, 0f));
            if (!plane.Raycast(ray, out float distance))
            {
                return false;
            }
            Vector3 local = baseView.transform.InverseTransformPoint(ray.GetPoint(distance));
            int column = Mathf.FloorToInt(local.x / baseView.SlotSize);
            int row = Mathf.FloorToInt(local.z / baseView.SlotSize);
            slot = new Vector2Int(column, row);
            return BaseLayout.IsInside(column, row);
        }

        // ------------------------------------------------------------------
        // Affichage : cadre, pioche, texte d'aide
        // ------------------------------------------------------------------

        private void ShowPlacement(Vector2Int slot, Vector2Int size, ConstructionCheck check, string title, long cost, int hours, string bonus = "")
        {
            bool ok = check == ConstructionCheck.Ok;
            SetPickaxeVisible(false);
            ShowFrame(slot, size, ok);
            string details = ok
                ? $"{CampaignRules.FormatBudget(cost)} · {BaseConstruction.FormatDuration(hours)}"
                : BaseConstruction.FormatCheck(check);
            ShowHint(slot, size, FloorTop + 2.6f, title + "\n" + details + (bonus.Length > 0 && (ok || check == ConstructionCheck.NotEnoughMoney || check == ConstructionCheck.NotEnoughEnergy) ? "\n" + bonus : string.Empty), ok ? validTextColor : invalidTextColor);
        }

        private void ShowFrame(Vector2Int slot, Vector2Int size, bool ok)
        {
            float width = size.x * baseView.SlotSize;
            float depth = size.y * baseView.SlotSize;
            frame.position = GetSlotCorner(slot, FloorTop);
            float y = FrameHeight / 2f + 0.05f;
            frameSides[0].localPosition = new Vector3(width / 2f, y, 0f);
            frameSides[0].localScale = new Vector3(width, FrameHeight, FrameThickness);
            frameSides[1].localPosition = new Vector3(width / 2f, y, depth);
            frameSides[1].localScale = new Vector3(width, FrameHeight, FrameThickness);
            frameSides[2].localPosition = new Vector3(0f, y, depth / 2f);
            frameSides[2].localScale = new Vector3(FrameThickness, FrameHeight, depth);
            frameSides[3].localPosition = new Vector3(width, y, depth / 2f);
            frameSides[3].localScale = new Vector3(FrameThickness, FrameHeight, depth);
            SetMaterial(frameRenderers, ok);
            SetFrameVisible(true);
        }

        /// <summary>Symbole « creuser » posé à plat sur le dessus de la roche survolée, sans animation.</summary>
        private void ShowPickaxe(Vector2Int slot, bool ok)
        {
            float half = baseView.SlotSize / 2f;
            pickaxe.position = GetSlotCorner(slot, baseView.RockHeight + SymbolLift) + new Vector3(half, 0f, half);
            SetMaterial(pickaxeRenderers, ok);
            SetPickaxeVisible(true);
        }

        private void ShowHint(Vector2Int slot, Vector2Int size, float height, string content, Color color)
        {
            if (hint == null)
            {
                hint = baseView.CreateLabel(transform, "ConstructionHint", Vector3.zero, content, color);
                if (hint == null)
                {
                    return;
                }
            }
            hint.transform.position = GetSlotCorner(slot, height)
                + new Vector3(size.x * baseView.SlotSize / 2f, 0f, size.y * baseView.SlotSize / 2f);
            hint.SetText(content);
            hint.SetColor(color);
            hint.gameObject.SetActive(true);
        }

        private void HidePreview()
        {
            SetFrameVisible(false);
            SetPickaxeVisible(false);
            if (hint != null && hint.gameObject.activeSelf)
            {
                hint.gameObject.SetActive(false);
            }
        }

        /// <summary>Coin d'un emplacement de l'étage regardé, en coordonnées du monde, à cette hauteur au-dessus du sol.</summary>
        private Vector3 GetSlotCorner(Vector2Int slot, float height)
        {
            int floor = floors != null ? floors.CurrentFloor : 0;
            var local = new Vector3(slot.x * baseView.SlotSize, baseView.GetFloorHeight(floor) + height, slot.y * baseView.SlotSize);
            return baseView.transform.TransformPoint(local);
        }

        private void SetFrameVisible(bool visible)
        {
            if (frame != null && frame.gameObject.activeSelf != visible)
            {
                frame.gameObject.SetActive(visible);
            }
        }

        private void SetPickaxeVisible(bool visible)
        {
            if (pickaxe != null && pickaxe.gameObject.activeSelf != visible)
            {
                pickaxe.gameObject.SetActive(visible);
            }
        }

        private void SetMaterial(Renderer[] renderers, bool ok)
        {
            Material material = ok ? validMaterial : invalidMaterial;
            if (renderers == null || material == null)
            {
                return;
            }
            foreach (Renderer target in renderers)
            {
                if (target.sharedMaterial != material)
                {
                    target.sharedMaterial = material;
                }
            }
        }

        /// <summary>Cadre de 4 barres posé au sol autour de l'emplacement visé.</summary>
        private void CreateFrame()
        {
            frame = new GameObject("PlacementFrame").transform;
            frame.SetParent(transform, false);
            frameRenderers = new Renderer[frameSides.Length];
            for (int i = 0; i < frameSides.Length; i++)
            {
                frameSides[i] = CreatePart(frame, "Side_" + i, PrimitiveType.Cube, out frameRenderers[i]).transform;
            }
            frame.gameObject.SetActive(false);
        }

        /// <summary>
        /// Symbole « creuser » dessiné à plat sur la case (validé le 2026-12-22) : une pioche en diagonale (manche et fer courbé)
        /// dans un cadre carré, en formes plates très fines. Vert si on peut creuser, rouge sinon.
        /// </summary>
        private void CreatePickaxe()
        {
            pickaxe = new GameObject("DigSymbol").transform;
            pickaxe.SetParent(transform, false);
            var parts = new System.Collections.Generic.List<Renderer>();

            // Cadre carré, un peu en retrait du bord de la case.
            float side = baseView.SlotSize - 0.8f;
            float halfSide = side / 2f;
            AddFlatPart(pickaxe, "Border_S", new Vector3(0f, 0f, -halfSide), new Vector3(side, SymbolThickness, 0.18f), 0f, parts);
            AddFlatPart(pickaxe, "Border_N", new Vector3(0f, 0f, halfSide), new Vector3(side, SymbolThickness, 0.18f), 0f, parts);
            AddFlatPart(pickaxe, "Border_W", new Vector3(-halfSide, 0f, 0f), new Vector3(0.18f, SymbolThickness, side), 0f, parts);
            AddFlatPart(pickaxe, "Border_E", new Vector3(halfSide, 0f, 0f), new Vector3(0.18f, SymbolThickness, side), 0f, parts);

            // Pioche, tournée de 45° : le manche descend en diagonale, le fer courbé est en haut.
            var tool = new GameObject("Pickaxe").transform;
            tool.SetParent(pickaxe, false);
            tool.localRotation = Quaternion.Euler(0f, 45f, 0f);
            AddFlatPart(tool, "Handle", new Vector3(0f, 0f, -0.35f), new Vector3(0.3f, SymbolThickness, 3.1f), 0f, parts);
            AddFlatPart(tool, "Head", new Vector3(0f, 0f, 1.2f), new Vector3(1.1f, SymbolThickness, 0.38f), 0f, parts);
            AddFlatPart(tool, "Blade_W", new Vector3(-0.95f, 0f, 1.0f), new Vector3(1.0f, SymbolThickness, 0.3f), -25f, parts); // pointe vers le bas et l'extérieur
            AddFlatPart(tool, "Blade_E", new Vector3(0.95f, 0f, 1.0f), new Vector3(1.0f, SymbolThickness, 0.3f), 25f, parts);

            pickaxeRenderers = parts.ToArray();
            pickaxe.gameObject.SetActive(false);
        }

        /// <summary>Morceau plat du symbole (cube très fin), tourné autour de la verticale.</summary>
        private void AddFlatPart(Transform parent, string partName, Vector3 position, Vector3 size, float yaw,
            System.Collections.Generic.List<Renderer> parts)
        {
            GameObject part = CreatePart(parent, partName, PrimitiveType.Cube, out Renderer partRenderer);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            part.transform.localScale = size;
            parts.Add(partRenderer);
        }

        private GameObject CreatePart(Transform parent, string partName, PrimitiveType shape, out Renderer partRenderer)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.name = partName;
            Destroy(part.GetComponent<Collider>()); // l'aperçu ne doit pas capter les clics
            part.transform.SetParent(parent, false);
            partRenderer = part.GetComponent<Renderer>();
            partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (validMaterial != null)
            {
                partRenderer.sharedMaterial = validMaterial;
            }
            return part;
        }
    }
}
