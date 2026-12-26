using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Interface du déploiement, placée sur le Canvas "TacticalHud" : pendant la phase de déploiement,
    /// le bouton « COMMENCER LA MISSION (Entrée) » remplace « FIN DE TOUR », la ligne d'actions est cachée
    /// et un panneau d'aide explique le placement. Tout revient à la normale au lancement du tour 1.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DeploymentHud : MonoBehaviour
    {
        [SerializeField] private DeploymentController deployment;
        [SerializeField] private TurnManager turnManager;
        [SerializeField] private Button startButton;
        [Tooltip("Bouton « FIN DE TOUR », caché pendant le déploiement.")]
        [SerializeField] private GameObject endTurnButton;
        [Tooltip("Ligne des boutons d'actions, cachée pendant le déploiement.")]
        [SerializeField] private GameObject actionBar;
        [Tooltip("Panneau d'aide du déploiement.")]
        [SerializeField] private GameObject helpPanel;
        [Tooltip("Texte de ce panneau : une ligne de plus si une sonde a repéré des ennemis (étape 51).")]
        [SerializeField] private Text helpLabel;
        [SerializeField] private EnemyGhostView ghosts;

        /// <summary>Place de la ligne de la sonde, en pixels.</summary>
        private const float ProbeLineHeight = 56f;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(DeploymentController controller, TurnManager turns, Button start, GameObject endTurn, GameObject actions,
            GameObject help, Text helpText = null, EnemyGhostView ghostView = null)
        {
            helpLabel = helpText;
            ghosts = ghostView;
            deployment = controller;
            turnManager = turns;
            startButton = start;
            endTurnButton = endTurn;
            actionBar = actions;
            helpPanel = help;
        }

        private void Awake()
        {
            if (deployment == null)
            {
                deployment = FindAnyObjectByType<DeploymentController>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (ghosts == null)
            {
                ghosts = FindAnyObjectByType<EnemyGhostView>();
            }
            if (turnManager == null)
            {
                Debug.LogError("[DeploymentHud] Aucun TurnManager trouvé : l'interface du déploiement est désactivée.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            turnManager.PhaseChanged += OnPhaseChanged;
            if (ghosts != null)
            {
                ghosts.EnemiesScouted += OnEnemiesScouted;
                ghosts.GuardsReported += OnGuardsReported;
            }
            if (startButton != null)
            {
                startButton.onClick.AddListener(OnStartClicked);
            }
            OnPhaseChanged(turnManager.Phase);
        }

        private void OnDisable()
        {
            turnManager.PhaseChanged -= OnPhaseChanged;
            if (ghosts != null)
            {
                ghosts.EnemiesScouted -= OnEnemiesScouted;
                ghosts.GuardsReported -= OnGuardsReported;
            }
            if (startButton != null)
            {
                startButton.onClick.RemoveListener(OnStartClicked);
            }
        }

        /// <summary>Étape 51 : le panneau d'aide s'agrandit pour dire ce que la sonde a vu.</summary>
        private void OnEnemiesScouted(int count)
        {
            AddHelpLine(count > 0
                ? $"Sonde : {count} ennemi{(count > 1 ? "s" : string.Empty)} dehors (silhouettes grises). Ils ont pu bouger."
                : "Sonde : aucun ennemi dehors. Ils sont dans les bâtiments.");
        }

        /// <summary>Étape 83 : ce que les agents tok'ra ont signalé.</summary>
        private void OnGuardsReported(int count)
        {
            AddHelpLine(count > 1 ? $"Tok'ra : {count} gardes signalés sur le site (silhouettes grises)."
                : "Tok'ra : un garde signalé sur le site (silhouette grise).");
        }

        private void AddHelpLine(string text)
        {
            if (helpLabel == null || helpPanel == null)
            {
                return;
            }
            helpLabel.text += $"\n<color=#E0B45A>{text}</color>";
            var rect = (RectTransform)helpPanel.transform;
            rect.sizeDelta += new Vector2(0f, ProbeLineHeight);
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            bool deploying = phase == TurnPhase.Deployment;
            SetActive(startButton != null ? startButton.gameObject : null, deploying);
            SetActive(helpPanel, deploying);
            SetActive(endTurnButton, !deploying);
            SetActive(actionBar, !deploying);
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }

        private void OnStartClicked()
        {
            if (deployment != null)
            {
                deployment.StartMission();
            }
            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton devenu « FIN DE TOUR ».
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
