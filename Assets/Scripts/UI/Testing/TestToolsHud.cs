using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Campaign.Testing;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI.Testing
{
    /// <summary>
    /// OUTIL DE TEST (étape 117) : fenêtre ESSAIS de la base. À gauche, la prochaine mission sur mesure (TestMission) ; à droite, des boutons
    /// qui donnent des objets, changent les soldats ou font arriver un événement (CampaignTestTools).
    /// Pour tout retirer à la fin du développement : supprimer les dossiers Testing (Campaign et UI), leurs tests, la ligne TestToolsHud de
    /// BaseScreenView, la ligne TestMission de SquadPreparationHud, la ligne MissionTestHud de PauseMenuHud et BaseClock.Skip.
    /// </summary>
    public sealed class TestToolsHud : MonoBehaviour
    {
        private const float ColumnWidth = 352f;
        private const float Gap = 18f;
        private const float RowStep = 52f;
        private const float RowHeight = 46f;
        private const float HeaderHeight = 124f;
        private const int RowCount = 13;
        private const float FooterHeight = 104f;
        private static readonly Color TestColor = new Color(0.38f, 0.18f, 0.48f, 1f);
        private static readonly Color ToolColor = new Color(0.16f, 0.2f, 0.26f, 1f);
        private static readonly Color ChosenColor = new Color(0.62f, 0.44f, 0.10f, 1f);
        private static readonly Color WindowColor = new Color(0.02f, 0.03f, 0.04f, 1f);
        private static readonly Color ShadeColor = new Color(0f, 0f, 0f, 0.6f);

        /// <summary>Un choix de la mission : son bouton et ce qu'il affiche.</summary>
        private sealed class Choice
        {
            public Button Button;
            public Text Label;
            public Func<string> Format;
            public Func<bool> IsChosen;
        }

        private readonly List<Choice> choices = new List<Choice>();
        private CampaignSettings settings;
        private BaseClock clock;
        private Action openGate;
        private GameObject panel;
        private Text message;
        private Text openLabel;
        private int resumeSpeed = -1;

        internal Button OpenButton { get; private set; }
        public bool IsOpen => panel != null && panel.activeSelf;
        internal string Message => message.text;

        /// <summary>Crée le bouton ESSAIS et sa fenêtre. model : un bouton de l'écran, copié pour tous les autres.</summary>
        public static TestToolsHud Create(CampaignSettings campaignSettings, BaseClock baseClock, Button model, Action openGateWindow)
        {
            if (campaignSettings == null || baseClock == null || model == null)
            {
                return null;
            }
            TestMission.Next = null; // un choix ne survit pas à une mission ni à un chargement
            Transform root = model.transform.parent;
            var hud = root.gameObject.AddComponent<TestToolsHud>();
            hud.settings = campaignSettings;
            hud.clock = baseClock;
            hud.openGate = openGateWindow;
            hud.Build(root, model);
            return hud;
        }

        private void Build(Transform root, Button model)
        {
            OpenButton = RuntimeUi.CloneButton(model, root, "TestToolsOpenButton", "ESSAIS (TEST)");
            OpenButton.transform.SetSiblingIndex(model.transform.GetSiblingIndex()); // sous les fenêtres
            Place(OpenButton, new Vector2(0f, 0f), new Vector2(25f, 152f), new Vector2(230f, 46f), 18, TestColor);
            OpenButton.interactable = true;
            OpenButton.gameObject.SetActive(true);
            OpenButton.onClick.AddListener(Open);
            openLabel = OpenButton.GetComponentInChildren<Text>(true);

            Font font = openLabel.font;
            var center = new Vector2(0.5f, 0.5f);
            RectTransform shade = RuntimeUi.CreatePanel("TestToolsPanel", root, center, Vector2.zero, Vector2.zero, ShadeColor);
            RuntimeUi.Stretch(shade, Vector2.zero, Vector2.zero);
            panel = shade.gameObject;
            RectTransform window = RuntimeUi.CreatePanel("TestToolsWindow", shade, center, Vector2.zero,
                new Vector2(4f * ColumnWidth + 5f * Gap, HeaderHeight + RowCount * RowStep + FooterHeight), WindowColor);
            RuntimeUi.CreateText("TestToolsTitle", window, font, 32, FontStyle.Bold, TextAnchor.UpperLeft, Vector2.zero, new Vector2(0f, -20f)).text =
                "    ESSAIS (outils provisoires du développement)";

            AddHeader(window, font, 0, "PROCHAINE MISSION");
            AddHeader(window, font, 1, "RESSOURCES");
            AddHeader(window, font, 2, "SOLDATS");
            AddHeader(window, font, 3, "ÉVÉNEMENTS");
            BuildMissionChoices(window, model);
            AddTools(window, model, 1, CampaignTestTools.Resources);
            AddTools(window, model, 2, CampaignTestTools.Soldiers);
            AddTools(window, model, 3, CampaignTestTools.Events);

            message = RuntimeUi.CreateText("TestToolsMessage", window, font, 21, FontStyle.Normal, TextAnchor.LowerLeft, new Vector2(Gap, 16f), new Vector2(-700f, 0f));
            message.alignment = TextAnchor.LowerLeft;
            Button close = RuntimeUi.CloneButton(model, window, "TestToolsCloseButton", "FERMER (Échap)");
            Place(close, new Vector2(1f, 0f), new Vector2(-Gap, 18f), new Vector2(220f, 62f), 20, ToolColor);
            close.onClick.AddListener(Close);
            Button gate = RuntimeUi.CloneButton(model, window, "TestToolsGateButton", "OUVRIR LA PORTE");
            Place(gate, new Vector2(1f, 0f), new Vector2(-Gap - 230f, 18f), new Vector2(240f, 62f), 20, new Color(0.12f, 0.30f, 0.42f, 1f));
            gate.onClick.AddListener(OpenGate);
            Button clear = RuntimeUi.CloneButton(model, window, "TestToolsClearButton", "EFFACER");
            Place(clear, new Vector2(1f, 0f), new Vector2(-Gap - 480f, 18f), new Vector2(170f, 62f), 20, ToolColor);
            clear.onClick.AddListener(ClearMission);
            panel.SetActive(false);
        }

        private static void Place(Button button, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            button.interactable = true;
            button.image.color = color;
            Text label = button.GetComponentInChildren<Text>(true);
            label.fontSize = fontSize;
            label.resizeTextForBestFit = false;
        }

        private static void AddHeader(RectTransform window, Font font, int column, string text)
        {
            RuntimeUi.CreateText("TestToolsHeader_" + column, window, font, 22, FontStyle.Bold, TextAnchor.UpperLeft,
                new Vector2(GetX(column), 0f), new Vector2(0f, -86f)).text = text;
        }

        private static float GetX(int column) => Gap + column * (ColumnWidth + Gap);

        private static Button AddRow(RectTransform window, Button model, string buttonName, int column, int row, string text, UnityEngine.Events.UnityAction clicked)
        {
            Button button = RuntimeUi.CloneButton(model, window, buttonName, text);
            Place(button, new Vector2(0f, 1f), new Vector2(GetX(column), -HeaderHeight - row * RowStep), new Vector2(ColumnWidth, RowHeight), 19, ToolColor);
            button.onClick.AddListener(clicked);
            return button;
        }

        private void AddTools(RectTransform window, Button model, int column, TestTool[] tools)
        {
            for (int i = 0; i < tools.Length; i++)
            {
                TestTool tool = tools[i];
                AddRow(window, model, $"TestTool_{column}_{i + 1}", column, i, tool.Label, () => Run(tool));
            }
        }

        // ------------------------------------------------------------------
        // Mission sur mesure
        // ------------------------------------------------------------------

        private static TestMission Mission => TestMission.Next ??= new TestMission();

        private void BuildMissionChoices(RectTransform window, Button model)
        {
            AddCycle(window, model, "Type", () => "Type : " + (Current.Type.HasValue ? MissionTypeRules.GetName(Current.Type.Value) : "celui de l'adresse"),
                () => Current.Type.HasValue, () => Mission.Type = Next(Mission.Type, GetTypes()));
            AddCycle(window, model, "Threat", () => "Menace : " + (Current.Threat > 0 ? Current.Threat.ToString() : "celle de la campagne"),
                () => Current.Threat > 0, () => Mission.Threat = (Mission.Threat + 1) % (EnemyForceRules.MaxLevel + 1));
            AddCycle(window, model, "Setting", () => "Décor : " + TestMission.GetSettingName(Current.Setting),
                () => Current.Setting != MissionSetting.Address,
                () => Mission.Setting = (MissionSetting)(((int)Mission.Setting + 1) % Enum.GetValues(typeof(MissionSetting)).Length));
            AddCycle(window, model, "Time", () => "Moment : " + TestMission.GetTimeName(Current.Time),
                () => Current.Time.HasValue, () => Mission.Time = Next(Mission.Time, (TimeOfDay[])Enum.GetValues(typeof(TimeOfDay))));
            AddCycle(window, model, "Condition", () => "Condition : " + (!Current.Condition.HasValue ? "au hasard"
                    : Current.Condition.Value == MissionCondition.None ? "aucune" : MissionConditionRules.GetName(Current.Condition.Value)),
                () => Current.Condition.HasValue, () => Mission.Condition = Next(Mission.Condition, (MissionCondition[])Enum.GetValues(typeof(MissionCondition))));
            AddToggle(window, model, "Canon de défense", () => Current.Cannon, () => Mission.Cannon = !Mission.Cannon);
            AddToggle(window, model, "Anneaux de transport", () => Current.Rings, () => Mission.Rings = !Mission.Rings);
            AddCycle(window, model, "Roof", () => "Sur un toit : " + (Current.Sniper ? "tireur d'élite" : Current.Lookout ? "guetteur" : "au hasard"),
                () => Current.Lookout || Current.Sniper, () => (Mission.Lookout, Mission.Sniper) = (!Mission.Lookout && !Mission.Sniper, Mission.Lookout));
            AddToggle(window, model, "Planeur de la mort", () => Current.Glider, () => Mission.Glider = !Mission.Glider);
            AddToggle(window, model, "Ashrak", () => Current.Ashrak, () => Mission.Ashrak = !Mission.Ashrak);
            AddToggle(window, model, "Goa'uld infiltré (évacuation)", () => Current.Infiltrator, () => Mission.Infiltrator = !Mission.Infiltrator);
            AddToggle(window, model, "Prêtre goa'uld (Nish'ta)", () => Current.Priest, () => Mission.Priest = !Mission.Priest);
        }

        /// <summary>Choix en cours, sans en créer (pour les textes).</summary>
        private static TestMission Current => TestMission.Next ?? Empty;
        private static readonly TestMission Empty = new TestMission();

        /// <summary>Tous les types, sauf les combats dans la base : ils ont leurs boutons dans ÉVÉNEMENTS.</summary>
        private static MissionType[] GetTypes() => Array.FindAll((MissionType[])Enum.GetValues(typeof(MissionType)),
            type => type != MissionType.BaseDefense && type != MissionType.Recapture);

        /// <summary>Valeur suivante de la liste ; après la dernière, plus de choix.</summary>
        private static T? Next<T>(T? value, T[] values) where T : struct
        {
            int index = value.HasValue ? Array.IndexOf(values, value.Value) : -1;
            return index + 1 < values.Length ? values[index + 1] : (T?)null;
        }

        private void AddToggle(RectTransform window, Button model, string text, Func<bool> isOn, Action change)
        {
            AddCycle(window, model, text, () => text + (isOn() ? " : oui" : string.Empty), isOn, change);
        }

        private void AddCycle(RectTransform window, Button model, string choiceName, Func<string> format, Func<bool> isChosen, Action change)
        {
            var choice = new Choice { Format = format, IsChosen = isChosen };
            choice.Button = AddRow(window, model, "TestChoice_" + (choices.Count + 1), 0, choices.Count, string.Empty, () =>
            {
                change();
                RefreshChoices();
            });
            choice.Label = choice.Button.GetComponentInChildren<Text>(true);
            choices.Add(choice);
        }

        private void RefreshChoices()
        {
            foreach (Choice choice in choices)
            {
                choice.Label.text = choice.Format();
                choice.Button.image.color = choice.IsChosen() ? ChosenColor : ToolColor;
            }
            string text = Current.Format();
            if (text.Length == 0)
            {
                TestMission.Next = null;
            }
            message.text = text.Length == 0 ? "Choisissez la prochaine mission, ou cliquez une action."
                : $"Prochaine mission : {text}.\nElle remplace une mission ordinaire ; une option impossible pour ce type est ignorée.";
            openLabel.text = text.Length == 0 ? "ESSAIS (TEST)" : "MISSION D'ESSAI PRÊTE";
        }

        private void ClearMission()
        {
            TestMission.Next = null;
            RefreshChoices();
        }

        private void OpenGate()
        {
            Close();
            openGate?.Invoke();
        }

        // ------------------------------------------------------------------
        // Actions
        // ------------------------------------------------------------------

        private void Run(TestTool tool)
        {
            CampaignState state = CampaignSession.Current;
            string result = tool.Run(state, settings);
            Debug.Log($"[TestToolsHud] {tool.Label} : {result}", this);
            clock.Skip(tool.Hours);
            message.text = result;
            if (BaseClock.IsBlocked(state) || CampaignBaseAttack.IsUnderAttack(state))
            {
                Close(); // une nouvelle est à lire, ou la base est attaquée
            }
        }

        private void Update()
        {
            if (IsOpen && !UiEscape.ConsumedThisFrame && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume();
                Close();
            }
        }

        public void Open()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || IsOpen || BaseClock.IsBlocked(state) || CampaignBaseAttack.IsUnderAttack(state))
            {
                return;
            }
            resumeSpeed = clock.SpeedIndex;
            clock.Pause();
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            RefreshChoices();
        }

        public void Close()
        {
            panel.SetActive(false);
            if (resumeSpeed > 0)
            {
                clock.SetSpeed(resumeSpeed);
            }
            resumeSpeed = -1;
        }
    }
}
