using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fiche de la salle sélectionnée dans la base (nom, rôle, taille, capacité, énergie), cachée sans sélection.
    /// Une salle désactivée faute d'énergie l'indique en tête de fiche.
    /// Bouton DÉMOLIR avec le remboursement (caché pour les salles uniques : porte, commandement).
    /// Fiche d'un super-ordinateur (étape 35) : prochaine adresse, super-ordinateurs actifs, adresses trouvées (mise à jour avec le temps).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoomDetailsHud : MonoBehaviour
    {
        [SerializeField] private BaseRoomSelection selection;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailsLabel;
        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseConstructionController construction;
        [SerializeField] private Button demolishButton;
        [SerializeField] private Text demolishLabel;
        [SerializeField] private BaseClock clock;

        private BaseRoomView shown;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(BaseRoomSelection roomSelection, GameObject panelRoot, Text title, Text details,
            CampaignSettings campaignSettings, BaseConstructionController constructionController, Button demolish, Text demolishText,
            BaseClock baseClock = null)
        {
            clock = baseClock;
            selection = roomSelection;
            panel = panelRoot;
            titleLabel = title;
            detailsLabel = details;
            settings = campaignSettings;
            construction = constructionController;
            demolishButton = demolish;
            demolishLabel = demolishText;
        }

        private void Awake()
        {
            panel?.SetActive(false);
        }

        private void OnEnable()
        {
            if (selection != null)
            {
                selection.SelectionChanged += OnSelectionChanged;
            }
            if (clock != null)
            {
                clock.TimeAdvanced += OnTimeAdvanced;
            }
            demolishButton?.onClick.AddListener(OnDemolish);
        }

        private void OnDisable()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= OnSelectionChanged;
            }
            if (clock != null)
            {
                clock.TimeAdvanced -= OnTimeAdvanced;
            }
            demolishButton?.onClick.RemoveListener(OnDemolish);
        }

        private void OnSelectionChanged(BaseRoomView room)
        {
            bool show = room != null && room.Data != null;
            shown = show ? room : null;
            panel?.SetActive(show);
            if (!show)
            {
                return;
            }
            if (titleLabel != null)
            {
                titleLabel.text = room.Data.DisplayName.ToUpperInvariant();
            }
            ShowDetails(room);

            CampaignState state = CampaignSession.Current;
            bool canDemolish = construction != null && state != null
                && BaseConstruction.CheckDemolish(state.facility, room.Room, room.Data) == ConstructionCheck.Ok;
            if (demolishButton != null)
            {
                demolishButton.gameObject.SetActive(canDemolish);
            }
            if (canDemolish && demolishLabel != null && settings != null)
            {
                long refund = BaseConstruction.GetRefund(room.Data, settings.ConstructionPrices);
                demolishLabel.text = $"DÉMOLIR (+{CampaignRules.FormatBudget(refund)})";
            }
        }

        private void ShowDetails(BaseRoomView room)
        {
            if (detailsLabel == null || room == null || room.Data == null)
            {
                return;
            }
            string details = BaseRules.FormatRoomDetails(room.Data, room.Room);
            if (room.IsDisabled)
            {
                details = "<color=#FF7F6E>DÉSACTIVÉE : énergie insuffisante.</color>\n" + details;
            }
            if (room.Data.Type == RoomType.Supercomputer && settings != null)
            {
                details += "\n\n" + CampaignDiscovery.FormatRoomStatus(CampaignSession.Current, settings.DiscoveryRules);
            }
            detailsLabel.text = details;
        }

        /// <summary>La fiche d'un super-ordinateur suit le temps qui passe (prochaine adresse).</summary>
        private void OnTimeAdvanced()
        {
            if (shown != null && panel != null && panel.activeSelf && shown.Data != null && shown.Data.Type == RoomType.Supercomputer)
            {
                ShowDetails(shown);
            }
        }

        private void OnDemolish()
        {
            if (selection != null && construction != null)
            {
                construction.RequestDemolish(selection.Selected);
            }
        }
    }
}
