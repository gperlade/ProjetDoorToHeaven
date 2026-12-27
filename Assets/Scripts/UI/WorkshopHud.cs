using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre ATELIER (étape 47), ouverte par le bouton ATELIER de la base ou depuis la fiche de l'atelier.
    /// À gauche, ce qui peut être fabriqué (les fabrications à rechercher sont grisées) ; à droite, le produit choisi
    /// (caractéristiques, classes, prix, durée) et la file des commandes, avec un bouton pour annuler chacune.
    /// Le temps est en pause tant que la fenêtre est ouverte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorkshopHud : MonoBehaviour
    {
        private const string LogPrefix = "[WorkshopHud] ";
        private const string MutedColor = "#8A8A8A";
        private const string LockedColor = "#6A6A6A";
        private const string HighlightColor = "#E0B45A";
        private const string SuccessColor = "#8CFF8C";
        private const string ErrorColor = "#FF7F6E";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseClock clock;
        [SerializeField] private Button openButton;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text infoLabel;

        [Header("Fabrications")]
        [SerializeField] private RectTransform listContent;
        [SerializeField] private PersonnelRow rowTemplate;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailsLabel;
        [SerializeField] private Text messageLabel;
        [SerializeField] private Button orderButton;

        [Header("File des commandes")]
        [SerializeField] private Text queueTitle;
        [SerializeField] private RectTransform queueContent;
        [SerializeField] private PersonnelRow queueTemplate;

        private readonly List<GameObject> lines = new List<GameObject>();
        private readonly List<GameObject> queueLines = new List<GameObject>();
        private WorkshopRecipe selected;
        private int resumeSpeed = -1;
        private string lastMessage = string.Empty;

        /// <summary>Prévient qu'une fabrication a été commandée ou annulée (budget et matériaux changés).</summary>
        public event Action Changed;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur : fenêtre.</summary>
        public void Configure(CampaignSettings campaignSettings, BaseClock baseClock, Button open, GameObject panelRoot, Button close, Text info)
        {
            settings = campaignSettings;
            clock = baseClock;
            openButton = open;
            panel = panelRoot;
            closeButton = close;
            infoLabel = info;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : liste et produit choisi.</summary>
        public void ConfigureDetails(RectTransform content, PersonnelRow row, Text title, Text details, Text message, Button order)
        {
            listContent = content;
            rowTemplate = row;
            titleLabel = title;
            detailsLabel = details;
            messageLabel = message;
            orderButton = order;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : file des commandes.</summary>
        public void ConfigureQueue(Text title, RectTransform content, PersonnelRow row)
        {
            queueTitle = title;
            queueContent = content;
            queueTemplate = row;
        }

        private void Awake()
        {
            panel?.SetActive(false);
            rowTemplate?.gameObject.SetActive(false);
            queueTemplate?.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            openButton?.onClick.AddListener(Open);
            closeButton?.onClick.AddListener(Close);
            orderButton?.onClick.AddListener(OrderSelected);
        }

        private void OnDisable()
        {
            openButton?.onClick.RemoveListener(Open);
            closeButton?.onClick.RemoveListener(Close);
            orderButton?.onClick.RemoveListener(OrderSelected);
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                Close();
            }
        }

        public void Open()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || panel == null || BaseClock.IsBlocked(state) || IsOpen)
            {
                return;
            }
            if (clock != null)
            {
                resumeSpeed = clock.SpeedIndex;
                clock.Pause();
            }
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            lastMessage = string.Empty;
            if (selected == null || !CampaignWorkshop.IsUnlocked(state, selected))
            {
                selected = FindFirstUnlocked(state);
            }
            Refresh();
        }

        /// <summary>Ferme la fenêtre et rend au temps sa vitesse d'avant.</summary>
        public void Close()
        {
            panel?.SetActive(false);
            if (clock != null && resumeSpeed > 0)
            {
                clock.SetSpeed(resumeSpeed);
            }
            resumeSpeed = -1;
        }

        private WorkshopRecipe FindFirstUnlocked(CampaignState state)
        {
            IReadOnlyList<WorkshopRecipe> recipes = settings.TechnologyRules.Recipes;
            for (int i = 0; i < recipes.Count; i++)
            {
                if (CampaignWorkshop.IsUnlocked(state, recipes[i]) && CampaignWorkshop.IsListed(state, recipes[i], settings.TechnologyRules))
                {
                    return recipes[i];
                }
            }
            return recipes.Count > 0 ? recipes[0] : null;
        }

        /// <summary>Montre une fabrication (bouton VOIR ; public pour les tests).</summary>
        public void Select(WorkshopRecipe recipe)
        {
            selected = recipe;
            lastMessage = string.Empty;
            Refresh();
        }

        private void OrderSelected()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || selected == null)
            {
                return;
            }
            ProductionCheck check = CampaignWorkshop.TryOrder(state, selected, settings.TechnologyRules);
            if (check != ProductionCheck.Ok)
            {
                lastMessage = $"<color={ErrorColor}>{WorkshopText.FormatCheck(check)}</color>";
                Refresh();
                return;
            }
            lastMessage = $"<color={SuccessColor}>Commandé : {selected.DisplayName}.</color>";
            NotifyChanged();
        }

        private void CancelOrder(int index)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || !CampaignWorkshop.Cancel(state, index, settings.TechnologyRules))
            {
                return;
            }
            lastMessage = "Commande annulée, prix et matériaux rendus.";
            NotifyChanged();
        }

        private void NotifyChanged()
        {
            CampaignSession.MarkDirty();
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
            Refresh();
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------
        // Affichage
        // ------------------------------------------------------------------

        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || !IsOpen)
            {
                return;
            }
            TechnologyRules rules = settings.TechnologyRules;
            SetText(infoLabel, $"Budget : {CampaignRules.FormatBudget(state.budget)}     {CampaignMaterials.FormatStock(state)}");
            RefreshList(state, rules);
            RefreshDetails(state, rules);
            RefreshQueue(state, rules);
        }

        /// <summary>D'abord ce qui peut être fabriqué, puis ce qui reste à rechercher.</summary>
        private void RefreshList(CampaignState state, TechnologyRules rules)
        {
            UiList.Clear(lines);
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (WorkshopRecipe recipe in rules.Recipes)
                {
                    bool unlocked = CampaignWorkshop.IsUnlocked(state, recipe);
                    if (unlocked != (pass == 0) || !CampaignWorkshop.IsListed(state, recipe, rules))
                    {
                        continue;
                    }
                    WorkshopRecipe target = recipe;
                    string label = WorkshopText.FormatName(state, recipe);
                    string status = WorkshopText.FormatStatus(state, recipe);
                    string text = recipe == selected ? $"<color={HighlightColor}><b>{label}</b>\n{status}</color>"
                        : unlocked ? $"<b>{label}</b>\n<color={MutedColor}>{status}</color>"
                        : $"<color={LockedColor}><b>{label}</b>\n{status}</color>";
                    PersonnelRow row = UiList.AddRow(lines, rowTemplate, listContent, text, recipe == selected ? null : () => Select(target), null);
                    row?.SetButtonTexts("VOIR", null);
                }
            }
        }

        private void RefreshDetails(CampaignState state, TechnologyRules rules)
        {
            if (selected == null)
            {
                SetText(titleLabel, "Rien à fabriquer");
                SetText(detailsLabel, string.Empty);
                SetText(messageLabel, string.Empty);
                orderButton?.gameObject.SetActive(false);
                return;
            }
            SetText(titleLabel, selected.DisplayName);
            SetText(detailsLabel, WorkshopText.FormatDetails(state, selected, rules, settings.ArmoryRules, FormatUsers(selected)));
            ProductionCheck check = CampaignWorkshop.Check(state, selected, rules);
            if (orderButton != null)
            {
                orderButton.gameObject.SetActive(true);
                orderButton.interactable = check == ProductionCheck.Ok;
            }
            SetText(messageLabel, lastMessage.Length > 0 ? lastMessage
                : check == ProductionCheck.Ok ? string.Empty : $"<color={ErrorColor}>{WorkshopText.FormatCheck(check)}</color>");
        }

        /// <summary>Classes qui peuvent porter l'arme fabriquée (vide pour une armure ou un objet : tout le monde).</summary>
        private string FormatUsers(WorkshopRecipe recipe)
        {
            ArmoryOffer offer = settings.ArmoryRules.Find(recipe.ProductId);
            if (offer == null || offer.Slot != EquipmentSlot.Weapon || settings.Classes == null)
            {
                return string.Empty;
            }
            var names = new List<string>();
            foreach (SoldierClassData classData in settings.Classes)
            {
                if (classData != null && settings.ArmoryRules.IsWeaponAllowed(classData.name, offer))
                {
                    names.Add(classData.DisplayName);
                }
            }
            return string.Join(", ", names) + (ArmoryRules.Fits(EquipmentSlot.Sidearm, offer) ? " ; en seconde arme : toutes les classes" : string.Empty);
        }

        private void RefreshQueue(CampaignState state, TechnologyRules rules)
        {
            UiList.Clear(queueLines);
            int count = state.production != null ? state.production.Count : 0;
            SetText(queueTitle, count == 0 ? "FILE DE FABRICATION : vide" : $"FILE DE FABRICATION : {count} / {CampaignWorkshop.MaxOrders}");
            for (int i = 0; i < count; i++)
            {
                int index = i;
                PersonnelRow row = UiList.AddRow(queueLines, queueTemplate, queueContent, WorkshopText.FormatOrder(state, i, rules), () => CancelOrder(index), null);
                row?.SetButtonTexts("ANNULER", null);
            }
        }

        private static void SetText(Text label, string value)
        {
            if (label != null)
            {
                label.text = value;
            }
        }
    }
}
