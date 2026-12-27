using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Panneaux d'information de la base (scène Base), par-dessus la vue 3D : date, budget, énergie et lits,
    /// bilan de la dernière mission, équipe préparée, bouton « Composer la porte » et état de la sauvegarde.
    /// « Composer la porte » ouvre la fenêtre de préparation de l'équipe (SquadPreparationHud, étape 31), qui lance la mission.
    /// Les soldats sont gérés dans la fenêtre PERSONNEL (PersonnelHud, étape 30).
    /// Sauvegarde et chargement (étape 36) : menu pause (bouton MENU ou Échap, PauseMenuHud), F5 / F9, sauvegardes automatiques.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseScreenView : MonoBehaviour
    {
        private const string LogPrefix = "[BaseScreenView] ";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private Text dateLabel;
        [SerializeField] private Text budgetLabel;
        [Tooltip("Énergie et lits de la base.")]
        [SerializeField] private Text baseStatsLabel;
        [SerializeField] private Text reportLabel;
        [SerializeField] private Text squadLabel;
        [SerializeField] private Text saveLabel;
        [SerializeField] private Button launchButton;
        [SerializeField] private BaseClock clock;
        [SerializeField] private BaseConstructionController construction;
        [SerializeField] private PersonnelHud personnel;
        [SerializeField] private SquadPreparationHud preparation;
        [SerializeField] private TechnologyHud technology;
        [SerializeField] private WorkshopHud workshop;
        [SerializeField] private GateScreenHud gate;
        [SerializeField] private TradeHud trade;
        [SerializeField] private ExpeditionHud expedition;

        private readonly List<int> nextSquad = new List<int>();
        private readonly List<BaseRoomRecord> disabledRooms = new List<BaseRoomRecord>();
        private bool gateOperational = true;
        private Text launchLabel;
        private string launchText = string.Empty;
        private bool shownUnsavedChanges;
        private AgendaHud agenda;
        private DirectiveHud directive;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, Text date, Text budget, Text baseStats, Text report, Text squad, Text save,
            Button launch, BaseClock baseClock, BaseConstructionController constructionController, PersonnelHud personnelHud,
            SquadPreparationHud preparationHud, TechnologyHud technologyHud = null, WorkshopHud workshopHud = null, GateScreenHud gateHud = null,
            TradeHud tradeHud = null, ExpeditionHud expeditionHud = null)
        {
            expedition = expeditionHud;
            trade = tradeHud;
            gate = gateHud;
            technology = technologyHud;
            workshop = workshopHud;
            preparation = preparationHud;
            personnel = personnelHud;
            clock = baseClock;
            construction = constructionController;
            settings = campaignSettings;
            dateLabel = date;
            budgetLabel = budget;
            baseStatsLabel = baseStats;
            reportLabel = report;
            squadLabel = squad;
            saveLabel = save;
            launchButton = launch;
        }

        /// <summary>« Équipe : Alpha, Bravo, Charlie, Delta » ou un message si plus aucun soldat ne peut partir.</summary>
        public static string FormatSquad(CampaignState state, IReadOnlyList<int> squad, ProgressionRules progression = null)
        {
            if (squad == null || squad.Count == 0)
            {
                return "Aucun soldat disponible : impossible de partir en mission.";
            }

            var builder = new StringBuilder("Équipe : ");
            for (int i = 0; i < squad.Count; i++)
            {
                SoldierRecord soldier = state.FindSoldier(squad[i]);
                builder.Append(i > 0 ? ", " : string.Empty).Append(CampaignProgression.FormatShortName(soldier, progression));
            }
            return builder.ToString();
        }

        private FundingReportHud news;

        private void Awake()
        {
            if (settings == null)
            {
                Debug.LogError(LogPrefix + "Réglages de campagne manquants.", this);
                enabled = false;
                return;
            }

            // Scène lancée directement dans l'éditeur : partie d'essai, jamais sauvegardée.
            if (!CampaignSession.HasCampaign)
            {
                Debug.LogWarning(LogPrefix + "Aucune partie chargée : partie d'essai non sauvegardée (lancez le jeu depuis la scène MainMenu).", this);
                CampaignSession.Begin(CampaignRules.CreateNew(settings));
            }
            // Sauvegarde d'avant l'étape 29 : confiance de départ, premier bilan le mois suivant.
            CampaignFunding.EnsureFunding(CampaignSession.Current, settings.FundingRules);
            // Sauvegarde d'avant l'étape 30 : candidats du mois.
            CampaignRecruitment.EnsureCandidates(CampaignSession.Current, settings.RecruitmentRules);
            // Sauvegarde d'avant l'étape 31 : stock de départ, soldats équipés, équipe remplie.
            CampaignArmory.EnsureArmory(CampaignSession.Current, settings.ArmoryRules);
            CampaignDiscovery.EnsureDiscovery(CampaignSession.Current); // ancienne sauvegarde : super-ordinateur de départ (étape 35)
            // Sauvegarde d'avant l'étape 37 : compétences réservées remplacées par celles de l'arbre de la classe.
            if (CampaignProgression.MigratePlaceholderSkills(CampaignSession.Current, settings.ProgressionRules) > 0)
            {
                CampaignSession.MarkDirty();
            }
            CampaignResearch.RefreshBonuses(CampaignSession.Current, settings.TechnologyRules); // étape 46
            CampaignStory.EnsureStory(CampaignSession.Current, settings.StoryRules); // sauvegarde d'avant l'étape 48 : premier chapitre
            CampaignArmory.EnsureSquad(CampaignSession.Current, settings.GetSquadSize(CampaignSession.Current));
        }

        private void OnEnable()
        {
            news = GetComponent<FundingReportHud>();
            if (news != null)
            {
                news.Changed += Refresh; // décision prise (étape 65)
            }
            if (clock != null)
            {
                clock.TimeAdvanced += Refresh;
            }
            if (construction != null)
            {
                construction.Changed += Refresh;
            }
            if (personnel != null)
            {
                personnel.Changed += Refresh;
            }
            if (preparation != null)
            {
                preparation.Changed += Refresh;
            }
            if (technology != null)
            {
                technology.Changed += Refresh;
            }
            if (workshop != null)
            {
                workshop.Changed += Refresh;
            }
            if (gate != null)
            {
                gate.Changed += Refresh; // sonde payée (étape 51)
            }
            if (trade != null)
            {
                trade.Changed += Refresh; // étape 58
            }
            if (expedition != null)
            {
                expedition.Changed += Refresh; // soldats partis (étape 59)
            }
        }

        private void OnDisable()
        {
            if (news != null)
            {
                news.Changed -= Refresh;
            }
            if (clock != null)
            {
                clock.TimeAdvanced -= Refresh;
            }
            if (construction != null)
            {
                construction.Changed -= Refresh;
            }
            if (personnel != null)
            {
                personnel.Changed -= Refresh;
            }
            if (preparation != null)
            {
                preparation.Changed -= Refresh;
            }
            if (technology != null)
            {
                technology.Changed -= Refresh;
            }
            if (workshop != null)
            {
                workshop.Changed -= Refresh;
            }
            if (gate != null)
            {
                gate.Changed -= Refresh;
            }
            if (trade != null)
            {
                trade.Changed -= Refresh;
            }
            if (expedition != null)
            {
                expedition.Changed -= Refresh;
            }
        }

        private void Start()
        {
            launchLabel = launchButton != null ? launchButton.GetComponentInChildren<Text>(true) : null;
            launchText = launchLabel != null ? launchLabel.text : string.Empty;
            AllianceHud.Create(settings, clock, expedition != null ? expedition.OpenButton : null); // étape 83
            directive = DirectiveHud.Create(settings, clock, expedition != null ? expedition.OpenButton : null); // étape 98
            if (directive != null)
            {
                directive.Changed += Refresh;
                if (TryGetComponent(out ProjectsHud projects))
                {
                    directive.Changed += projects.Refresh; // la directive y est écrite
                }
            }
            if (news != null && TryGetComponent(out ProjectsHud list))
            {
                news.Changed += list.Refresh; // étape 174 : al'kesh intercepté, délai choisi, etc. sans attendre l'heure suivante
            }
            agenda = AgendaHud.Create(settings, expedition != null ? expedition.OpenButton : null, OpenAgendaItem); // étape 95
            Testing.TestToolsHud.Create(settings, clock, expedition != null ? expedition.OpenButton : null, () => gate?.Open(null)); // OUTIL DE TEST (étape 117)
            RuntimeUi.MakeWindowsOpaque(); // étape 116
            BaseHints.Attach(this, settings, budgetLabel, baseStatsLabel); // étape 152
            Refresh();
        }

        /// <summary>Clic sur une ligne de la liste « À FAIRE » : ouvre la fenêtre où elle se règle.</summary>
        private void OpenAgendaItem(AgendaItem item)
        {
            switch (item.Target)
            {
                case AgendaTarget.Gate:
                    gate?.Open(item.Designation);
                    break;
                case AgendaTarget.Personnel:
                    personnel?.Open();
                    break;
                case AgendaTarget.Laboratory:
                    technology?.Open(ResearchBranch.Laboratory);
                    break;
                case AgendaTarget.Training:
                    technology?.Open(ResearchBranch.Training);
                    break;
                case AgendaTarget.Workshop:
                    workshop?.Open();
                    break;
                case AgendaTarget.Expedition:
                    expedition?.Open();
                    break;
                case AgendaTarget.Directive:
                    directive?.Open();
                    break;
                case AgendaTarget.Staff:
                    ShowSuggestedRoom();
                    break;
                case AgendaTarget.Interception:
                    news?.TryIntercept();
                    break;
            }
        }

        /// <summary>Montre la salle où un spécialiste libre serait le plus utile (étape 108) : sa fiche a le bouton pour l'affecter.</summary>
        private void ShowSuggestedRoom()
        {
            BaseRoomRecord room = CampaignStaff.SuggestRoom(CampaignSession.Current, settings.TechnologyRules);
            var selection = FindAnyObjectByType<BaseRoomSelection>();
            if (room == null || selection == null || construction == null)
            {
                return;
            }
            FindAnyObjectByType<BaseFloorController>()?.SetFloor(room.floor);
            selection.Select(construction.FindRoom(room));
        }

        private void Update()
        {
            // La ligne de sauvegarde suit les sauvegardes faites depuis le menu pause ou par F5.
            if (CampaignSession.HasUnsavedChanges != shownUnsavedChanges)
            {
                shownUnsavedChanges = CampaignSession.HasUnsavedChanges;
                SetText(saveLabel, FormatSaveStatus(CampaignSession.Current, shownUnsavedChanges));
            }
        }

        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            // Recrues arrivées (arme de leur classe), soldats indisponibles retirés de l'équipe.
            CampaignArmory.EnsureArmory(state, settings.ArmoryRules);
            CampaignArmory.EnsureSquad(state, settings.GetSquadSize(state));
            CampaignArmory.GetSquad(state, nextSquad);
            bool anyAvailable = CampaignArmory.HasAvailableSoldier(state);

            SetText(dateLabel, CampaignRules.FormatDate(state.CurrentDate) + " — " + CampaignRules.FormatTime(state.CurrentDate));
            string budget = CampaignRules.FormatBudget(state.budget);
            SetText(budgetLabel, "Budget : " + (state.budget < 0 ? $"<color=#FF7F6E>{budget}</color>" : budget));
            BaseRules.GetEnergy(state.facility.rooms, settings.FindRoom, out int produced, out int consumed);
            // Salles arrêtées faute d'énergie : leurs lits ne comptent pas, et sans salle de la porte on ne part pas en mission.
            BaseRules.GetDisabledRooms(state.facility.rooms, settings.FindRoom, disabledRooms);
            int beds = BaseRules.GetActiveCapacity(state.facility.rooms, RoomType.Barracks, settings.FindRoom, disabledRooms);
            gateOperational = BaseRules.HasActiveRoom(state.facility.rooms, RoomType.GateRoom, disabledRooms);
            string energy = BaseRules.FormatEnergy(produced, consumed);
            if (disabledRooms.Count > 0)
            {
                energy += " " + BaseRules.FormatShortage(disabledRooms.Count);
            }
            // Candidats renouvelés au changement de mois. Les recrues en route ont déjà leur lit réservé.
            CampaignRecruitment.EnsureCandidates(state, settings.RecruitmentRules);
            SetText(baseStatsLabel, energy + "\n" + BaseRules.FormatBeds(CampaignRecruitment.GetOccupiedBeds(state), beds) + " — " + CampaignMaterials.FormatStock(state) + "\n" + CampaignFunding.FormatFundingLine(state));
            SetText(reportLabel, "Dernière mission : " + CampaignRules.FormatMissionReport(state, state.lastMission));
            bool underAttack = CampaignBaseAttack.IsUnderAttack(state); // étape 56 : on se bat ici, même si la porte n'a plus d'énergie
            SetText(squadLabel, !gateOperational && !underAttack ? "Salle de la porte désactivée : énergie insuffisante."
                : nextSquad.Count == 0 && anyAvailable ? "Équipe vide : composez la porte pour choisir les soldats."
                : FormatSquad(state, nextSquad, settings != null ? settings.ProgressionRules : null));
            shownUnsavedChanges = CampaignSession.HasUnsavedChanges;
            SetText(saveLabel, FormatSaveStatus(state, shownUnsavedChanges));
            if (launchButton != null)
            {
                launchButton.interactable = anyAvailable && (gateOperational || underAttack);
            }
            SetText(launchLabel, CampaignAlphaSite.IsBaseLost(state) ? "REPRENDRE LA BASE" : underAttack ? "DÉFENDRE LA BASE" : launchText);
            agenda?.Refresh(state);
        }

        /// <summary>Ligne d'état de la sauvegarde, en bas à gauche (étape 36).</summary>
        public static string FormatSaveStatus(CampaignState state, bool unsavedChanges)
        {
            if (state == null || state.campaignId <= 0)
            {
                return "Partie d'essai : non sauvegardée · Échap : menu";
            }
            if (state.ironman)
            {
                return $"Campagne {state.campaignId} — Ironman : sauvegarde automatique · Échap : menu";
            }
            return $"Campagne {state.campaignId}{(unsavedChanges ? " — progrès non sauvegardés" : string.Empty)} · F5 : sauvegarde rapide · F9 : chargement rapide · Échap : menu";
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
