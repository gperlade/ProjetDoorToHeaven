using DoorToHeaven.AI;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Écran invisible qui bloque tous les clics (boutons de l'interface et jeu) pendant que les gardes réagissent
    /// à une alerte au milieu du tour du joueur (EnemyAlertReaction). Placé sur le Canvas "TacticalHud".
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InterruptionBlocker : MonoBehaviour
    {
        [Tooltip("Réaction des gardes à l'alerte. Si vide, elle est recherchée.")]
        [SerializeField] private EnemyAlertReaction alertReaction;
        [Tooltip("Objet plein écran (image transparente qui capte les clics), caché hors interruption.")]
        [SerializeField] private GameObject blocker;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(EnemyAlertReaction reaction, GameObject blockerRoot)
        {
            alertReaction = reaction;
            blocker = blockerRoot;
        }

        private void Awake()
        {
            if (alertReaction == null)
            {
                alertReaction = FindAnyObjectByType<EnemyAlertReaction>();
            }
            SetBlocking(false);
        }

        private void OnEnable()
        {
            if (alertReaction != null)
            {
                alertReaction.ReactionStarted += OnReactionStarted;
                alertReaction.ReactionEnded += OnReactionEnded;
            }
        }

        private void OnDisable()
        {
            if (alertReaction != null)
            {
                alertReaction.ReactionStarted -= OnReactionStarted;
                alertReaction.ReactionEnded -= OnReactionEnded;
            }
            SetBlocking(false);
        }

        private void OnReactionStarted()
        {
            SetBlocking(true);
        }

        private void OnReactionEnded()
        {
            SetBlocking(false);
        }

        private void SetBlocking(bool blocking)
        {
            if (blocker != null && blocker.activeSelf != blocking)
            {
                blocker.SetActive(blocking);
            }
        }
    }
}
