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
    /// et message quand un chantier se termine (le temps est alors en pause).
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

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(BaseClock baseClock, BaseConstructionController constructionController, BaseView view, Text projects, Text message)
        {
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

        private void OnEnable()
        {
            if (clock != null)
            {
                clock.TimeAdvanced += Refresh;
                clock.ProjectsCompleted += OnProjectsCompleted;
                clock.SpeedChanged += OnSpeedChanged;
            }
            if (construction != null)
            {
                construction.Changed += Refresh;
            }
        }

        private void OnDisable()
        {
            if (clock != null)
            {
                clock.TimeAdvanced -= Refresh;
                clock.ProjectsCompleted -= OnProjectsCompleted;
                clock.SpeedChanged -= OnSpeedChanged;
            }
            if (construction != null)
            {
                construction.Changed -= Refresh;
            }
        }

        private void Start()
        {
            SetMessage(string.Empty);
            Refresh();
        }

        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            if (projectsLabel != null && state != null && state.facility != null)
            {
                projectsLabel.text = FormatProjects(state.facility.projects, baseView != null ? baseView.GetProjectName : null);
            }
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
