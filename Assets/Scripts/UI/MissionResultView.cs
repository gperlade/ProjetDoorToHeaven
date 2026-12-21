using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Écran de fin de mission, placé sur le Canvas de l'interface : « VICTOIRE » ou « DÉFAITE »,
    /// le nombre de tours, et un bouton « Recommencer » qui recharge la scène.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionResultView : MonoBehaviour
    {
        private const string LogPrefix = "[MissionResultView] ";

        [Tooltip("Gestion de la mission. Si vide, elle est recherchée.")]
        [SerializeField] private MissionController mission;
        [Tooltip("Gestionnaire des tours (pour afficher le nombre de tours). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text subtitleLabel;
        [SerializeField] private Button restartButton;
        [SerializeField] private Color victoryColor = new Color(0.45f, 0.95f, 0.55f);
        [SerializeField] private Color defeatColor = new Color(1f, 0.35f, 0.3f);

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(MissionController missionController, TurnManager turns, GameObject panelRoot, Text title, Text subtitle, Button restart)
        {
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
        }

        private void OnMissionEnded(MissionOutcome outcome)
        {
            bool victory = outcome == MissionOutcome.Victory;
            int turns = turnManager != null ? turnManager.TurnNumber : 0;

            if (titleLabel != null)
            {
                titleLabel.text = victory ? "VICTOIRE" : "DÉFAITE";
                titleLabel.color = victory ? victoryColor : defeatColor;
            }
            if (subtitleLabel != null)
            {
                string reason = victory ? "Tous les gardes ont été éliminés" : "Toute l'escouade a été éliminée";
                subtitleLabel.text = turns > 0 ? $"{reason}, en {turns} tour{(turns > 1 ? "s" : "")}." : reason + ".";
            }
            if (panel != null)
            {
                panel.SetActive(true);
            }
        }

        /// <summary>Recharge la scène en cours : la mission recommence depuis le début.</summary>
        private void Restart()
        {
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
