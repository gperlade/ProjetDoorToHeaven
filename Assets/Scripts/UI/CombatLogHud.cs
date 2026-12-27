using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre du journal du combat (étape 128) : bouton JOURNAL à gauche de MENU, ou touche J. Le jeu continue derrière. Molette : remonter dans le
    /// journal. Échap ou J : fermer. Créée par PauseMenuHud au début de la mission.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatLogHud : MonoBehaviour
    {
        private const string ActionName = "Tactical/CombatLog";
        private const int FontSize = 19;
        private const float Spacing = 12f;
        private static readonly Vector2 WindowSize = new Vector2(760f, 700f);
        private static readonly Vector2 WindowPosition = new Vector2(150f, -140f);
        private static readonly Color WindowColor = new Color(0.05f, 0.06f, 0.08f, 0.94f);

        private TurnManager turns;
        private InputAction toggleAction;
        private Button openButton;
        private RectTransform window;
        private Text body;
        private ScrollRect scroll;
        private bool isDirty;

        public bool IsOpen => window != null && window.gameObject.activeSelf;

        /// <summary>menuButton : le bouton MENU de la mission, dont le bouton JOURNAL est la copie.</summary>
        public static CombatLogHud Create(MonoBehaviour owner, TurnManager turnManager, Button menuButton)
        {
            if (turnManager == null || menuButton == null)
            {
                return null;
            }
            var hud = owner.gameObject.AddComponent<CombatLogHud>();
            hud.turns = turnManager;
            hud.Build(menuButton);
            CombatLog.Clear();
            turnManager.PhaseChanged += hud.OnPhaseChanged;
            CombatLog.Changed += hud.OnLogChanged;
            hud.OnPhaseChanged(turnManager.Phase);
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Player)
                {
                    unit.Eliminated += hud.OnSoldierLost;
                }
            }
            return hud;
        }

        private void Build(Button menuButton)
        {
            openButton = RuntimeUi.CloneButton(menuButton, menuButton.transform.parent, "CombatLogButton", string.Empty);
            openButton.transform.SetSiblingIndex(menuButton.transform.GetSiblingIndex()); // sous les fenêtres, comme MENU
            var menu = (RectTransform)menuButton.transform;
            ((RectTransform)openButton.transform).anchoredPosition = menu.anchoredPosition - new Vector2(menu.rect.width + Spacing, 0f);
            openButton.onClick.AddListener(Toggle);
            openButton.interactable = true;
            Text label = openButton.GetComponentInChildren<Text>(true);
            label.gameObject.AddComponent<KeyLabel>().Configure("JOURNAL ({" + ActionName + "})");

            window = RuntimeUi.CreatePanel("CombatLogWindow", menuButton.transform.parent, new Vector2(0f, 1f), WindowPosition, WindowSize, WindowColor);
            window.SetSiblingIndex(openButton.transform.GetSiblingIndex());
            Text title = RuntimeUi.CreateText("CombatLogTitle", window, label.font, 24, FontStyle.Bold, TextAnchor.UpperLeft, new Vector2(20f, 0f), new Vector2(-20f, -16f));
            title.text = "JOURNAL DU COMBAT";

            RectTransform view = RuntimeUi.CreatePanel("CombatLogView", window, Vector2.zero, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.02f));
            RuntimeUi.Stretch(view, new Vector2(16f, 16f), new Vector2(-16f, -60f));
            view.gameObject.AddComponent<RectMask2D>();
            body = RuntimeUi.CreateText("CombatLogText", view, label.font, FontSize, FontStyle.Normal, TextAnchor.UpperLeft, Vector2.zero, Vector2.zero);
            body.lineSpacing = 1.15f;
            RectTransform content = body.rectTransform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0f, 1f);
            content.offsetMin = new Vector2(6f, 0f);
            content.offsetMax = new Vector2(-6f, 0f);
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            window.gameObject.SetActive(false);
        }

        private void Start()
        {
            toggleAction = InputSystem.actions != null ? InputSystem.actions.FindAction(ActionName) : null;
        }

        private void OnDestroy()
        {
            CombatLog.Changed -= OnLogChanged;
            if (turns != null)
            {
                turns.PhaseChanged -= OnPhaseChanged;
            }
        }

        public void Toggle()
        {
            if (window == null)
            {
                return;
            }
            window.gameObject.SetActive(!IsOpen);
            isDirty = IsOpen;
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Player || phase == TurnPhase.Enemy)
            {
                CombatLog.BeginTurn(turns.TurnNumber, phase == TurnPhase.Player);
            }
            else if (phase == TurnPhase.MissionOver && IsOpen)
            {
                Toggle(); // la place est à l'écran de fin
            }
        }

        private void OnLogChanged() => isDirty = true;

        private void OnSoldierLost(Unit soldier)
        {
            if (!soldier.IsEvacuated)
            {
                CombatLog.Add($"<b>{CombatLog.Name(soldier)} est perdu</b>");
            }
        }

        private void Update()
        {
            if (toggleAction != null && toggleAction.WasPressedThisFrame())
            {
                Toggle();
            }
            else if (IsOpen && !UiEscape.ConsumedThisFrame && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume();
                Toggle();
            }
        }

        // Une seule mise à jour par image, même si une explosion écrit six lignes. Le journal reste sur la dernière.
        private void LateUpdate()
        {
            if (!isDirty || !IsOpen)
            {
                return;
            }
            isDirty = false;
            body.text = CombatLog.Lines.Count > 0 ? CombatLog.Format() : "Rien à raconter pour l'instant.";
            LayoutRebuilder.ForceRebuildLayoutImmediate(body.rectTransform);
            scroll.verticalNormalizedPosition = 0f;
        }
    }
}
