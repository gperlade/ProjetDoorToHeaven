using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Écran de fin de mission, placé sur le Canvas de l'interface : « VICTOIRE », « DÉFAITE » ou « REPLI »,
    /// la raison (étape 40d), le nombre de tours, et un bouton « Recommencer » qui recharge la scène.
    /// En campagne, « Retour à la base » remplace « Recommencer » (les pertes sont définitives).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionResultView : MonoBehaviour
    {
        private const string LogPrefix = "[MissionResultView] ";
        private const float ButtonGap = 30f;
        private const float HonourWidth = 400f;
        private const float HonourTop = -240f;
        private static readonly Color HonourTitleColor = new Color(0.72f, 0.75f, 0.80f);
        private static readonly Color HonourNameColor = new Color(1f, 0.84f, 0.45f);

        [Tooltip("Gestion de la mission. Si vide, elle est recherchée.")]
        [SerializeField] private MissionController mission;
        [Tooltip("Gestionnaire des tours (pour afficher le nombre de tours). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text subtitleLabel;
        [SerializeField] private Button restartButton;
        [Tooltip("Bouton « Retour à la base », affiché seulement en campagne.")]
        [SerializeField] private Button returnToBaseButton;
        [Tooltip("Lien avec la campagne. Si vide, il est recherché.")]
        [SerializeField] private CampaignMissionBridge campaignBridge;
        [SerializeField] private Color victoryColor = new Color(0.45f, 0.95f, 0.55f);
        [SerializeField] private Color defeatColor = new Color(1f, 0.35f, 0.3f);

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(MissionController missionController, TurnManager turns, GameObject panelRoot, Text title, Text subtitle, Button restart,
            Button returnToBase = null, CampaignMissionBridge bridge = null)
        {
            returnToBaseButton = returnToBase;
            campaignBridge = bridge;
            mission = missionController;
            turnManager = turns;
            panel = panelRoot;
            titleLabel = title;
            subtitleLabel = subtitle;
            restartButton = restart;
        }

        private void Awake()
        {
            if (mission == null)
            {
                mission = FindAnyObjectByType<MissionController>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (campaignBridge == null)
            {
                campaignBridge = FindAnyObjectByType<CampaignMissionBridge>();
            }
            if (panel != null)
            {
                panel.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (mission != null)
            {
                mission.MissionEnded += OnMissionEnded;
            }
            if (restartButton != null)
            {
                restartButton.onClick.AddListener(Restart);
            }
            if (returnToBaseButton != null)
            {
                returnToBaseButton.onClick.AddListener(ReturnToBase);
            }
        }

        private void OnDisable()
        {
            if (mission != null)
            {
                mission.MissionEnded -= OnMissionEnded;
            }
            if (restartButton != null)
            {
                restartButton.onClick.RemoveListener(Restart);
            }
            if (returnToBaseButton != null)
            {
                returnToBaseButton.onClick.RemoveListener(ReturnToBase);
            }
        }

        private void OnMissionEnded(MissionOutcome outcome)
        {
            bool victory = outcome == MissionOutcome.Victory;
            int turns = turnManager != null ? turnManager.TurnNumber : 0;

            if (titleLabel != null)
            {
                titleLabel.text = MissionEndText.GetTitle(victory, mission.EndReason);
                titleLabel.color = victory ? victoryColor : defeatColor;
            }
            if (subtitleLabel != null)
            {
                string reason = MissionEndText.GetSentence(mission.Type, mission.EndReason);
                subtitleLabel.text = turns > 0 ? $"{reason}, en {turns} tour{(turns > 1 ? "s" : "")}." : reason + ".";
            }
            bool campaign = campaignBridge != null && campaignBridge.IsCampaignMission;
            if (restartButton != null)
            {
                restartButton.gameObject.SetActive(!campaign || CampaignSession.IsSimulation);
            }
            if (returnToBaseButton != null)
            {
                returnToBaseButton.gameObject.SetActive(campaign);
            }
            if (CampaignSession.IsSimulation)
            {
                ShowSimulation();
            }
            ShowHonours();
            if (panel != null)
            {
                panel.SetActive(true);
            }
        }

        /// <summary>Distinctions de la mission sous les boutons (étape 156) : au plus quatre, côte à côte.</summary>
        private void ShowHonours()
        {
            var squad = FindAnyObjectByType<UnitSelectionController>();
            if (CombatStats.Active == null || squad == null || panel == null || titleLabel == null)
            {
                return;
            }
            List<CombatHonour> honours = CombatStats.Active.GetHonours(squad.Units);
            for (int i = 0; i < honours.Count; i++)
            {
                float x = (i - (honours.Count - 1) / 2f) * HonourWidth;
                AddHonourLine("HonourTitle_" + i, honours[i].Title, 20, FontStyle.Normal, HonourTitleColor, new Vector2(x, HonourTop));
                AddHonourLine("HonourName_" + i, honours[i].Name, 30, FontStyle.Bold, HonourNameColor, new Vector2(x, HonourTop - 38f));
                AddHonourLine("HonourDetail_" + i, honours[i].Detail, 24, FontStyle.Normal, Color.white, new Vector2(x, HonourTop - 74f));
            }
        }

        private void AddHonourLine(string objectName, string value, int size, FontStyle style, Color color, Vector2 position)
        {
            Text text = RuntimeUi.CreateText(objectName, panel.transform, titleLabel.font, size, style, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(HonourWidth - 20f, 40f);
            text.color = color;
            text.text = value;
        }

        /// <summary>Simulation (étape 155) : recommencer la même mission, ou revenir au menu principal.</summary>
        private void ShowSimulation()
        {
            if (subtitleLabel != null)
            {
                subtitleLabel.text += "\n" + TrainingSimulation.LastToll;
            }
            if (restartButton == null || returnToBaseButton == null)
            {
                return;
            }
            var restart = (RectTransform)restartButton.transform;
            var back = (RectTransform)returnToBaseButton.transform;
            restart.anchoredPosition = new Vector2(-(back.sizeDelta.x + ButtonGap) / 2f, restart.anchoredPosition.y);
            back.anchoredPosition = new Vector2((restart.sizeDelta.x + ButtonGap) / 2f, back.anchoredPosition.y);
            Text label = returnToBaseButton.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.text = "MENU PRINCIPAL";
            }
        }

        private void ReturnToBase()
        {
            if (campaignBridge != null)
            {
                campaignBridge.ReturnToBase();
            }
        }

        /// <summary>Recharge la scène en cours : la mission recommence depuis le début.</summary>
        private void Restart()
        {
            if (CampaignSession.IsSimulation && CampaignSession.TryRestartMission(out string mission))
            {
                SceneManager.LoadScene(mission);
                return;
            }
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex < 0)
            {
                Debug.LogError(LogPrefix + "La scène n'est pas dans la liste de build (File > Build Profiles) : impossible de la recharger.", this);
                return;
            }
            SceneManager.LoadScene(scene.buildIndex);
        }
    }
}
