using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Réaction à l'alerte (GameDesign, « Réaction à l'alerte »), placée sur "EnemyForces".
    /// Quand un groupe passe en alerte pendant le tour du joueur, le tour du joueur est interrompu : l'action en cours
    /// se termine (déplacement, grenade, tirs de réaction), puis la caméra se tourne vers les gardes visibles du groupe,
    /// l'annonce « ENNEMIS REPÉRÉS » s'affiche et chaque garde fait un déplacement gratuit vers une couverture
    /// (EnemyTurnController.PlayAlertMove). Les tirs de vigilance peuvent partir pendant ce déplacement. Ensuite la main
    /// revient au joueur. Pendant le tour ennemi, un groupe qui passe en alerte n'a pas ce déplacement : il joue à son tour.
    /// Pendant l'interruption, les touches du jeu et de la caméra sont coupées et la fin de tour est bloquée ;
    /// l'interface (InterruptionBlocker) bloque les clics.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyAwareness), typeof(EnemyTurnController))]
    public sealed class EnemyAlertReaction : MonoBehaviour, ITurnEndBlocker
    {
        private const string LogPrefix = "[EnemyAlertReaction] ";
        private static readonly string[] LockedMaps = { "Tactical", "Camera" };
        private static readonly string[] AllowedActions = { "PointerPosition" };

        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Caméra tournée vers le groupe alerté. Si vide, elle est recherchée.")]
        [SerializeField] private CameraController cameraController;
        [Tooltip("Sélection des soldats (la main revient au soldat sélectionné). Si vide, elle est recherchée.")]
        [SerializeField] private UnitSelectionController selection;
        [Tooltip("Tirs de réaction des soldats en vigilance. Si vide, ils sont recherchés.")]
        [SerializeField] private ReactionFireController reactionFire;
        [Tooltip("Lanceur de grenades (on attend la fin d'une explosion). Si vide, il est recherché.")]
        [SerializeField] private GrenadeThrower grenadeThrower;

        private readonly List<int> pendingGroups = new List<int>();
        private readonly List<Unit> members = new List<Unit>();
        private readonly InputActionLock inputLock = new InputActionLock();
        private EnemyAwareness awareness;
        private EnemyTurnController enemyTurn;
        private TargetingController targeting;
        private TacticalModeState modeState;
        private bool interruptionStarted;
        private Coroutine routine;

        /// <summary>Prévient que le tour du joueur est interrompu par une réaction de gardes.</summary>
        public event Action ReactionStarted;

        /// <summary>Prévient qu'un groupe alerté va se mettre à couvert, avec au moins un garde visible (annonce « ENNEMIS REPÉRÉS »).</summary>
        public event Action<int> ReactionAnnounced;

        /// <summary>Prévient que la main revient au joueur.</summary>
        public event Action ReactionEnded;

        /// <summary>Vrai pendant l'interruption du tour du joueur.</summary>
        public bool IsReacting { get; private set; }

        bool ITurnEndBlocker.IsBlockingTurnEnd => IsReacting;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns, CameraController cameraToFocus, UnitSelectionController unitSelection,
            ReactionFireController reactionFireController, GrenadeThrower grenades)
        {
            turnManager = turns;
            cameraController = cameraToFocus;
            selection = unitSelection;
            reactionFire = reactionFireController;
            grenadeThrower = grenades;
        }

        /// <summary>Vrai si un groupe qui passe en alerte dans cette phase a droit au déplacement gratuit (public pour les tests).</summary>
        public static bool GrantsAlertMove(TurnPhase phase)
        {
            return phase == TurnPhase.Player;
        }

        private void Awake()
        {
            awareness = GetComponent<EnemyAwareness>();
            enemyTurn = GetComponent<EnemyTurnController>();
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (cameraController == null)
            {
                cameraController = FindAnyObjectByType<CameraController>();
            }
            if (selection == null)
            {
                selection = FindAnyObjectByType<UnitSelectionController>();
            }
            if (reactionFire == null)
            {
                reactionFire = FindAnyObjectByType<ReactionFireController>();
            }
            if (grenadeThrower == null)
            {
                grenadeThrower = FindAnyObjectByType<GrenadeThrower>();
            }
            if (selection != null)
            {
                targeting = selection.GetComponent<TargetingController>();
                modeState = selection.GetComponent<TacticalModeState>();
            }
        }

        private void OnEnable()
        {
            awareness.GroupAlerted += OnGroupAlerted;
            if (turnManager != null)
            {
                turnManager.RegisterBlocker(this);
            }
        }

        private void OnDisable()
        {
            awareness.GroupAlerted -= OnGroupAlerted;
            if (turnManager != null)
            {
                turnManager.UnregisterBlocker(this);
            }
            // Une coroutine s'arrête avec son objet : on rend toujours la main au joueur.
            routine = null;
            pendingGroups.Clear();
            EndReaction(false);
        }

        private void OnGroupAlerted(int groupId)
        {
            if (turnManager == null || !GrantsAlertMove(turnManager.Phase))
            {
                return; // pendant le tour ennemi : le groupe jouera normalement à son tour
            }
            if (awareness.IsHunterGroup(groupId) || groupId >= Objectives.InfiltrationRules.GroupBase) // étape 112 : l'infiltré est déjà au contact
            {
                return; // étape 89 : un Ashrak surpris ne court pas se mettre à couvert, il attend son tour
            }
            if (!pendingGroups.Contains(groupId))
            {
                pendingGroups.Add(groupId);
            }
            if (routine == null)
            {
                routine = StartCoroutine(RunReaction());
            }
        }

        private IEnumerator RunReaction()
        {
            IsReacting = true; // bloque déjà la fin du tour

            // 1. L'action du joueur se termine d'abord (fin du déplacement, explosion, tirs de réaction en cours).
            // Le tir de l'Assaut éclair fait partie de l'action : le joueur peut le viser et le tirer (touches non coupées).
            yield return null;
            while (IsPlayerActionRunning() || IsAssaultShotAimOpen())
            {
                yield return null;
            }

            // 2. Interruption : touches coupées, clics bloqués (InterruptionBlocker), vigilance active hors tour.
            inputLock.Lock(InputSystem.actions, LockedMaps, AllowedActions);
            if (reactionFire != null)
            {
                reactionFire.SetOutOfTurnReactionsAllowed(true);
            }
            interruptionStarted = true;
            ReactionStarted?.Invoke();

            EnemyBehaviorData behavior = enemyTurn.Behavior;
            float focusDelay = behavior != null ? behavior.DelayAfterFocus : 0.6f;
            float announcementDelay = behavior != null ? behavior.DelayAfterAnnouncement : 0.8f;

            // 3. Chaque groupe alerté (d'autres peuvent s'ajouter en route : un garde qui court peut en repérer d'autres).
            while (pendingGroups.Count > 0 && IsPlayerTurn)
            {
                int groupId = pendingGroups[0];
                pendingGroups.RemoveAt(0);
                awareness.GetGroupMembers(groupId, members);

                // Caméra et annonce seulement si le joueur voit au moins un garde du groupe (brouillard de guerre).
                if (TryGetVisibleCenter(out Vector3 center))
                {
                    if (cameraController != null)
                    {
                        cameraController.FocusOn(center);
                    }
                    ReactionAnnounced?.Invoke(groupId);
                    yield return new WaitForSeconds(focusDelay);
                    yield return GameSpeedRules.WaitAfterAnnouncement(announcementDelay);
                }
                else
                {
                    Debug.Log(LogPrefix + $"Groupe {groupId} alerté hors de vue : il se met à couvert sans être montré.", this);
                }

                for (int i = 0; i < members.Count && IsPlayerTurn; i++)
                {
                    yield return enemyTurn.PlayAlertMove(members[i]);
                    // Les tirs de vigilance déclenchés pendant la course sont résolus avant le garde suivant.
                    while (reactionFire != null && reactionFire.IsResolving)
                    {
                        yield return null;
                    }
                }

                // Une fois à couvert, les gardes peuvent repérer d'autres soldats (et alerter d'autres groupes).
                awareness.CheckForVisibleSoldiers();
            }

            routine = null;
            EndReaction(IsPlayerTurn);
        }

        /// <summary>Rend la main au joueur ; giveBackControl : la caméra revient sur le soldat sélectionné.</summary>
        private void EndReaction(bool giveBackControl)
        {
            if (!IsReacting)
            {
                return;
            }

            IsReacting = false;
            inputLock.Unlock();
            if (reactionFire != null)
            {
                reactionFire.SetOutOfTurnReactionsAllowed(false);
            }
            if (interruptionStarted)
            {
                interruptionStarted = false;
                ReactionEnded?.Invoke();
            }

            // Resélectionner le soldat recentre la caméra sur lui et recalcule sa zone de déplacement (des cases ont pu être prises).
            // Seulement en mode déplacement : resélectionner annulerait une visée ou un choix en cours.
            if (giveBackControl && selection != null && selection.SelectedUnit != null
                && (modeState == null || modeState.Current == TacticalMode.Move))
            {
                selection.Select(selection.SelectedUnit);
            }
        }

        private bool IsPlayerTurn => turnManager != null && turnManager.Phase == TurnPhase.Player;

        private bool IsAssaultShotAimOpen()
        {
            return targeting != null && targeting.IsAiming && targeting.Purpose == AimPurpose.AssaultShot;
        }

        private bool IsPlayerActionRunning()
        {
            if ((grenadeThrower != null && grenadeThrower.IsThrowing) || (reactionFire != null && reactionFire.IsResolving))
            {
                return true;
            }
            if (selection != null)
            {
                IReadOnlyList<Unit> squad = selection.Units;
                for (int i = 0; i < squad.Count; i++)
                {
                    if (squad[i] != null && squad[i].TryGetComponent(out UnitMovement movement) && movement.IsMoving)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Centre des gardes du groupe que le joueur voit ; false s'il n'en voit aucun.</summary>
        private bool TryGetVisibleCenter(out Vector3 center)
        {
            center = Vector3.zero;
            int count = 0;
            for (int i = 0; i < members.Count; i++)
            {
                if (TargetFinder.IsInPlay(members[i]) && UnitVisibility.IsVisibleToPlayer(members[i]))
                {
                    center += members[i].transform.position;
                    count++;
                }
            }
            if (count == 0)
            {
                return false;
            }
            center /= count;
            return true;
        }
    }
}
