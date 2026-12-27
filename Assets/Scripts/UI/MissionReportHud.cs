using System;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre RAPPORT DE MISSION (étape 33, validé le 2026-12-23), ouverte à l'arrivée à la base après une mission.
    /// Le temps reste arrêté tant qu'elle est ouverte (CampaignState.missionReportPending, voir BaseClock.IsBlocked).
    /// CONTINUER la ferme et sauvegarde ; le bilan mensuel tombé pendant la mission s'affiche ensuite (FundingReportHud).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionReportHud : MonoBehaviour
    {
        private const string LogPrefix = "[MissionReportHud] ";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text bodyLabel;
        [SerializeField] private Button continueButton;

        /// <summary>Prévient que le rapport a été lu (les autres fenêtres peuvent s'ouvrir).</summary>
        public event Action Closed;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, GameObject panelRoot, Text title, Text body, Button continueAction)
        {
            settings = campaignSettings;
            panel = panelRoot;
            titleLabel = title;
            bodyLabel = body;
            continueButton = continueAction;
        }

        private void Awake()
        {
            RuntimeUi.ShrinkToFit(bodyLabel, 15); // étape 158 : une mission riche en nouvelles
            if (panel != null)
            {
                panel.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (continueButton != null)
            {
                continueButton.onClick.AddListener(OnContinue);
            }
        }

        private void OnDisable()
        {
            if (continueButton != null)
            {
                continueButton.onClick.RemoveListener(OnContinue);
            }
        }

        private void Start()
        {
            Show();
        }

        private void Show()
        {
            CampaignState state = CampaignSession.Current;
            if (panel == null)
            {
                return;
            }
            if (state == null || !state.missionReportPending || state.lastMission == null || !state.lastMission.IsValid)
            {
                panel.SetActive(false);
                if (state != null && state.missionReportPending)
                {
                    state.missionReportPending = false; // rapport illisible : on ne bloque pas le temps pour rien
                    Closed?.Invoke();
                }
                return;
            }

            if (titleLabel != null)
            {
                titleLabel.text = MissionReportText.FormatTitle(state.lastMission);
            }
            if (bodyLabel != null)
            {
                bodyLabel.text = MissionReportText.FormatBody(state, state.lastMission, settings != null ? settings.MedicalRules : null,
                    settings != null ? settings.ProgressionRules : null, settings != null ? settings.StoryRules?.Bonds : null);
            }
            panel.SetActive(true);
            panel.transform.SetAsLastSibling(); // par-dessus les autres panneaux
        }

        private void OnContinue()
        {
            CampaignState state = CampaignSession.Current;
            if (state != null)
            {
                state.missionReportPending = false;
                if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
                {
                    Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
                }
            }
            if (panel != null)
            {
                panel.SetActive(false);
            }
            Closed?.Invoke();
        }
    }
}
