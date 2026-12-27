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
    /// Laboratoire, centre d'entraînement (étape 46) et atelier (étape 47) : projet en cours, et bouton pour ouvrir leur fenêtre.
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
        [Tooltip("Fenêtre de recherche et d'entraînement (étape 46), et bouton qui l'ouvre depuis la fiche.")]
        [SerializeField] private TechnologyHud technology;
        [SerializeField] private WorkshopHud workshop;
        [SerializeField] private Button openButton;

        private BaseRoomView shown;
        private RoomStaffHud staff;

        /// <summary>Vrai si la fiche d'une salle est affichée.</summary>
        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur : fenêtre de recherche et d'entraînement.</summary>
        public void ConfigureTechnology(TechnologyHud technologyHud, WorkshopHud workshopHud, Button open)
        {
            workshop = workshopHud;
            technology = technologyHud;
            openButton = open;
        }

        /// <summary>Onglet de la fenêtre de recherche qui correspond à cette salle.</summary>
        private static bool TryGetBranch(BaseRoomView room, out ResearchBranch branch)
        {
            RoomType type = room != null && room.Data != null ? room.Data.Type : RoomType.Barracks;
            branch = type == RoomType.TrainingCenter ? ResearchBranch.Training : ResearchBranch.Laboratory;
            return type == RoomType.TrainingCenter || type == RoomType.Laboratory;
        }

        private static bool IsWorkshop(BaseRoomView room)
        {
            return room != null && room.Data != null && room.Data.Type == RoomType.Workshop;
        }

        private void OnOpenTechnology()
        {
            if (workshop != null && IsWorkshop(shown))
            {
                workshop.Open();
                return;
            }
            if (technology != null && TryGetBranch(shown, out ResearchBranch branch))
            {
                technology.Open(branch);
            }
        }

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
            staff = RoomStaffHud.Create(gameObject, panel, openButton, settings, construction, selection); // étape 108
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
            openButton?.onClick.AddListener(OnOpenTechnology);
            if (technology != null)
            {
                technology.Changed += OnTimeAdvanced;
            }
            if (workshop != null)
            {
                workshop.Changed += OnTimeAdvanced;
            }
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
            openButton?.onClick.RemoveListener(OnOpenTechnology);
            if (technology != null)
            {
                technology.Changed -= OnTimeAdvanced;
            }
            if (workshop != null)
            {
                workshop.Changed -= OnTimeAdvanced;
            }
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
            openButton?.gameObject.SetActive((technology != null && TryGetBranch(room, out _)) || (workshop != null && IsWorkshop(room)));

            CampaignState state = CampaignSession.Current;
            bool canDemolish = construction != null && state != null
                && BaseConstruction.CheckDemolish(state.facility, room.Room, room.Data) == ConstructionCheck.Ok;
            if (demolishButton != null)
            {
                demolishButton.gameObject.SetActive(canDemolish);
            }
            int buttons = (openButton != null && openButton.gameObject.activeSelf ? 2 : canDemolish ? 1 : 0);
            staff?.Show(room.Room, buttons);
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
            string specialist = CampaignStaff.FormatRoomStatus(room.Room, settings != null ? settings.StaffRules : null); // étape 108
            if (specialist.Length > 0)
            {
                details += "\n" + specialist;
            }
            string neighbor = settings == null ? string.Empty
                : RoomNeighbors.FormatRoomStatus(CampaignSession.Current, room.Room, settings.StaffRules, settings.FindRoom); // étape 141
            if (neighbor.Length > 0)
            {
                details += "\n" + neighbor;
            }
            if (room.IsDisabled)
            {
                details = "<color=#FF7F6E>DÉSACTIVÉE : énergie insuffisante.</color>\n" + details;
            }
            if (room.Data.Type == RoomType.Supercomputer && settings != null)
            {
                details += "\n\n" + CampaignDiscovery.FormatRoomStatus(CampaignSession.Current, settings.DiscoveryRules);
            }
            if (TryGetBranch(room, out ResearchBranch branch) && settings != null)
            {
                ResearchData project = CampaignResearch.GetActive(CampaignSession.Current, branch, settings.TechnologyRules);
                details += "\n\n" + (project != null
                    ? $"En cours : {project.DisplayName} — {ResearchText.FormatRemaining(CampaignResearch.GetRemainingHours(CampaignSession.Current, project, settings.TechnologyRules))}"
                    : "Aucun projet en cours.");
            }
            if (IsWorkshop(room) && settings != null)
            {
                string production = WorkshopText.FormatProgressLine(CampaignSession.Current, settings.TechnologyRules);
                details += "\n\n" + (production.Length > 0 ? production : "Rien en fabrication.");
            }
            if (room.Data.Type == RoomType.SecurityPost && settings != null)
            {
                details += "\n\n" + CampaignInterrogation.FormatRoomStatus(CampaignSession.Current, settings.StoryRules, settings.TechnologyRules); // étape 80
            }
            detailsLabel.text = details;
        }

        /// <summary>La fiche d'un super-ordinateur, du laboratoire ou du centre d'entraînement suit le temps qui passe.</summary>
        private void OnTimeAdvanced()
        {
            if (shown != null && panel != null && panel.activeSelf && shown.Data != null
                && (shown.Data.Type == RoomType.Supercomputer || shown.Data.Type == RoomType.SecurityPost || TryGetBranch(shown, out _) || IsWorkshop(shown)))
            {
                ShowDetails(shown);
            }
            staff?.Refresh();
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
