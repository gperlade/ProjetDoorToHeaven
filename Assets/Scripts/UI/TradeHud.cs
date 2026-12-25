using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre COMPTOIR D'ÉCHANGE (étape 58), ouverte par le bouton COMPTOIR de la base une fois le comptoir connu.
    /// À gauche, ce que la base peut vendre : + et − composent un panier, le bouton VENDRE le valide. À droite, les offres du mois.
    /// Le temps est en pause tant que la fenêtre est ouverte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TradeHud : MonoBehaviour
    {
        private const string LogPrefix = "[TradeHud] ";
        private const string MutedColor = "#8A8A8A";
        private const string SuccessColor = "#8CFF8C";
        private const string ErrorColor = "#FF7F6E";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseClock clock;
        [SerializeField] private Button openButton;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text infoLabel;
        [SerializeField] private Text messageLabel;

        [Header("Vente")]
        [SerializeField] private Text demandLabel;
        [SerializeField] private RectTransform sellContent;
        [SerializeField] private PersonnelRow sellTemplate;
        [SerializeField] private Button sellButton;
        [SerializeField] private Text sellLabel;

        [Header("Offres du mois")]
        [SerializeField] private RectTransform offerContent;
        [SerializeField] private PersonnelRow offerTemplate;

        private readonly Dictionary<string, int> basket = new Dictionary<string, int>();
        private readonly List<GameObject> sellLines = new List<GameObject>();
        private readonly List<GameObject> offerLines = new List<GameObject>();
        private readonly List<DiscoveredAddress> found = new List<DiscoveredAddress>();
        private readonly List<BaseRoomRecord> disabledRooms = new List<BaseRoomRecord>();
        private int resumeSpeed = -1;
        private string lastMessage = string.Empty;

        /// <summary>Prévient qu'une vente ou un achat a été fait (budget, matériaux, stock ou recrues changés).</summary>
        public event Action Changed;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur : fenêtre.</summary>
        public void Configure(CampaignSettings campaignSettings, BaseClock baseClock, Button open, GameObject panelRoot, Button close, Text info, Text message)
        {
            settings = campaignSettings;
            clock = baseClock;
            openButton = open;
            panel = panelRoot;
            closeButton = close;
            infoLabel = info;
            messageLabel = message;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : listes de vente et d'achat.</summary>
        public void ConfigureLists(Text demand, RectTransform sellList, PersonnelRow sellRow, Button sell, Text sellText, RectTransform offerList, PersonnelRow offerRow)
        {
            demandLabel = demand;
            sellContent = sellList;
            sellTemplate = sellRow;
            sellButton = sell;
            sellLabel = sellText;
            offerContent = offerList;
            offerTemplate = offerRow;
        }

        private TradeRules Rules => settings != null ? settings.StoryRules.Trade : null;

        private void Awake()
        {
            panel?.SetActive(false);
            sellTemplate?.gameObject.SetActive(false);
            offerTemplate?.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            openButton?.onClick.AddListener(Open);
            closeButton?.onClick.AddListener(Close);
            sellButton?.onClick.AddListener(SellBasket);
            if (clock != null)
            {
                clock.TimeAdvanced += RefreshButton;
            }
        }

        private void OnDisable()
        {
            openButton?.onClick.RemoveListener(Open);
            closeButton?.onClick.RemoveListener(Close);
            sellButton?.onClick.RemoveListener(SellBasket);
            if (clock != null)
            {
                clock.TimeAdvanced -= RefreshButton;
            }
        }

        private void Start()
        {
            RefreshButton();
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                Close();
            }
        }

        /// <summary>Le bouton reste gris tant que la base ne connaît pas le comptoir.</summary>
        private void RefreshButton()
        {
            if (openButton != null)
            {
                openButton.interactable = Rules != null && CampaignTrade.IsOpen(CampaignSession.Current);
            }
        }

        public void Open()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || Rules == null || panel == null || !CampaignTrade.IsOpen(state) || BaseClock.IsBlocked(state) || IsOpen)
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
            basket.Clear();
            lastMessage = string.Empty;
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

        /// <summary>Change la quantité à vendre (public pour les tests).</summary>
        public void SetAmount(string id, int count)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            basket[id] = Mathf.Clamp(count, 0, CampaignTrade.GetOwned(state, id));
            lastMessage = string.Empty;
            Refresh();
        }

        private int GetAmount(string id) => basket.TryGetValue(id, out int count) ? count : 0;

        private void SellBasket()
        {
            CampaignState state = CampaignSession.Current;
            long earned = CampaignTrade.Sell(state, basket, Rules);
            if (earned <= 0)
            {
                return;
            }
            basket.Clear();
            lastMessage = $"<color={SuccessColor}>Vendu pour {CampaignRules.FormatBudget(earned)}.</color>";
            NotifyChanged();
        }

        private void Buy(TradeOffer offer)
        {
            CampaignState state = CampaignSession.Current;
            found.Clear();
            TradeCheck check = CampaignTrade.TryBuy(state, offer, Rules, GetBeds(state), found);
            if (check != TradeCheck.Ok)
            {
                lastMessage = $"<color={ErrorColor}>{CampaignTrade.FormatCheck(check)}</color>";
                Refresh();
                return;
            }
            lastMessage = $"<color={SuccessColor}>{CampaignTrade.FormatBought(offer, Rules, found)}</color>";
            NotifyChanged();
        }

        /// <summary>Lits des casernes actives (une caserne sans énergie ne compte pas).</summary>
        private int GetBeds(CampaignState state)
        {
            BaseRules.GetDisabledRooms(state.facility.rooms, settings.FindRoom, disabledRooms);
            return BaseRules.GetActiveCapacity(state.facility.rooms, RoomType.Barracks, settings.FindRoom, disabledRooms);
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
            TradeRules rules = Rules;
            if (state == null || rules == null || !IsOpen)
            {
                return;
            }
            SetText(infoLabel, $"Budget : {CampaignRules.FormatBudget(state.budget)}     {CampaignMaterials.FormatStock(state)}");
            SetText(messageLabel, lastMessage);
            SetText(demandLabel, CampaignTrade.FormatDemand(state, rules));
            RefreshSellList(state, rules);
            RefreshOffers(state, rules);
            long total = CampaignTrade.GetTotal(state, basket, rules);
            SetText(sellLabel, total > 0 ? $"VENDRE : +{CampaignRules.FormatBudget(total)}" : "VENDRE");
            if (sellButton != null)
            {
                sellButton.interactable = total > 0;
            }
        }

        private void RefreshSellList(CampaignState state, TradeRules rules)
        {
            UiList.Clear(sellLines);
            List<string> sellable = CampaignTrade.GetSellable(state, rules);
            foreach (string id in sellable)
            {
                string target = id;
                int owned = CampaignTrade.GetOwned(state, id);
                int chosen = GetAmount(id);
                PersonnelRow row = UiList.AddRow(sellLines, sellTemplate, sellContent, CampaignTrade.FormatSellLine(state, id, chosen, rules),
                    () => SetAmount(target, GetAmount(target) - 1), () => SetAmount(target, GetAmount(target) + 1), () => SetAmount(target, owned));
                if (row != null)
                {
                    row.PrimaryButton.interactable = chosen > 0;
                    row.SecondaryButton.interactable = chosen < owned;
                    row.TertiaryButton.interactable = chosen < owned;
                }
            }
            if (sellable.Count == 0)
            {
                UiList.AddRow(sellLines, sellTemplate, sellContent, $"<color={MutedColor}>Rien à vendre : la base n'a ni matériaux ni équipement en stock.</color>", null, null);
            }
        }

        private void RefreshOffers(CampaignState state, TradeRules rules)
        {
            UiList.Clear(offerLines);
            int beds = GetBeds(state);
            foreach (TradeOffer offer in state.trade.offers)
            {
                TradeOffer target = offer;
                string text = CampaignTrade.FormatOffer(offer, rules, settings.GetClassName);
                PersonnelRow row = UiList.AddRow(offerLines, offerTemplate, offerContent, offer.sold ? $"<color={MutedColor}>{text}</color>" : text,
                    offer.sold ? null : () => Buy(target), null);
                if (row != null && !offer.sold)
                {
                    row.PrimaryButton.interactable = CampaignTrade.CheckBuy(state, offer, beds) == TradeCheck.Ok;
                }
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
