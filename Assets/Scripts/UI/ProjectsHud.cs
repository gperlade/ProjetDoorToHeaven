using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Liste des chantiers en cours (nom, étage, temps restant), mise à jour quand le temps passe,
    /// recherche et entraînement (étape 46), atelier (étape 47), recrues en route (étape 30), soins des blessés (étape 33),
    /// recherche d'adresse des super-ordinateurs (étape 35),
    /// et message quand un chantier se termine, qu'une recrue arrive ou qu'une adresse est trouvée (le temps est alors en pause).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProjectsHud : MonoBehaviour
    {
        private const string DoneColor = "#8CFF8C";

        [SerializeField] private BaseClock clock;
        [SerializeField] private BaseConstructionController construction;
        [SerializeField] private BaseView baseView;
        [SerializeField] private Text projectsLabel;
        [SerializeField] private Text messageLabel;
        [SerializeField] private PersonnelHud personnel;
        [SerializeField] private CampaignSettings settings;
        [SerializeField] private TechnologyHud technology;
        [SerializeField] private WorkshopHud workshop;
        [SerializeField] private TradeHud trade;
        [SerializeField] private ExpeditionHud expedition;

        private readonly StringBuilder lineBuffer = new StringBuilder();

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(BaseClock baseClock, BaseConstructionController constructionController, BaseView view, Text projects, Text message,
            PersonnelHud personnelHud, CampaignSettings campaignSettings = null, TechnologyHud technologyHud = null,
            WorkshopHud workshopHud = null, TradeHud tradeHud = null, ExpeditionHud expeditionHud = null)
        {
            expedition = expeditionHud;
            trade = tradeHud;
            workshop = workshopHud;
            technology = technologyHud;
            settings = campaignSettings;
            personnel = personnelHud;
            clock = baseClock;
            construction = constructionController;
            baseView = view;
            projectsLabel = projects;
            messageLabel = message;
        }

        /// <summary>Un chantier par ligne : « Caserne — étage 1 — 3 j 4 h », ou « Aucun chantier. ».</summary>
        public static string FormatProjects(IReadOnlyList<BaseProject> projects, Func<BaseProject, string> projectName)
        {
            if (projects == null || projects.Count == 0)
            {
                return "Aucun chantier.";
            }
            var builder = new StringBuilder();
            foreach (BaseProject project in projects)
            {
                if (project == null)
                {
                    continue;
                }
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }
                string name = projectName != null ? projectName(project) : project.kind.ToString();
                builder.Append($"{name} — étage {project.floor + 1} — {BaseConstruction.FormatDuration(project.hoursRemaining)}");
            }
            return builder.ToString();
        }

        /// <summary>Une recrue en route par ligne : « Recrue : Lucas Moreau — 2 j 5 h » (vide s'il n'y en a pas).</summary>
        public static string FormatIncomingRecruits(IReadOnlyList<IncomingRecruit> recruits)
        {
            if (recruits == null || recruits.Count == 0)
            {
                return string.Empty;
            }
            var builder = new StringBuilder();
            foreach (IncomingRecruit recruit in recruits)
            {
                builder.Append(builder.Length > 0 ? "\n" : string.Empty);
                builder.Append($"Recrue : {recruit.name} — {BaseConstruction.FormatDuration(Math.Max(1, recruit.hoursRemaining))}");
            }
            return builder.ToString();
        }

        private void OnEnable()
        {
            if (personnel != null)
            {
                personnel.Changed += Refresh;
            }
            if (technology != null)
            {
                technology.Changed += Refresh;
            }
            if (workshop != null)
            {
                workshop.Changed += Refresh;
            }
            if (trade != null)
            {
                trade.Changed += Refresh; // combattant en route (étape 58)
            }
            if (expedition != null)
            {
                expedition.Changed += Refresh; // étape 59
            }
            if (clock != null)
            {
                clock.TimeAdvanced += Refresh;
                clock.RecruitsArrived += OnRecruitsArrived;
                clock.SoldiersHealed += OnSoldiersHealed;
                clock.AddressesDiscovered += OnAddressesDiscovered;
                clock.ProjectsCompleted += OnProjectsCompleted;
                clock.TechnologyCompleted += OnTechnologyCompleted;
                clock.SpeedChanged += OnSpeedChanged;
            }
            if (construction != null)
            {
                construction.Changed += Refresh;
            }
        }

        private void OnDisable()
        {
            if (personnel != null)
            {
                personnel.Changed -= Refresh;
            }
            if (technology != null)
            {
                technology.Changed -= Refresh;
            }
            if (workshop != null)
            {
                workshop.Changed -= Refresh;
            }
            if (trade != null)
            {
                trade.Changed -= Refresh;
            }
            if (expedition != null)
            {
                expedition.Changed -= Refresh;
            }
            if (clock != null)
            {
                clock.TimeAdvanced -= Refresh;
                clock.RecruitsArrived -= OnRecruitsArrived;
                clock.SoldiersHealed -= OnSoldiersHealed;
                clock.AddressesDiscovered -= OnAddressesDiscovered;
                clock.ProjectsCompleted -= OnProjectsCompleted;
                clock.TechnologyCompleted -= OnTechnologyCompleted;
                clock.SpeedChanged -= OnSpeedChanged;
            }
            if (construction != null)
            {
                construction.Changed -= Refresh;
            }
        }

        private void Start()
        {
            RuntimeUi.ShrinkToFit(projectsLabel, 14); // étape 158 : les dernières lignes d'une longue liste étaient coupées
            SetMessage(string.Empty);
            Refresh();
        }

        internal void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            if (projectsLabel != null && state != null && state.facility != null)
            {
                string projects = FormatProjects(state.facility.projects, baseView != null ? baseView.GetProjectName : null);
                bool noProject = state.facility.projects == null || state.facility.projects.Count == 0;
                lineBuffer.Clear();
                if (CampaignDistress.IsActive(state))
                {
                    AddLines($"<color=#FF8A70><b>{CampaignDistress.FormatProgressLine(state)}</b></color>"); // étape 49
                }
                string attack = CampaignBaseAttack.FormatProgressLine(state); // étape 56
                AddLines(attack.Length > 0 ? $"<color=#FF8A70><b>{attack}</b></color>" : string.Empty);
                AddLines(CampaignCaptivity.FormatProgressLines(state)); // étape 63
                AddLines(CampaignOperations.FormatProgressLine(state)); // étape 67
                AddLines(CampaignShips.FormatProgressLine(state)); // étape 84
                AddLines(CampaignAirspace.FormatProgressLines(state)); // étape 138
                AddLines(CampaignTrust.FormatProgressLine(state)); // étape 145
                AddLines(settings != null ? CampaignOutpost.FormatProgressLine(state, settings.StoryRules.Outpost) : string.Empty); // étape 147
                AddLines(CampaignReplicators.FormatProgressLine(state)); // étape 85
                string ashrak = CampaignAshrak.FormatProgressLine(state); // étape 89
                AddLines(ashrak.Length > 0 ? $"<color=#FF8A70>{ashrak}</color>" : string.Empty);
                AddLines(settings != null ? CampaignDirectives.FormatProgressLine(state, settings.StoryRules) : string.Empty); // étape 98
                AddLines(settings != null ? CampaignGoals.FormatProgressLine(state, settings.StoryRules) : string.Empty); // étape 157
                AddLines(CampaignExpedition.FormatProgressLine(state)); // étape 59
                AddLines(CampaignAlphaSite.FormatProgressLine(state)); // étape 123
                AddLines(CampaignTrails.FormatProgressLine(state)); // étape 74
                AddLines(settings != null ? CampaignInterrogation.FormatProgressLine(state, settings.StoryRules, settings.TechnologyRules) : string.Empty); // étape 80
                AddLines(noProject ? string.Empty : projects);
                AddLines(ResearchText.FormatProgressLines(state, settings != null ? settings.TechnologyRules : null));
                AddLines(WorkshopText.FormatProgressLine(state, settings != null ? settings.TechnologyRules : null));
                AddLines(CampaignVehicles.FormatProgressLine(state)); // étape 106
                AddLines(CampaignDiscovery.FormatProgressLine(state, settings != null ? settings.DiscoveryRules : null));
                AddLines(FormatIncomingRecruits(state.incomingRecruits));
                AddLines(CampaignMedical.FormatHealingLines(state, settings != null ? settings.MedicalRules : null));
                projectsLabel.text = lineBuffer.Length == 0 ? projects : lineBuffer.ToString();
            }
        }

        private void AddLines(string lines)
        {
            if (!string.IsNullOrEmpty(lines))
            {
                lineBuffer.Append(lineBuffer.Length > 0 ? "\n" : string.Empty).Append(lines);
            }
        }

        /// <summary>Recherche, programme (étape 46) ou fabrication (étape 47) terminés.</summary>
        private void OnTechnologyCompleted(TechnologyResults results)
        {
            var builder = new StringBuilder();
            foreach (ResearchData project in results.Researched)
            {
                builder.Append(builder.Length > 0 ? ", " : string.Empty).Append(project.DisplayName);
            }
            foreach (WorkshopRecipe recipe in results.Produced)
            {
                builder.Append(builder.Length > 0 ? ", " : string.Empty).Append(recipe.DoneText);
            }
            SetMessage($"<color={DoneColor}>Terminé : {builder}</color>" + (clock != null && clock.IsPaused ? "\nTemps en pause." : string.Empty));
            Refresh();
        }

        private void OnRecruitsArrived(IReadOnlyList<SoldierRecord> arrived)
        {
            var builder = new StringBuilder();
            foreach (SoldierRecord soldier in arrived)
            {
                builder.Append(builder.Length > 0 ? ", " : string.Empty).Append(soldier.name);
            }
            SetMessage($"<color={DoneColor}>Recrue arrivée : {builder}</color>\nTemps en pause.");
            Refresh();
        }

        /// <summary>Soldats guéris : message, sans pause sauf choix contraire dans les options.</summary>
        private void OnSoldiersHealed(IReadOnlyList<SoldierRecord> healed)
        {
            var builder = new StringBuilder();
            foreach (SoldierRecord soldier in healed)
            {
                builder.Append(builder.Length > 0 ? ", " : string.Empty).Append(soldier.name);
            }
            bool paused = clock != null && clock.IsPaused;
            SetMessage($"<color={DoneColor}>Guéri : {builder}</color>" + (paused ? "\nTemps en pause." : string.Empty));
            Refresh();
        }

        /// <summary>Adresse trouvée : message, avec la pause sauf choix contraire dans les options.</summary>
        private void OnAddressesDiscovered(IReadOnlyList<DiscoveredAddress> found)
        {
            bool paused = clock != null && clock.IsPaused;
            SetMessage($"<color={DoneColor}>{CampaignDiscovery.FormatFound(found)}</color>\nÀ choisir dans la fenêtre de la porte."
                + (paused ? "\nTemps en pause." : string.Empty));
            Refresh();
        }

        private void OnProjectsCompleted(IReadOnlyList<BaseProject> completed)
        {
            var builder = new StringBuilder();
            foreach (BaseProject project in completed)
            {
                builder.Append(builder.Length > 0 ? ", " : string.Empty);
                builder.Append(baseView != null ? baseView.GetProjectName(project) : project.kind.ToString());
                builder.Append($" (étage {project.floor + 1})");
            }
            SetMessage($"<color={DoneColor}>Terminé : {builder}</color>\nTemps en pause.");
            Refresh();
        }

        /// <summary>Le message de fin de chantier disparaît quand le temps repart.</summary>
        private void OnSpeedChanged(int speed)
        {
            if (speed > 0)
            {
                SetMessage(string.Empty);
            }
        }

        private void SetMessage(string message)
        {
            if (messageLabel != null)
            {
                messageLabel.text = message;
            }
        }
    }
}
