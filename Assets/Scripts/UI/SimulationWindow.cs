using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = System.Random;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre SIMULATION du menu principal (étape 155) : une ligne par choix, changée avec deux flèches, l'explication à droite, puis LANCER.
    /// Créée par le menu principal, à partir d'un de ses boutons. Les règles sont dans TrainingSimulation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SimulationWindow : MonoBehaviour
    {
        private const float RowHeight = 68f;
        private const float FirstRow = 250f;
        private static readonly Color BackColor = new Color(0.06f, 0.08f, 0.11f, 1f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        private static readonly Color StartColor = new Color(0.62f, 0.44f, 0.10f, 0.95f);
        private static readonly Color HintColor = new Color(0.72f, 0.75f, 0.80f);
        private static readonly Color ResultColor = new Color(1f, 0.84f, 0.45f);
        private static readonly TimeOfDay?[] Times = { null, TimeOfDay.Day, TimeOfDay.Dawn, TimeOfDay.Dusk, TimeOfDay.Night };
        private static readonly Random SharedRandom = new Random();

        private sealed class Row
        {
            public Func<string> GetText;
            public Text Label;
        }

        private readonly List<Row> rows = new List<Row>();
        private Font font;
        private Button buttonModel;
        private Text details;
        private Text result;
        private string dayName = string.Empty;

        /// <summary>Choix en cours.</summary>
        public SimulationSetup Setup { get; private set; } = new SimulationSetup();

        /// <summary>Carte de la simulation : la même graine redonne la même mission.</summary>
        public int Seed { get; private set; }

        public bool IsOpen => gameObject.activeSelf;

        /// <summary>LANCER : le menu principal charge la mission.</summary>
        public event Action Launched;

        /// <summary>Fenêtre fermée, par-dessus parent. model : bouton dont elle copie l'aspect.</summary>
        public static SimulationWindow Create(Transform parent, Button model)
        {
            RectTransform root = RuntimeUi.CreatePanel("SimulationWindow", parent, Vector2.zero, Vector2.zero, Vector2.zero, BackColor);
            RuntimeUi.Stretch(root, Vector2.zero, Vector2.zero);
            var window = root.gameObject.AddComponent<SimulationWindow>();
            window.Build(model);
            root.gameObject.SetActive(false);
            return window;
        }

        private void Build(Button model)
        {
            buttonModel = model;
            font = model.GetComponentInChildren<Text>(true).font;
            AddText("Title", 46, FontStyle.Bold, TextAnchor.MiddleCenter, new Vector2(0f, 440f), new Vector2(1400f, 60f), Color.white).text = "SIMULATION D'ENTRAÎNEMENT";
            AddText("Help", 24, FontStyle.Normal, TextAnchor.MiddleCenter, new Vector2(0f, 385f), new Vector2(1600f, 36f), HintColor).text =
                "Une mission libre, sans campagne à gérer. L'équipe est créée pour l'occasion, et rien n'est sauvegardé.";
            result = AddText("Result", 26, FontStyle.Bold, TextAnchor.MiddleCenter, new Vector2(0f, 335f), new Vector2(1700f, 36f), ResultColor);

            AddRow("Mission", () => Setup.Type.HasValue ? MissionTypeRules.GetName(Setup.Type.Value) : "Au hasard",
                step => Setup.Type = TrainingSimulation.GetNextType(Setup.Type, Setup.Setting, step));
            AddRow("Décor", () => Setup.Setting == MissionSetting.Address ? "Au hasard" : Capitalize(CustomMission.GetSettingName(Setup.Setting)),
                step => Setup.Setting = (MissionSetting)Turn((int)Setup.Setting, step, Enum.GetValues(typeof(MissionSetting)).Length));
            AddRow("Moment", () => Capitalize(CustomMission.GetTimeName(Setup.Time)), step => Setup.Time = Times[Turn(Array.IndexOf(Times, Setup.Time), step, Times.Length)]);
            AddRow("Conditions", () => !Setup.Condition.HasValue ? "Au hasard" : Setup.Condition.Value == MissionCondition.None ? "Aucune" : MissionConditionRules.GetName(Setup.Condition.Value),
                ChangeCondition);
            AddRow("Niveau ennemi", () => $"{Setup.Threat} sur {EnemyForceRules.MaxLevel}",
                step => Setup.Threat = 1 + Turn(Setup.Threat - 1, step, EnemyForceRules.MaxLevel));
            AddRow("Ennemis rares", () => Capitalize(TrainingSimulation.GetFoesName(Setup.Foes)), step => Setup.Foes = (SimulationFoes)Turn((int)Setup.Foes, step, 3));
            AddRow("Équipe", () => $"{Setup.Soldiers} places", step => Setup.Soldiers = SimulationSetup.MinSoldiers
                + Turn(Setup.Soldiers - SimulationSetup.MinSoldiers, step, SimulationSetup.MaxSoldiers - SimulationSetup.MinSoldiers + 1));
            AddRow("Expérience", () => Capitalize(TrainingSimulation.GetSquadName(Setup.Squad)), step => Setup.Squad = (SimulationSquad)Turn((int)Setup.Squad, step, 4));
            AddRow("Appui", () => Capitalize(TrainingSimulation.GetSupportName(Setup.Support)), step => Setup.Support = (SimulationSupport)Turn((int)Setup.Support, step, 4));

            details = AddText("Details", 25, FontStyle.Normal, TextAnchor.UpperLeft, new Vector2(495f, -20f), new Vector2(790f, 610f), Color.white);
            details.lineSpacing = 1.15f;

            AddButton("StartButton", "LANCER", new Vector2(-600f, -430f), new Vector2(380f, 84f), StartColor, () => Launched?.Invoke());
            AddButton("DayButton", "EXERCICE DU JOUR", new Vector2(-190f, -430f), new Vector2(400f, 84f), ButtonColor, ChooseDay);
            AddButton("RandomButton", "TOUT AU HASARD", new Vector2(230f, -430f), new Vector2(400f, 84f), ButtonColor, ChooseRandomly);
            AddButton("BackButton", "RETOUR", new Vector2(620f, -430f), new Vector2(340f, 84f), ButtonColor, Close);
        }

        private Text AddText(string objectName, int size, FontStyle style, TextAnchor alignment, Vector2 position, Vector2 area, Color color)
        {
            Text text = RuntimeUi.CreateText(objectName, transform, font, size, style, alignment, Vector2.zero, Vector2.zero);
            Place(text.rectTransform, position, area);
            text.color = color;
            text.supportRichText = true;
            return text;
        }

        private void AddButton(string objectName, string label, Vector2 position, Vector2 size, Color color, UnityEngine.Events.UnityAction clicked)
        {
            Button button = RuntimeUi.CloneButton(buttonModel, transform, objectName, label);
            Place((RectTransform)button.transform, position, size);
            button.targetGraphic.color = color;
            button.interactable = true;
            button.onClick.AddListener(clicked);
        }

        /// <summary>« Mission   ◄  Capture  ► ».</summary>
        private void AddRow(string title, Func<string> getText, Action<int> change)
        {
            float y = FirstRow - rows.Count * RowHeight;
            string key = "Row" + rows.Count;
            AddText(key + "_Title", 26, FontStyle.Normal, TextAnchor.MiddleLeft, new Vector2(-710f, y), new Vector2(260f, 50f), HintColor).text = title;
            AddButton(key + "_Previous", "◄", new Vector2(-545f, y), new Vector2(60f, 56f), ButtonColor, () => Change(change, -1));
            AddButton(key + "_Next", "►", new Vector2(-15f, y), new Vector2(60f, 56f), ButtonColor, () => Change(change, 1));
            rows.Add(new Row
            {
                GetText = getText,
                Label = AddText(key + "_Value", 28, FontStyle.Bold, TextAnchor.MiddleCenter, new Vector2(-280f, y), new Vector2(450f, 50f), Color.white)
            });
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static int Turn(int value, int step, int count) => (value + step + count) % count;

        private static string Capitalize(string text) => string.IsNullOrEmpty(text) ? string.Empty : char.ToUpperInvariant(text[0]) + text.Substring(1);

        // ------------------------------------------------------------------
        // Choix
        // ------------------------------------------------------------------

        public void Open()
        {
            Setup = TrainingSimulation.Last.Clone();
            Renew();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Refresh();
        }

        public void Close() => gameObject.SetActive(false);

        internal void Change(Action<int> change, int step)
        {
            change(step);
            TrainingSimulation.Normalize(Setup);
            Renew();
            Refresh();
        }

        /// <summary>Une autre carte, et plus l'exercice du jour.</summary>
        private void Renew()
        {
            Seed = MissionPlanner.NewSeed(SharedRandom);
            dayName = string.Empty;
        }

        private void ChangeCondition(int step)
        {
            MissionCondition[] all = TrainingSimulation.Conditions;
            int index = !Setup.Condition.HasValue ? 0 : Setup.Condition.Value == MissionCondition.None ? 1 : Array.IndexOf(all, Setup.Condition.Value) + 2;
            index = Turn(index, step, all.Length + 2);
            Setup.Condition = index == 0 ? (MissionCondition?)null : index == 1 ? MissionCondition.None : all[index - 2];
        }

        private void ChooseDay()
        {
            DateTime today = DateTime.Today;
            Setup = TrainingSimulation.CreateForDay(today, out int seed);
            Seed = seed;
            dayName = CampaignRules.FormatDate(today);
            Refresh();
        }

        private void ChooseRandomly()
        {
            Setup = TrainingSimulation.CreateRandom(SharedRandom);
            Renew();
            Refresh();
        }

        private void Refresh()
        {
            foreach (Row row in rows)
            {
                row.Label.text = row.GetText();
            }
            result.text = TrainingSimulation.LastResult.Length > 0 ? "Dernière simulation : " + TrainingSimulation.LastResult : string.Empty;
            details.text = TrainingSimulation.Describe(Setup, dayName);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !UiEscape.ConsumedThisFrame)
            {
                UiEscape.Consume();
                Close();
            }
        }
    }
}
