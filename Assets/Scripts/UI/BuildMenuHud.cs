using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Bouton CONSTRUIRE et liste des constructions (validé le 2026-12-22) : couloir, puis chaque salle constructible
    /// avec son prix, sa durée et son énergie. Un choix ferme la liste et lance l'aperçu de placement.
    /// La liste est créée au lancement à partir d'un modèle de bouton : une nouvelle salle (fiche RoomData avec un prix)
    /// y apparaît sans rien changer ici. Pendant un placement, le bouton devient ANNULER.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BuildMenuHud : MonoBehaviour
    {
        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseConstructionController construction;
        [SerializeField] private Button toggleButton;
        [SerializeField] private Text toggleLabel;
        [SerializeField] private GameObject listPanel;
        [Tooltip("Parent des entrées (avec un VerticalLayoutGroup).")]
        [SerializeField] private RectTransform entriesParent;
        [Tooltip("Modèle d'une entrée (bouton avec un texte), caché.")]
        [SerializeField] private Button entryTemplate;
        [SerializeField] private Text hintLabel;

        private readonly List<Button> entries = new List<Button>();

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, BaseConstructionController constructionController, Button toggle, Text toggleText,
            GameObject panel, RectTransform parent, Button template, Text hint)
        {
            settings = campaignSettings;
            construction = constructionController;
            toggleButton = toggle;
            toggleLabel = toggleText;
            listPanel = panel;
            entriesParent = parent;
            entryTemplate = template;
            hintLabel = hint;
        }

        /// <summary>« Caserne — 150 000 $ — 5 j — énergie −2 ».</summary>
        public static string FormatRoomEntry(RoomData room)
        {
            if (room == null)
            {
                return string.Empty;
            }
            string energy = room.Energy > 0 ? $" — énergie +{room.Energy}" : room.Energy < 0 ? $" — énergie −{-room.Energy}" : string.Empty;
            return $"{room.DisplayName} — {CampaignRules.FormatBudget(room.BuildCost)} — {room.BuildDays} j{energy}";
        }

        private void Awake()
        {
            listPanel?.SetActive(false);
            if (entryTemplate != null)
            {
                entryTemplate.gameObject.SetActive(false);
            }
            CreateEntries();
            UpdateToggle();
        }

        private void OnEnable()
        {
            toggleButton?.onClick.AddListener(OnToggle);
            if (construction != null)
            {
                construction.ModeChanged += OnModeChanged;
            }
        }

        private void OnDisable()
        {
            toggleButton?.onClick.RemoveListener(OnToggle);
            if (construction != null)
            {
                construction.ModeChanged -= OnModeChanged;
            }
        }

        private void CreateEntries()
        {
            if (settings == null || construction == null || entryTemplate == null || entriesParent == null)
            {
                return;
            }
            ConstructionPrices prices = settings.ConstructionPrices;
            AddEntry($"Couloir — {CampaignRules.FormatBudget(prices.CorridorCost)} — {BaseConstruction.FormatDuration(prices.CorridorHours)}",
                construction.BeginCorridorPlacement);
            foreach (RoomData room in settings.Rooms)
            {
                // Les salles sans prix (porte, commandement) ne se construisent pas.
                if (room == null || room.BuildCost <= 0)
                {
                    continue;
                }
                RoomData chosen = room;
                AddEntry(FormatRoomEntry(room), () => construction.BeginRoomPlacement(chosen));
            }
        }

        private void AddEntry(string text, UnityEngine.Events.UnityAction onChosen)
        {
            Button entry = Instantiate(entryTemplate, entriesParent);
            entry.name = "Entry_" + entries.Count;
            entry.gameObject.SetActive(true);
            Text label = entry.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.text = text;
            }
            entry.onClick.AddListener(() =>
            {
                listPanel?.SetActive(false);
                onChosen();
            });
            entries.Add(entry);
        }

        private void OnToggle()
        {
            if (construction != null && construction.Mode != BaseConstructionController.PlacementMode.None)
            {
                construction.CancelPlacement();
                return;
            }
            if (listPanel != null)
            {
                listPanel.SetActive(!listPanel.activeSelf);
            }
        }

        private void OnModeChanged(BaseConstructionController.PlacementMode mode)
        {
            UpdateToggle();
        }

        private void UpdateToggle()
        {
            bool placing = construction != null && construction.Mode != BaseConstructionController.PlacementMode.None;
            if (toggleLabel != null)
            {
                toggleLabel.text = placing ? "ANNULER" : "CONSTRUIRE";
            }
            if (hintLabel != null)
            {
                string advice = placing && construction.PlacedRoom != null && settings != null
                    ? RoomNeighbors.FormatAdvice(construction.PlacedRoom.Type, settings.StaffRules) : string.Empty; // étape 141
                hintLabel.text = (advice.Length > 0 ? $"<color=#8FE08F>{advice}</color>\n" : string.Empty)
                    + (placing ? "Clic gauche : construire — Clic droit ou Échap : annuler" : "Survolez la roche pour creuser");
            }
        }
    }
}
