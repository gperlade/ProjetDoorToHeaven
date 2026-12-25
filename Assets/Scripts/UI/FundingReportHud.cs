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
    /// CONTINUER marque le bilan comme lu. Elle montre ensuite, de la même façon, les nouvelles de l'histoire (étape 48).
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

        /// <summary>Prévient que toutes les nouvelles ont été lues.</summary>
        public event System.Action Closed;

        public bool IsOpen => panel != null && panel.activeSelf;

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
        }

        private void OnEnable()
        {
            continueButton?.onClick.AddListener(OnContinue);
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

        private void Show()
        {
            CampaignState state = CampaignSession.Current;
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
            panel?.SetActive(true);
            panel?.transform.SetAsLastSibling(); // par-dessus les autres panneaux
        }

        private void OnContinue()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            bool isReport = state.pendingReports != null && state.pendingReports.Count > 0;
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
