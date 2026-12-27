using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Ordres de groupe (étape 136), sous les vignettes de l'escouade : GROUPE (avancer ensemble, SquadMoveController) et VIGILANCE POUR TOUS
    /// (OverwatchController.WatchAll, en deux appuis). Pendant le déplacement de groupe, un repère avec l'initiale de chaque soldat montre où il ira :
    /// bleu pour un point d'action, jaune pour deux. Créés par SquadListHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SquadOrdersHud : MonoBehaviour
    {
        private const string WatchAllAction = "Tactical/WatchAll";
        /// <summary>Durée pendant laquelle un second appui confirme la vigilance de tous : elle dépense tous les points.</summary>
        public const float ConfirmDuration = 4f;

        private const string GroupText = "GROUPE\n<size=13>({Tactical/GroupMove})</size>";
        private const string GroupOnText = "GROUPE\n<size=13>({Tactical/GroupMove}) : arrêter</size>";
        private const string WatchText = "VIGILANCE\n<size=13>POUR TOUS ({Tactical/WatchAll})</size>";
        private const string WatchConfirmText = "CONFIRMER\n<size=13>({Tactical/WatchAll})</size>";
        private const string HintText = "{Tactical/MoveOrder} : toute l'escouade avance vers la case visée.\nS'arrête dès qu'un ennemi est en vue.";

        private static readonly Vector2 ButtonSize = new Vector2(136f, 46f);
        private static readonly Vector2 HintSize = new Vector2(430f, 52f);
        private static readonly Color ButtonColor = new Color(0.10f, 0.13f, 0.17f, 0.85f);
        private static readonly Color ActiveColor = new Color(0.10f, 0.42f, 0.52f, 0.95f);
        private static readonly Color ConfirmColor = new Color(0.62f, 0.45f, 0.1f, 0.95f);
        private static readonly Color HintColor = new Color(0.05f, 0.07f, 0.10f, 0.88f);

        private const float MarkerSize = 32f;
        private const float MarkerHeight = 0.35f;
        private static readonly Color OneActionColor = new Color(0.16f, 0.42f, 0.85f, 0.95f);
        private static readonly Color TwoActionsColor = new Color(0.78f, 0.62f, 0.1f, 0.95f);

        private sealed class Marker
        {
            public RectTransform Rect;
            public Image Back;
            public Text Letter;
            public Vector3 World;
        }

        private readonly List<Marker> markers = new List<Marker>();
        private SquadMoveController group;
        private OverwatchController overwatch;
        private UnitMoveController moves;
        private Button groupButton;
        private Button watchButton;
        private KeyLabel groupLabel;
        private KeyLabel watchLabel;
        private RectTransform hint;
        private RectTransform markerRoot;
        private InputAction watchAction;
        private Font font;
        private Camera mainCamera;
        private float confirmEnd;
        private int shownMarkers;
        private bool showsConfirm;

        internal Button GroupButton => groupButton;
        internal Button WatchButton => watchButton;
        internal int ShownMarkers => shownMarkers;

        /// <summary>column : la colonne des vignettes, qui range les boutons à la suite.</summary>
        public static SquadOrdersHud Create(SquadListHud owner, Transform column, Font font)
        {
            var moveController = FindAnyObjectByType<UnitMoveController>();
            var turnManager = FindAnyObjectByType<TurnManager>();
            if (moveController == null || turnManager == null || font == null)
            {
                return null;
            }
            var hud = owner.gameObject.AddComponent<SquadOrdersHud>();
            hud.moves = moveController;
            hud.overwatch = FindAnyObjectByType<OverwatchController>();
            hud.font = font;
            hud.watchAction = InputSystem.actions != null ? InputSystem.actions.FindAction(WatchAllAction) : null;
            hud.group = SquadMoveController.Create(moveController, turnManager);
            hud.group.Changed += hud.Refresh;
            hud.Build(column);
            hud.Refresh();
            return hud;
        }

        private void OnDestroy()
        {
            if (group != null)
            {
                group.Changed -= Refresh;
            }
        }

        private void Build(Transform column)
        {
            groupButton = CreateButton("SquadMoveButton", column, out groupLabel);
            groupLabel.Configure(GroupText);
            groupButton.onClick.AddListener(() => { group.Toggle(); Release(); });
            watchButton = CreateButton("WatchAllButton", column, out watchLabel);
            watchLabel.Configure(WatchText);
            watchButton.onClick.AddListener(() => { RequestWatchAll(); Release(); });

            // Appui aérien (étape 140) : à droite, sans allonger la colonne.
            var support = FindAnyObjectByType<AirSupportController>();
            if (support != null)
            {
                AirSupportHud.Create((RectTransform)watchButton.transform, font, support);
            }

            hint = RuntimeUi.CreatePanel("SquadMoveHint", groupButton.transform, new Vector2(0f, 0.5f), new Vector2(ButtonSize.x + 12f, 0f), HintSize, HintColor);
            hint.GetComponent<Image>().raycastTarget = false;
            Text text = RuntimeUi.CreateText("Text", hint, font, 16, FontStyle.Normal, TextAnchor.MiddleLeft, new Vector2(14f, 0f), new Vector2(-8f, 0f));
            text.gameObject.AddComponent<KeyLabel>().Configure(HintText);

            // Repères d'arrivée : sous les panneaux, derrière la colonne des vignettes.
            markerRoot = RuntimeUi.CreatePanel("SquadMoveMarkers", column.parent, Vector2.zero, Vector2.zero, Vector2.zero, Color.clear);
            markerRoot.GetComponent<Image>().enabled = false;
            markerRoot.SetSiblingIndex(column.GetSiblingIndex());
        }

        private Button CreateButton(string name, Transform column, out KeyLabel label)
        {
            RectTransform rect = RuntimeUi.CreatePanel(name, column, new Vector2(0f, 1f), Vector2.zero, ButtonSize, ButtonColor);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            Text text = RuntimeUi.CreateText("Label", rect, font, 17, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            text.lineSpacing = 0.9f;
            label = text.gameObject.AddComponent<KeyLabel>();
            return button;
        }

        /// <summary>Sinon la touche Entrée cliquerait à nouveau sur le bouton.</summary>
        private static void Release()
        {
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }
        }

        /// <summary>Vigilance pour tous : le premier appui demande confirmation, le second la donne.</summary>
        internal void RequestWatchAll()
        {
            if (overwatch == null || !overwatch.CanWatchAll)
            {
                return;
            }
            if (Time.unscaledTime >= confirmEnd)
            {
                confirmEnd = Time.unscaledTime + ConfirmDuration;
                return;
            }
            confirmEnd = 0f;
            overwatch.WatchAll();
        }

        private void Update()
        {
            if (watchAction != null && watchAction.WasPressedThisFrame())
            {
                RequestWatchAll();
            }
            bool canWatch = overwatch != null && overwatch.CanWatchAll;
            SetInteractable(watchButton, canWatch);
            bool confirms = canWatch && Time.unscaledTime < confirmEnd;
            if (confirms != showsConfirm)
            {
                showsConfirm = confirms;
                watchLabel.Configure(confirms ? WatchConfirmText : WatchText);
                watchButton.targetGraphic.color = confirms ? ConfirmColor : ButtonColor;
            }
            SetInteractable(groupButton, group.IsActive || group.GetBlock() == SquadMoveBlock.None);
        }

        private static void SetInteractable(Button button, bool value)
        {
            if (button.interactable != value)
            {
                button.interactable = value;
            }
        }

        /// <summary>Le mode ou les places ont changé.</summary>
        private void Refresh()
        {
            groupLabel.Configure(group.IsActive ? GroupOnText : GroupText);
            groupButton.targetGraphic.color = group.IsActive ? ActiveColor : ButtonColor;
            hint.gameObject.SetActive(group.IsActive && !group.IsRunning);

            shownMarkers = 0;
            if (group.IsActive && group.HasPlan && moves.Grid != null)
            {
                foreach (SquadMovePlanner.Member member in group.Plan)
                {
                    if (!member.HasOrder)
                    {
                        continue;
                    }
                    Marker marker = GetMarker(shownMarkers++);
                    marker.World = moves.Grid.GridToWorld(member.Destination) + Vector3.up * MarkerHeight;
                    marker.Back.color = member.ActionCost > 1 ? TwoActionsColor : OneActionColor;
                    marker.Letter.text = SquadListHud.FormatInitial(member.Unit.DisplayName);
                }
            }
            for (int i = 0; i < markers.Count; i++)
            {
                markers[i].Rect.gameObject.SetActive(i < shownMarkers);
            }
            PlaceMarkers();
        }

        private Marker GetMarker(int index)
        {
            while (markers.Count <= index)
            {
                RectTransform rect = RuntimeUi.CreatePanel("SquadMoveMarker_" + (markers.Count + 1), markerRoot, Vector2.zero, Vector2.zero,
                    new Vector2(MarkerSize, MarkerSize), OneActionColor);
                rect.pivot = new Vector2(0.5f, 0.5f);
                var back = rect.GetComponent<Image>();
                back.raycastTarget = false;
                Text letter = RuntimeUi.CreateText("Letter", rect, font, 20, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
                markers.Add(new Marker { Rect = rect, Back = back, Letter = letter });
            }
            return markers[index];
        }

        private void LateUpdate()
        {
            if (shownMarkers > 0)
            {
                PlaceMarkers();
            }
        }

        private void PlaceMarkers()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            for (int i = 0; mainCamera != null && i < shownMarkers; i++)
            {
                Vector3 screen = mainCamera.WorldToScreenPoint(markers[i].World);
                markers[i].Rect.position = new Vector3(screen.x, screen.y, 0f);
                bool isAhead = screen.z > 0f;
                if (markers[i].Rect.gameObject.activeSelf != isAhead)
                {
                    markers[i].Rect.gameObject.SetActive(isAhead);
                }
            }
        }
    }
}
