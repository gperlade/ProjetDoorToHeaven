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

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(DeploymentController controller, TurnManager turns, Button start, GameObject endTurn, GameObject actions,
            GameObject help)
        {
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
            if (turnManager == null)
            {
                Debug.LogError("[DeploymentHud] Aucun TurnManager trouvé : l'interface du déploiement est désactivée.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            turnManager.PhaseChanged += OnPhaseChanged;
            if (startButton != null)
            {
                startButton.onClick.AddListener(OnStartClicked);
            }
            OnPhaseChanged(turnManager.Phase);
        }

        private void OnDisable()
        {
            turnManager.PhaseChanged -= OnPhaseChanged;
            if (startButton != null)
            {
                startButton.onClick.RemoveListener(OnStartClicked);
            }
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
