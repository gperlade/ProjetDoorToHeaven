using System;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Approche discrète et embuscade (étape 79), ajouté sur "EnemyForces" par MissionMapBuilder.
    /// EnemyAwareness dit si l'escouade est dissimulée. Ce composant gère l'embuscade : tant que l'escouade est dissimulée, ses tirs
    /// ont un bonus contre un groupe au repos. Le premier tir donne l'alerte ; les soldats en vigilance gardent ce bonus, sans malus de
    /// réaction, pendant que le groupe attaqué court se mettre à couvert.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyAwareness))]
    public sealed class SquadConcealment : MonoBehaviour
    {
        private EnemyAwareness awareness;
        private EnemyAlertReaction alertReaction;
        private ReactionFireController reactionFire;
        private TurnManager turns;
        private EnemyBehaviorData behavior;
        private bool broken;
        private bool ambushRunning;
        private int ambushGroup;

        /// <summary>Celui de la mission en cours (null : scène sans approche discrète).</summary>
        public static SquadConcealment Active { get; private set; }

        /// <summary>L'ennemi sait que l'escouade est là. Paramètre : vrai si c'est une embuscade du joueur, faux si elle a été repérée.</summary>
        public event Action<bool> Broken;

        /// <summary>Vrai tant que l'ennemi ne sait pas que l'escouade est là.</summary>
        public bool IsConcealed => awareness != null && awareness.IsSquadConcealed;

        /// <summary>Vrai de la première attaque jusqu'à la fin de la course du groupe attaqué.</summary>
        public bool IsAmbushRunning => ambushRunning;

        public int AmbushAim => behavior != null ? behavior.AmbushAim : 10;
        public int AmbushCritical => behavior != null ? behavior.AmbushCritical : 20;

        /// <summary>Vrai si ce tir est une embuscade : un soldat, sur un ennemi qui ne se doutait de rien, ou caché par un voile (étape 118).</summary>
        public static bool IsAmbush(Unit shooter, Unit target)
        {
            return Active != null && shooter != null && target != null
                && shooter.Team == UnitTeam.Player && target.Team == UnitTeam.Enemy 
                && (Active.Covers(target) || UnitVeil.IsVeiled(shooter));
        }

        private bool Covers(Unit target)
        {
            return IsConcealed ? !awareness.IsEnemyAlerted(target) : ambushRunning && awareness.GetGroupId(target) == ambushGroup;
        }

        private void Awake()
        {
            awareness = GetComponent<EnemyAwareness>();
            alertReaction = GetComponent<EnemyAlertReaction>();
            behavior = TryGetComponent(out EnemyTurnController enemyTurn) ? enemyTurn.Behavior : null;
            reactionFire = FindAnyObjectByType<ReactionFireController>();
            turns = FindAnyObjectByType<TurnManager>();
        }

        private void OnEnable()
        {
            Active = this;
            awareness.GroupAlerted += OnGroupAlerted;
            if (alertReaction != null)
            {
                alertReaction.ReactionEnded += EndAmbush;
            }
            if (reactionFire != null)
            {
                reactionFire.ReactionEnded += OnReactionShotsEnded;
            }
            if (turns != null)
            {
                turns.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (Active == this)
            {
                Active = null;
            }
            awareness.GroupAlerted -= OnGroupAlerted;
            if (alertReaction != null)
            {
                alertReaction.ReactionEnded -= EndAmbush;
            }
            if (reactionFire != null)
            {
                reactionFire.ReactionEnded -= OnReactionShotsEnded;
            }
            if (turns != null)
            {
                turns.PhaseChanged -= OnPhaseChanged;
            }
        }

        // Une mission reprise en plein combat (étape 55) : l'alerte est déjà donnée, il n'y a plus rien à annoncer.
        private void OnGroupAlerted(int groupId)
        {
            if (broken)
            {
                return;
            }
            broken = true;
            ambushRunning = awareness.LastAlertCause == AlertCause.Attacked;
            ambushGroup = groupId;
            Broken?.Invoke(ambushRunning);
        }

        private void EndAmbush() => ambushRunning = false;

        private void OnPhaseChanged(TurnPhase phase) => ambushRunning = false;

        // Pendant le tour ennemi (patrouille tombée dans une vigilance), pas de course à couvert : l'embuscade s'arrête après ces tirs.
        private void OnReactionShotsEnded()
        {
            if (turns == null || turns.Phase == TurnPhase.Enemy)
            {
                ambushRunning = false;
            }
        }
    }
}
