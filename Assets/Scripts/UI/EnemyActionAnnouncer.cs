using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Annonce des tirs pendant le tour ennemi, placée sur le Canvas de l'interface, dans un bandeau sous « TOUR ENNEMI » :
    /// tirs des gardes (« Garde A tire sur Bravo (55 %) ») et tirs de réaction des soldats en vigilance
    /// (« Bravo : tir de réaction sur Garde A (40 %) ») , rechargements (« Garde A recharge ») et grenades (« Garde A lance une grenade »). L'annonce reste affichée jusqu'à la suivante,
    /// et disparaît à la fin du tour ennemi.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyActionAnnouncer : MonoBehaviour
    {
        [Tooltip("Déroulé du tour ennemi à écouter. Si vide, il est recherché.")]
        [SerializeField] private EnemyTurnController enemyTurn;
        [Tooltip("Tirs de réaction à écouter (facultatif). Si vide, ils sont recherchés.")]
        [SerializeField] private ReactionFireController reactionFire;
        [Tooltip("Réaction des gardes à l'alerte (annonce « ENNEMIS REPÉRÉS »). Si vide, elle est recherchée.")]
        [SerializeField] private EnemyAlertReaction alertReaction;
        [Tooltip("Gestionnaire des tours (pour cacher l'annonce hors du tour ennemi). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Bandeau de l'annonce (caché hors annonce).")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Text label;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(EnemyTurnController enemyTurnController, TurnManager turns, GameObject panelRoot, Text text,
            ReactionFireController reactionFireController = null, EnemyAlertReaction enemyAlertReaction = null)
        {
            alertReaction = enemyAlertReaction;
            reactionFire = reactionFireController;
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
            if (reactionFire == null)
            {
                reactionFire = FindAnyObjectByType<ReactionFireController>();
            }
            if (alertReaction == null)
            {
                alertReaction = FindAnyObjectByType<EnemyAlertReaction>();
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
                enemyTurn.ReloadAnnounced += OnReloadAnnounced;
                enemyTurn.GrenadeAnnounced += OnGrenadeAnnounced;
                enemyTurn.MeleeAnnounced += OnMeleeAnnounced;
                enemyTurn.RadioAlertAnnounced += OnRadioAlertAnnounced;
            }
            if (reactionFire != null)
            {
                reactionFire.ReactionShotAnnounced += OnReactionShotAnnounced;
            }
            if (alertReaction != null)
            {
                alertReaction.ReactionAnnounced += OnAlertReactionAnnounced;
                alertReaction.ReactionEnded += Hide;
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
                enemyTurn.ReloadAnnounced -= OnReloadAnnounced;
                enemyTurn.GrenadeAnnounced -= OnGrenadeAnnounced;
                enemyTurn.MeleeAnnounced -= OnMeleeAnnounced;
                enemyTurn.RadioAlertAnnounced -= OnRadioAlertAnnounced;
            }
            if (reactionFire != null)
            {
                reactionFire.ReactionShotAnnounced -= OnReactionShotAnnounced;
            }
            if (alertReaction != null)
            {
                alertReaction.ReactionAnnounced -= OnAlertReactionAnnounced;
                alertReaction.ReactionEnded -= Hide;
            }
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        /// <summary>Texte de l'annonce d'un tir de garde : « Garde A tire sur Bravo (55 %) ».</summary>
        public static string FormatEnemyShot(string shooterName, string targetName, int hitChance)
        {
            return $"{shooterName} tire sur {targetName} ({hitChance} %)";
        }

        /// <summary>Texte de l'annonce d'une grenade de garde : « Garde A lance une grenade (2 soldats visés) ».</summary>
        public static string FormatGrenade(string throwerName, int soldiersInBlast)
        {
            return soldiersInBlast > 1
                ? $"{throwerName} lance une grenade ({soldiersInBlast} soldats visés)"
                : $"{throwerName} lance une grenade";
        }

        /// <summary>Texte de l'annonce d'un coup au corps à corps : « Unas D frappe Bravo (Griffes) » (étape 38).</summary>
        public static string FormatMelee(string attackerName, string targetName, string attackName)
        {
            return string.IsNullOrEmpty(attackName)
                ? $"{attackerName} frappe {targetName}"
                : $"{attackerName} frappe {targetName} ({attackName})";
        }

        private void OnMeleeAnnounced(Unit attacker, Unit target, string attackName)
        {
            if (attacker != null && target != null)
            {
                Show(FormatMelee(attacker.DisplayName, target.DisplayName, attackName));
            }
        }

        /// <summary>Texte de l'annonce d'un rechargement : « Garde A recharge ».</summary>
        public static string FormatReload(string unitName)
        {
            return $"{unitName} recharge";
        }

        /// <summary>Texte de l'annonce d'un tir de réaction : « Bravo : tir de réaction sur Garde A (40 %) ».</summary>
        public static string FormatReactionShot(string soldierName, string guardName, int hitChance)
        {
            return $"{soldierName} : tir de réaction sur {guardName} ({hitChance} %)";
        }

        private void OnShotAnnounced(Unit shooter, Unit target, int hitChance)
        {
            if (shooter != null && target != null)
            {
                Show(FormatEnemyShot(shooter.DisplayName, target.DisplayName, hitChance));
            }
        }

        private void OnGrenadeAnnounced(Unit thrower, int soldiersInBlast)
        {
            if (thrower != null)
            {
                Show(FormatGrenade(thrower.DisplayName, soldiersInBlast));
            }
        }

        private void OnReloadAnnounced(Unit unit)
        {
            if (unit != null)
            {
                Show(FormatReload(unit.DisplayName));
            }
        }

        /// <summary>Annonce d'un groupe qui passe en alerte pendant le tour du joueur.</summary>
        public const string AlertReactionText = "ENNEMIS REPÉRÉS";

        /// <summary>Annonce d'une sentinelle qui passe en alerte (étape 41) : le joueur a la fin de son tour pour réagir.</summary>
        public const string SentinelAlertText = "SENTINELLES : empêchez-les de donner l'alerte ce tour-ci";

        /// <summary>Annonce de l'alerte radio, au début du tour ennemi.</summary>
        public const string RadioAlertText = "ALERTE RADIO : tous les ennemis sont prévenus";

        private void OnAlertReactionAnnounced(int groupId)
        {
            bool isSentinel = alertReaction != null && alertReaction.TryGetComponent(out EnemyAwareness awareness)
                && awareness.GetBehavior(groupId) == EnemyGroupBehavior.Sentinel;
            Show(isSentinel ? SentinelAlertText : AlertReactionText);
        }

        private void OnRadioAlertAnnounced()
        {
            Show(RadioAlertText);
        }

        private void OnReactionShotAnnounced(Unit soldier, Unit guard, int hitChance)
        {
            if (soldier != null && guard != null)
            {
                Show(FormatReactionShot(soldier.DisplayName, guard.DisplayName, hitChance));
            }
        }

        private void Show(string text)
        {
            if (panel == null || label == null)
            {
                return;
            }

            label.text = text;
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
