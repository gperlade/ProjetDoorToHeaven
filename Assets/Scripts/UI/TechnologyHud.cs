using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre RECHERCHE ET ENTRAÎNEMENT (étape 46), ouverte par le bouton RECHERCHE de la base ou depuis la fiche du laboratoire
    /// et du centre d'entraînement. Un onglet par salle ; à gauche la liste des projets, à droite le projet choisi :
    /// description, effets, prix (dollars et matériaux), durée, conditions, et le bouton pour le lancer.
    /// Le temps est en pause tant que la fenêtre est ouverte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TechnologyHud : MonoBehaviour
    {
        private const string LogPrefix = "[TechnologyHud] ";
        private const string MutedColor = "#8A8A8A";
        private const string HighlightColor = "#E0B45A";
        private const string SuccessColor = "#8CFF8C";
        private const string ErrorColor = "#FF7F6E";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseClock clock;
        [SerializeField] private Button openButton;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text infoLabel;

        [Header("Onglets (laboratoire, entraînement)")]
        [SerializeField] private Button[] tabButtons = Array.Empty<Button>();
        [SerializeField] private Color tabColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        [SerializeField] private Color selectedTabColor = new Color(0.85f, 0.62f, 0.18f, 0.95f);

        [Header("Liste")]
        [SerializeField] private RectTransform listContent;
        [SerializeField] private PersonnelRow rowTemplate;

        [Header("Projet choisi")]
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailsLabel;
        [SerializeField] private Text messageLabel;
        [SerializeField] private Button startButton;
        [SerializeField] private Text startLabel;

        private readonly List<GameObject> lines = new List<GameObject>();
        private readonly List<ResearchData> shown = new List<ResearchData>();
        private ResearchBranch tab;
        private ResearchData selected;
        private int resumeSpeed = -1;
        private string lastMessage = string.Empty;

        /// <summary>Prévient qu'un projet a été lancé (budget et matériaux changés).</summary>
        public event Action Changed;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur : fenêtre et onglets.</summary>
        public void Configure(CampaignSettings campaignSettings, BaseClock baseClock, Button open, GameObject panelRoot, Button close, Text info,
            Button[] tabs, Color normalTab, Color selectedTab)
        {
            settings = campaignSettings;
            clock = baseClock;
            openButton = open;
            panel = panelRoot;
            closeButton = close;
            infoLabel = info;
            tabButtons = tabs ?? Array.Empty<Button>();
            tabColor = normalTab;
            selectedTabColor = selectedTab;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : liste et fiche du projet.</summary>
        public void ConfigureDetails(RectTransform content, PersonnelRow row, Text title, Text details, Text message, Button start, Text startText)
        {
            listContent = content;
            rowTemplate = row;
            titleLabel = title;
            detailsLabel = details;
            messageLabel = message;
            startButton = start;
            startLabel = startText;
        }

        private void Awake()
        {
            panel?.SetActive(false);
            rowTemplate?.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            openButton?.onClick.AddListener(Open);
            closeButton?.onClick.AddListener(Close);
            startButton?.onClick.AddListener(StartSelected);
            for (int i = 0; i < tabButtons.Length; i++)
            {
                var branch = (ResearchBranch)i;
                tabButtons[i]?.onClick.AddListener(() => ShowTab(branch));
            }
        }

        private void OnDisable()
        {
            openButton?.onClick.RemoveListener(Open);
            closeButton?.onClick.RemoveListener(Close);
            startButton?.onClick.RemoveListener(StartSelected);
            foreach (Button button in tabButtons)
            {
                button?.onClick.RemoveAllListeners();
            }
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                DoorToHeaven.Core.UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                Close();
            }
        }

        public void Open()
        {
            Open(tab);
        }

        /// <summary>Ouvre la fenêtre sur un onglet (fiche d'une salle).</summary>
        public void Open(ResearchBranch branch)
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
            ShowTab(branch);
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

        public void ShowTab(ResearchBranch branch)
        {
            tab = branch;
            lastMessage = string.Empty;
            CampaignState state = CampaignSession.Current;
            // Projet montré d'abord : celui en cours, sinon le premier qui n'est pas terminé.
            selected = CampaignResearch.GetActive(state, branch, settings.TechnologyRules);
            CollectShown();
            for (int i = 0; selected == null && i < shown.Count; i++)
            {
                selected = CampaignResearch.IsCompleted(state, shown[i]) ? null : shown[i];
            }
            if (selected == null && shown.Count > 0)
            {
                selected = shown[0];
            }
            Refresh();
        }

        private void Select(ResearchData project)
        {
            selected = project;
            lastMessage = string.Empty;
            Refresh();
        }

        private void StartSelected()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || selected == null)
            {
                return;
            }
            ResearchCheck check = CampaignResearch.TryStart(state, selected, settings.TechnologyRules);
            if (check != ResearchCheck.Ok)
            {
                lastMessage = $"<color={ErrorColor}>{ResearchText.FormatCheck(check, selected.Branch)}</color>";
                Refresh();
                return;
            }
            lastMessage = $"<color={SuccessColor}>{(tab == ResearchBranch.Training ? "Programme lancé." : "Recherche lancée.")}</color>";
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

        /// <summary>Projets de l'onglet : en cours, percée et inspiration (étape 107), possibles, à débloquer, puis terminés (dans l'ordre des réglages à chaque fois).</summary>
        private void CollectShown()
        {
            shown.Clear();
            CampaignState state = CampaignSession.Current;
            TechnologyRules rules = settings.TechnologyRules;
            for (int group = 0; group < 5; group++)
            {
                foreach (ResearchData project in rules.Projects)
                {
                    if (project.Branch == tab && GetGroup(state, project, CampaignResearch.Check(state, project, rules)) == group)
                    {
                        shown.Add(project);
                    }
                }
            }
        }

        private static int GetGroup(CampaignState state, ResearchData project, ResearchCheck check)
        {
            if (check != ResearchCheck.Hidden && CampaignInsights.FormatMark(state, project).Length > 0)
            {
                return 1;
            }
            switch (check)
            {
                case ResearchCheck.InProgress: return 0;
                case ResearchCheck.Completed: return 4;
                case ResearchCheck.Hidden: return -1; // projet de l'histoire, révélé plus tard (étape 48)
                case ResearchCheck.MissingPrerequisite:
                case ResearchCheck.RankTooLow:
                case ResearchCheck.EnemyNotDefeated: return 3;
                default: return 2;
            }
        }

        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || !IsOpen)
            {
                return;
            }
            TechnologyRules rules = settings.TechnologyRules;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] != null && tabButtons[i].targetGraphic != null)
                {
                    tabButtons[i].targetGraphic.color = i == (int)tab ? selectedTabColor : tabColor;
                }
            }
            SetText(infoLabel, $"Budget : {CampaignRules.FormatBudget(state.budget)}     {CampaignMaterials.FormatStock(state)}");
            RefreshList(state, rules);
            RefreshDetails(state, rules);
        }

        private void RefreshList(CampaignState state, TechnologyRules rules)
        {
            CollectShown();
            UiList.Clear(lines);
            foreach (ResearchData project in shown)
            {
                ResearchData target = project;
                string status = ResearchText.FormatStatus(state, project, rules);
                string text = project == selected
                    ? $"<color={HighlightColor}><b>{project.DisplayName}</b>\n{status}</color>"
                    : $"<b>{project.DisplayName}</b>\n<color={MutedColor}>{status}</color>";
                PersonnelRow row = UiList.AddRow(lines, rowTemplate, listContent, text, project == selected ? null : () => Select(target), null);
                row?.SetButtonTexts("VOIR", null);
            }
        }

        private void RefreshDetails(CampaignState state, TechnologyRules rules)
        {
            startButton?.gameObject.SetActive(selected != null && !CampaignResearch.IsCompleted(state, selected));
            if (selected == null)
            {
                SetText(titleLabel, "Aucun projet");
                SetText(detailsLabel, string.Empty);
                SetText(messageLabel, string.Empty);
                return;
            }
            SetText(titleLabel, selected.DisplayName);
            SetText(detailsLabel, ResearchText.FormatDetails(state, selected, rules));
            ResearchCheck check = CampaignResearch.Check(state, selected, rules);
            SetText(startLabel, check == ResearchCheck.InProgress ? "EN COURS" : CampaignResearch.IsPaid(state, selected) ? "REPRENDRE" : tab == ResearchBranch.Training ? "LANCER LE PROGRAMME" : "LANCER LA RECHERCHE");
            if (startButton != null)
            {
                startButton.interactable = check == ResearchCheck.Ok;
            }
            ResearchData active = CampaignResearch.GetActive(state, tab, rules);
            string hint = check == ResearchCheck.Ok && active != null
                ? $"<color={MutedColor}>« {active.DisplayName} » sera mis de côté, sans perdre son avancement.</color>"
                : check == ResearchCheck.Ok ? string.Empty
                : check == ResearchCheck.InProgress || check == ResearchCheck.Completed ? $"<color={SuccessColor}>{ResearchText.FormatCheck(check, tab)}</color>"
                : $"<color={ErrorColor}>{ResearchText.FormatCheck(check, tab)}</color>";
            SetText(messageLabel, lastMessage.Length > 0 ? lastMessage : hint);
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
