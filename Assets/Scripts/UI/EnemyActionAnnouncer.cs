using DoorToHeaven.AI;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Annonce des tirs des gardes, placée sur le Canvas de l'interface : « Garde A tire sur Bravo (55 %) »,
    /// dans un bandeau sous « TOUR ENNEMI ». L'annonce reste affichée jusqu'à la suivante,
    /// et disparaît à la fin du tour ennemi.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyActionAnnouncer : MonoBehaviour
    {
        [Tooltip("Déroulé du tour ennemi à écouter. Si vide, il est recherché.")]
        [SerializeField] private EnemyTurnController enemyTurn;
        [Tooltip("Gestionnaire des tours (pour cacher l'annonce hors du tour ennemi). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Bandeau de l'annonce (caché hors annonce).")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Text label;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(EnemyTurnController enemyTurnController, TurnManager turns, GameObject panelRoot, Text text)
        {
            enemyTurn = enemyTurnController;
            turnManager = turns;
            panel = panelRoot;
            label = text;
        }

        private void Awake()
        {
            if (enemyTurn == null)
            {
                enemyTurn = FindAnyObjectByType<EnemyTurnController>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            Hide();
        }

        private void OnEnable()
        {
            if (enemyTurn != null)
            {
                enemyTurn.ShotAnnounced += OnShotAnnounced;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (enemyTurn != null)
            {
                enemyTurn.ShotAnnounced -= OnShotAnnounced;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        private void OnShotAnnounced(Unit shooter, Unit target, int hitChance)
        {
            if (panel == null || label == null || shooter == null || target == null)
            {
                return;
            }

            label.text = $"{shooter.DisplayName} tire sur {target.DisplayName} ({hitChance} %)";
            panel.SetActive(true);
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase != TurnPhase.Enemy)
            {
                Hide();
            }
        }

        private void Hide()
        {
            if (panel != null)
            {
                panel.SetActive(false);
            }
        }
    }
}
