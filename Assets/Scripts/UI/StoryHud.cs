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
    /// L'histoire à la base (étape 48). Un bandeau en haut de l'écran montre en permanence les préparatifs de l'invasion (des crans qui
    /// s'allument) et l'objectif en cours. Son bouton JOURNAL ouvre la fenêtre JOURNAL DE LA CAMPAGNE : les chapitres accomplis et
    /// celui en cours, avec un raccourci vers la porte ou vers la recherche demandée. Son onglet ENNEMIS (étape 116) est dans
    /// StoryHud.Archives.cs.
    /// Les nouvelles (début de chapitre, flotte prête, fin de campagne) sont montrées par FundingReportHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class StoryHud : MonoBehaviour
    {
        private const string HighlightColor = "#E0B45A";
        private const string SuccessColor = "#8CFF8C";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseClock clock;
        [SerializeField] private FundingReportHud news;
        [SerializeField] private GateScreenHud gate;
        [SerializeField] private TechnologyHud technology;

        [Header("Bandeau")]
        [SerializeField] private GameObject banner;
        [SerializeField] private Text invasionLabel;
        [SerializeField] private Image[] segments = Array.Empty<Image>();
        [SerializeField] private Text goalLabel;
        [SerializeField] private Button openButton;
        [SerializeField] private Color emptyColor = new Color(1f, 1f, 1f, 0.12f);
        [SerializeField] private Color filledColor = new Color(0.88f, 0.62f, 0.20f);
        [SerializeField] private Color dangerColor = new Color(0.95f, 0.32f, 0.26f);

        [Header("Journal")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;
        [SerializeField] private RectTransform listContent;
        [SerializeField] private PersonnelRow rowTemplate;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailsLabel;
        [SerializeField] private Text messageLabel;
        [SerializeField] private Text infoLabel;
        [SerializeField] private Button actionButton;
        [SerializeField] private Text actionLabel;

        private readonly List<GameObject> lines = new List<GameObject>();
        private int selected;
        private int resumeSpeed = -1;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur : autres écrans de la base.</summary>
        public void Configure(CampaignSettings campaignSettings, BaseClock baseClock, FundingReportHud newsWindow, GateScreenHud gateScreen,
            TechnologyHud technologyWindow)
        {
            settings = campaignSettings;
            clock = baseClock;
            news = newsWindow;
            gate = gateScreen;
            technology = technologyWindow;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : bandeau.</summary>
        public void ConfigureBanner(GameObject bannerRoot, Text invasion, Image[] invasionSegments, Text goal, Button journal)
        {
            banner = bannerRoot;
            invasionLabel = invasion;
            segments = invasionSegments ?? Array.Empty<Image>();
            goalLabel = goal;
            openButton = journal;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : fenêtre du journal.</summary>
        public void ConfigureJournal(GameObject panelRoot, Button close, RectTransform content, PersonnelRow row, Text title, Text details,
            Text message, Text info, Button action, Text actionText)
        {
            panel = panelRoot;
            closeButton = close;
            listContent = content;
            rowTemplate = row;
            titleLabel = title;
            detailsLabel = details;
            messageLabel = message;
            infoLabel = info;
            actionButton = action;
            actionLabel = actionText;
        }

        private void Awake()
        {
            panel?.SetActive(false);
            rowTemplate?.gameObject.SetActive(false);
            RuntimeUi.ShrinkToFit(goalLabel, 14); // l'objectif du dernier chapitre est plus long que le bandeau
        }

        private void OnEnable()
        {
            openButton?.onClick.AddListener(Open);
            closeButton?.onClick.AddListener(Close);
            actionButton?.onClick.AddListener(RunAction);
            if (clock != null)
            {
                clock.TimeAdvanced += RefreshBanner;
            }
            if (news != null)
            {
                news.Closed += OnNewsClosed;
            }
        }

        private void OnDisable()
        {
            openButton?.onClick.RemoveListener(Open);
            closeButton?.onClick.RemoveListener(Close);
            actionButton?.onClick.RemoveListener(RunAction);
            if (clock != null)
            {
                clock.TimeAdvanced -= RefreshBanner;
            }
            if (news != null)
            {
                news.Closed -= OnNewsClosed;
            }
        }

        private void Start()
        {
            OnNewsClosed(); // partie rechargée pendant une attaque : sans nouvelle à lire, la préparation s'ouvre tout de suite
        }

        /// <summary>Nouvelles lues : si la base est attaquée (étape 56), le choix des défenseurs s'ouvre.</summary>
        private void OnNewsClosed()
        {
            RefreshBanner();
            if (CampaignBaseAttack.IsUnderAttack(CampaignSession.Current))
            {
                gate?.Open(null); // sans effet s'il reste quelque chose à lire
            }
        }

        private void Update()
        {
            bool readsSummary = UiEscape.ConsumedThisFrame || (summary != null && summary.IsOpen); // Échap ferme d'abord le bilan (étape 116)
            if (IsOpen && !readsSummary && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                Close();
            }
        }

        /// <summary>Ouvre le journal sur le chapitre en cours.</summary>
        public void Open()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || panel == null || IsOpen || BaseClock.IsBlocked(state)
                || CampaignStory.GetCurrent(state, settings.StoryRules) == null)
            {
                return;
            }
            if (clock != null)
            {
                resumeSpeed = clock.SpeedIndex;
                clock.Pause();
            }
            selected = state.storyChapter;
            CreateTabs();
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            ShowTab(false);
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

        /// <summary>COMPOSER LA PORTE (sur l'adresse de l'histoire) ou OUVRIR LA RECHERCHE.</summary>
        private void RunAction()
        {
            StoryChapterData chapter = CampaignStory.GetCurrent(CampaignSession.Current, settings != null ? settings.StoryRules : null);
            if (chapter == null)
            {
                return;
            }
            Close(); // la fenêtre suivante remet le temps en pause
            if (showsEnemies)
            {
                technology?.Open(ResearchBranch.Laboratory);
                return;
            }
            if (chapter.IsMission)
            {
                gate?.Open(chapter.Destination.Designation);
            }
            else
            {
                technology?.Open(ResearchBranch.Laboratory);
            }
        }

        private void Select(int index)
        {
            selected = index;
            RefreshJournal();
        }

        private void RefreshBanner()
        {
            CampaignState state = CampaignSession.Current;
            StoryRules rules = settings != null ? settings.StoryRules : null;
            bool visible = CampaignStory.GetCurrent(state, rules) != null;
            banner?.SetActive(visible);
            if (!visible)
            {
                return;
            }
            bool leaving = state.invasionCountdown > 0;
            int filled = CampaignStory.GetSegments(state, rules);
            SetText(invasionLabel, StoryText.FormatInvasionTitle(state));
            if (invasionLabel != null)
            {
                invasionLabel.color = leaving ? dangerColor : Color.white;
            }
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i] == null)
                {
                    continue;
                }
                // Le dernier quart de la jauge est rouge : il faut agir.
                bool danger = leaving || filled >= rules.SegmentCount - rules.SegmentCount / 4;
                segments[i].gameObject.SetActive(i < rules.SegmentCount);
                segments[i].color = i >= filled ? emptyColor : danger ? dangerColor : filledColor;
            }
            SetText(goalLabel, StoryText.FormatGoal(state, rules));
            RefreshOpenButton(state);
        }

        private void RefreshJournal()
        {
            CampaignState state = CampaignSession.Current;
            StoryRules rules = settings.StoryRules;
            UiList.Clear(lines);
            for (int i = 0; i <= state.storyChapter && i < rules.Chapters.Count; i++)
            {
                int index = i;
                bool done = i < state.storyChapter;
                string text = $"<b>{i + 1}. {rules.Chapters[i].Title}</b>\n" + (done ? $"<color={SuccessColor}>accompli</color>" : "en cours");
                if (i == selected)
                {
                    text = $"<color={HighlightColor}><b>{i + 1}. {rules.Chapters[i].Title}</b>\n{(done ? "accompli" : "en cours")}</color>";
                }
                PersonnelRow row = UiList.AddRow(lines, rowTemplate, listContent, text, i == selected ? null : () => Select(index), null);
                row?.SetButtonTexts("LIRE", null);
            }

            StoryChapterData chapter = rules.Chapters[Mathf.Clamp(selected, 0, rules.Chapters.Count - 1)];
            bool current = selected == state.storyChapter;
            SetText(titleLabel, chapter.Title);
            SetText(detailsLabel, current && CampaignFinale.IsLastChapter(state, rules)
                ? chapter.Briefing + "\n\n<b>Qui répond à notre appel :</b>\n" + CampaignFinale.FormatSupports(state, rules) : chapter.Briefing); // étape 165
            SetText(messageLabel, current ? $"<color={HighlightColor}>Objectif : {chapter.Goal}</color>" : $"<color={SuccessColor}>Chapitre accompli.</color>");
            SetText(infoLabel, StoryText.FormatInvasion(state, rules));
            if (actionButton != null)
            {
                actionButton.gameObject.SetActive(current);
            }
            SetText(actionLabel, chapter.IsMission ? "COMPOSER LA PORTE" : "OUVRIR LA RECHERCHE");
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
