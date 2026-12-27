using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre du bilan mensuel (validé le 2026-12-22) : financement, entretien, solde, nouveau budget.
    /// Elle s'ouvre quand un bilan tombe (le temps est en pause) ou au retour de mission si un bilan est tombé pendant celle-ci.
    /// CONTINUER marque le bilan comme lu. Une embuscade (étape 122) demande de choisir entre se battre et fuir, un al'kesh (étape 138) entre
    /// l'intercepter tout de suite et plus tard. Elle montre ensuite, de la même façon, les nouvelles de l'histoire (étape 48).
    /// Si la campagne est terminée, la fenêtre devient « CAMPAGNE GAGNÉE » ou « CAMPAGNE PERDUE » et ne propose plus que le retour
    /// au menu principal.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FundingReportHud : MonoBehaviour
    {
        private const string LogPrefix = "[FundingReportHud] ";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseClock clock;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text bodyLabel;
        [SerializeField] private Button continueButton;
        [SerializeField] private Text continueLabel;
        [Tooltip("Rapport de mission (étape 33) : il est montré avant le bilan mensuel.")]
        [SerializeField] private MissionReportHud missionReport;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, BaseClock baseClock, GameObject panelRoot, Text title, Text body,
            Button continueAction, Text continueText, MissionReportHud missionReportHud = null)
        {
            missionReport = missionReportHud;
            settings = campaignSettings;
            clock = baseClock;
            panel = panelRoot;
            titleLabel = title;
            bodyLabel = body;
            continueButton = continueAction;
            continueLabel = continueText;
        }

        [Tooltip("Boutons des choix d'une décision (étape 65), cachés pour les autres nouvelles.")]
        [SerializeField] private Button[] optionButtons = System.Array.Empty<Button>();

        private CampaignEpilogueHud epilogue;
        private InterceptionHud interception; // étape 138

        private UnityEngine.Events.UnityAction[] optionActions = System.Array.Empty<UnityEngine.Events.UnityAction>();

        /// <summary>Étape 65 : boutons des choix d'une décision.</summary>
        public void ConfigureOptions(params Button[] buttons)
        {
            optionButtons = buttons;
        }

        /// <summary>Prévient qu'une décision a changé la partie (budget, soldats…).</summary>
        public event System.Action Changed;

        /// <summary>Prévient que toutes les nouvelles ont été lues.</summary>
        public event System.Action Closed;

        public bool IsOpen => (panel != null && panel.activeSelf) || (interception != null && interception.IsOpen);

        /// <summary>Texte de fin de campagne (budget).</summary>
        public static string FormatCampaignLost(CampaignState state, int negativeReports)
        {
            return $"Le budget est resté négatif à {negativeReports} bilans mensuels d'affilée : le gouvernement met fin au programme.\n\n"
                + $"Missions réussies : {state.missionsWon}\nMissions échouées : {state.missionsLost}\n"
                + $"Soldats encore en vie : {state.LivingSoldierCount}";
        }

        private void Awake()
        {
            panel?.SetActive(false);
            RuntimeUi.ShrinkToFit(bodyLabel, 15); // étape 157 : un long bilan passait sous le bouton
        }

        private void OnEnable()
        {
            continueButton?.onClick.AddListener(OnContinue);
            optionActions = new UnityEngine.Events.UnityAction[optionButtons.Length];
            for (int i = 0; i < optionButtons.Length; i++)
            {
                int index = i;
                optionActions[i] = () => OnOption(index);
                optionButtons[i].onClick.AddListener(optionActions[i]);
            }
            if (clock != null)
            {
                clock.NewsReady += Show;
            }
            if (missionReport != null)
            {
                missionReport.Closed += Show;
            }
        }

        private void OnDisable()
        {
            continueButton?.onClick.RemoveListener(OnContinue);
            for (int i = 0; i < optionActions.Length; i++)
            {
                optionButtons[i].onClick.RemoveListener(optionActions[i]);
            }
            if (clock != null)
            {
                clock.NewsReady -= Show;
            }
            if (missionReport != null)
            {
                missionReport.Closed -= Show;
            }
        }

        private void Start()
        {
            // Bilan tombé pendant une mission, ou partie perdue rechargée.
            Show();
        }

        internal void Show()
        {
            CampaignState state = CampaignSession.Current;
            if (interception != null && interception.IsOpen)
            {
                return; // la suite des nouvelles attend la fin du combat aérien
            }
            if (state == null || settings == null || state.missionReportPending)
            {
                panel?.SetActive(false); // le rapport de mission passe d'abord
                return;
            }

            if (state.pendingReports != null && state.pendingReports.Count > 0)
            {
                FundingReport report = state.pendingReports[0];
                SetTexts(CampaignFunding.FormatReportTitle(report),
                    CampaignFunding.FormatReport(report, GetRoomName, settings.FundingRules.NegativeReportsForDefeat), "CONTINUER");
            }
            else if (state.storyNews != null && state.storyNews.Count > 0)
            {
                StoryNews news = state.storyNews[0];
                SetTexts(StoryText.FormatNewsTitle(news, settings.StoryRules), StoryText.FormatNewsBody(news, state, settings.StoryRules), "CONTINUER");
            }
            else if (state.campaignWon)
            {
                SetTexts("CAMPAGNE GAGNÉE", StoryText.FormatVictory(state, settings.StoryRules), "MENU PRINCIPAL");
            }
            else if (state.campaignLost)
            {
                SetTexts("CAMPAGNE PERDUE", state.lossReason == CampaignLossReason.Invasion ? StoryText.FormatInvasionDefeat(state)
                    : state.lossReason == CampaignLossReason.BaseLost ? CampaignBaseAttack.FormatDefeat(state)
                    : FormatCampaignLost(state, settings.FundingRules.NegativeReportsForDefeat), "MENU PRINCIPAL");
            }
            else
            {
                panel?.SetActive(false);
                return;
            }
            RefreshOptions(state);
            // La campagne est finie : le bilan complet s'ouvre d'ici (étape 111).
            if (epilogue == null && state.IsCampaignOver && !HasNews(state) && panel != null && continueButton != null)
            {
                epilogue = CampaignEpilogueHud.Create(settings, panel, continueButton);
                HallOfFame.Record(state, settings.GetEnemyName, settings.ProgressionRules); // étape 160
            }
            panel?.SetActive(true);
            panel?.transform.SetAsLastSibling(); // par-dessus les autres panneaux
        }

        private static bool HasNews(CampaignState state)
        {
            return (state.pendingReports != null && state.pendingReports.Count > 0) || (state.storyNews != null && state.storyNews.Count > 0);
        }

        /// <summary>Décision à prendre (étape 65) : un bouton par choix à la place de CONTINUER ; un choix trop cher est grisé.</summary>
        private void RefreshOptions(CampaignState state)
        {
            bool isReport = state.pendingReports != null && state.pendingReports.Count > 0;
            // Embuscade d'une expédition (étape 122) : se battre, ou fuir. Al'kesh (étape 138) : intercepter, ou plus tard.
            if (!isReport && optionButtons.Length > 1 && CampaignExpedition.IsAmbushDecision(state))
            {
                ShowTwoOptions(CampaignExpedition.FightLabel, CampaignExpedition.AbandonLabel);
                return;
            }
            if (!isReport && optionButtons.Length > 1 && CampaignAirspace.IsDecision(state))
            {
                ShowTwoOptions(CampaignAirspace.InterceptLabel, CampaignAirspace.LaterLabel);
                return;
            }
            if (!isReport && optionButtons.Length > 1 && CampaignMedals.IsDecision(state)) // étape 144 : l'effet de la décoration
            {
                ShowTwoOptions(CampaignMedals.GetButton(state, 0), CampaignMedals.GetButton(state, 1));
                return;
            }
            if (!isReport && optionButtons.Length > 1 && CampaignTrust.IsDecision(state)) // étape 145 : enquêter sur le Trust, ou non
            {
                ShowTwoOptions(CampaignTrust.GetInvestigateLabel(settings.StoryRules.Trust), CampaignTrust.IgnoreLabel);
                optionButtons[0].interactable = CampaignTrust.CanInvestigate(state, settings.StoryRules.Trust);
                return;
            }
            if (!isReport && optionButtons.Length > 1 && CampaignOutpost.IsDecision(state)) // étape 147 : à quoi servira l'E2PZ
            {
                ShowTwoOptions(CampaignOutpost.BaseLabel, CampaignOutpost.ChairLabel);
                return;
            }
            CampaignDecisionData decision = isReport || optionButtons.Length == 0 ? null : CampaignDecisions.GetPending(state, settings.StoryRules);
            continueButton?.gameObject.SetActive(decision == null);
            for (int i = 0; i < optionButtons.Length; i++)
            {
                bool used = decision != null && i < decision.Options.Length;
                optionButtons[i].gameObject.SetActive(used);
                if (used)
                {
                    optionButtons[i].interactable = CampaignDecisions.CanAfford(state, decision.Options[i]);
                    optionButtons[i].GetComponentInChildren<Text>(true).text = decision.Options[i].label;
                }
            }
        }

        private void ShowTwoOptions(string first, string second)
        {
            continueButton?.gameObject.SetActive(false);
            for (int i = 0; i < optionButtons.Length; i++)
            {
                optionButtons[i].gameObject.SetActive(i < 2);
                optionButtons[i].interactable = true;
                optionButtons[i].GetComponentInChildren<Text>(true).text = i == 0 ? first : second;
            }
        }

        /// <summary>INTERCEPTER : le combat aérien prend la place de la nouvelle ; les suivantes sont montrées ensuite.</summary>
        private void OpenInterception()
        {
            if (interception == null)
            {
                interception = InterceptionHud.Create(settings, panel.transform.parent, continueButton);
                interception.Closed += OnInterceptionClosed;
            }
            if (interception.Open())
            {
                panel.SetActive(false);
            }
        }

        /// <summary>Depuis la liste « À FAIRE » (étape 174) : l'al'kesh est encore là, et un F-302 est prêt. Faux s'il n'y a rien à lancer.</summary>
        public bool TryIntercept()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || panel == null || IsOpen || BaseClock.IsBlocked(state) || !CampaignAirspace.CanIntercept(state))
            {
                return false;
            }
            clock?.Pause();
            OpenInterception();
            return IsOpen;
        }

        private void OnInterceptionClosed()
        {
            Show();
            Changed?.Invoke();
            if (!IsOpen)
            {
                Closed?.Invoke();
            }
        }

        private void OnOption(int index)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            if (CampaignExpedition.IsAmbushDecision(state))
            {
                if (index == 0)
                {
                    if (!CampaignExpedition.LaunchAmbush(settings))
                    {
                        Show();
                    }
                    return; // le combat se charge
                }
                CampaignExpedition.AbandonAmbush(state, settings.StoryRules);
            }
            else if (CampaignAirspace.IsDecision(state))
            {
                if (index == 0)
                {
                    OpenInterception();
                    return;
                }
                CampaignAirspace.Postpone(state);
                AfterScout(state);
                return;
            }
            else if (CampaignMedals.IsDecision(state))
            {
                CampaignMedals.Decide(state, index);
            }
            else if (CampaignTrust.IsDecision(state))
            {
                if (!CampaignTrust.Decide(state, index, settings.StoryRules, settings.TechnologyRules))
                {
                    return;
                }
            }
            else if (CampaignOutpost.IsDecision(state))
            {
                CampaignOutpost.Decide(state, index, settings.StoryRules, settings.TechnologyRules);
            }
            else if (!CampaignDecisions.Choose(state, index, settings.StoryRules))
            {
                return;
            }
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
            Show();
            Changed?.Invoke();
        }

        /// <summary>La nouvelle de l'al'kesh est lue : sauvegarde, puis la nouvelle suivante.</summary>
        private void AfterScout(CampaignState state)
        {
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
            OnInterceptionClosed();
        }

        private void OnContinue()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            if ((state.pendingReports == null || state.pendingReports.Count == 0) && CampaignAirspace.IsScoutNews(state))
            {
                CampaignAirspace.Postpone(state); // aucun F-302 prêt (ou fenêtre sans boutons de choix) : il reste là quelques jours
                AfterScout(state);
                return;
            }
            if (optionButtons.Length > 0 && (state.pendingReports == null || state.pendingReports.Count == 0)
                && CampaignDecisions.GetPending(state, settings.StoryRules) != null)
            {
                return; // il faut choisir
            }
            if ((state.pendingReports == null || state.pendingReports.Count == 0) && CampaignExpedition.IsAmbushDecision(state))
            {
                if (optionButtons.Length > 1)
                {
                    return; // il faut choisir
                }
                CampaignExpedition.AbandonAmbush(state, settings.StoryRules); // fenêtre d'avant l'étape 65, sans boutons de choix
                Show();
                return;
            }
            bool isReport = state.pendingReports != null && state.pendingReports.Count > 0;
            if (!isReport && CampaignMedals.IsDecision(state))
            {
                if (optionButtons.Length > 1)
                {
                    return; // il faut choisir
                }
                CampaignMedals.Decide(state, 0); // fenêtre d'avant l'étape 65, sans boutons de choix
                Show();
                return;
            }
            if (!isReport && optionButtons.Length > 1 && (CampaignTrust.IsDecision(state) || CampaignOutpost.IsDecision(state)))
            {
                return; // il faut choisir
            }
            if (isReport || (state.storyNews != null && state.storyNews.Count > 0))
            {
                if (isReport)
                {
                    state.pendingReports.RemoveAt(0);
                }
                else
                {
                    state.storyNews.RemoveAt(0);
                }
                if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
                {
                    Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
                }
                Show();
                if (!IsOpen)
                {
                    Closed?.Invoke();
                }
                return;
            }
            if (state.IsCampaignOver)
            {
                CampaignSession.End();
                SceneManager.LoadScene(settings.MainMenuScene);
            }
        }

        private string GetRoomName(RoomType type)
        {
            RoomData data = settings.FindRoom(type);
            return data != null ? data.DisplayName : type.ToString();
        }

        private void SetTexts(string title, string body, string button)
        {
            if (titleLabel != null)
            {
                titleLabel.text = title;
            }
            if (bodyLabel != null)
            {
                bodyLabel.text = body;
            }
            if (continueLabel != null)
            {
                continueLabel.text = button;
            }
        }
    }
}
