using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Core
{
    /// <summary>
    /// Un système qui peut empêcher temporairement la fin du tour (par exemple pendant un déplacement).
    /// </summary>
    public interface ITurnEndBlocker
    {
        bool IsBlockingTurnEnd { get; }
    }

    /// <summary>Camp qui joue en ce moment.</summary>
    public enum TurnPhase
    {
        Player,
        Enemy,

        /// <summary>Mission terminée (victoire ou défaite) : plus personne ne joue.</summary>
        MissionOver,

        /// <summary>Avant le tour 1 : le joueur place ses soldats dans la zone de déploiement.</summary>
        Deployment
    }

    /// <summary>
    /// Gère les tours de jeu. Placé sur l'objet "TurnManager" de la scène.
    /// Déroulé : tour du joueur → EndTurn() → phase ennemie → tour suivant du joueur (numéro + 1).
    ///
    /// La phase ennemie est déroulée par l'intelligence artificielle (IEnemyPhaseRunner), qui rend la main
    /// avec CompleteEnemyPhase(). Sans intelligence artificielle dans la scène, la phase est vide et dure
    /// enemyPhaseDuration secondes (le temps d'afficher « Tour ennemi »).
    ///
    /// Ce script ne connaît ni les soldats ni l'interface : ce sont eux qui l'écoutent.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TurnManager : MonoBehaviour
    {
        private const string LogPrefix = "[TurnManager] ";

        [Tooltip("Durée de la phase ennemie quand aucune intelligence artificielle n'est présente, en secondes.")]
        [SerializeField, Min(0f)] private float enemyPhaseDuration = 1f;
        [Tooltip("La mission commence par la phase de déploiement (placement des soldats) avant le tour 1.")]
        [SerializeField] private bool startWithDeployment;

        private readonly List<ITurnEndBlocker> blockers = new List<ITurnEndBlocker>();
        private float enemyPhaseTimeLeft;
        private IEnemyPhaseRunner enemyPhaseRunner;
        private int missionStartFrame = -1;

        /// <summary>Prévient qu'un nouveau tour du joueur commence (le paramètre est son numéro).</summary>
        public event Action<int> TurnStarted;

        /// <summary>Prévient que le camp qui joue a changé (joueur ou ennemi).</summary>
        public event Action<TurnPhase> PhaseChanged;

        /// <summary>Numéro du tour en cours (à partir de 1).</summary>
        public int TurnNumber { get; private set; } = 1;

        /// <summary>
        /// Camp qui joue. Avant tout changement, la phase de départ est lue dans le réglage (déploiement ou tour du joueur) :
        /// elle est donc juste même pour un script initialisé avant ce TurnManager.
        /// </summary>
        public TurnPhase Phase
        {
            get => phaseChanged ? phase : (startWithDeployment ? TurnPhase.Deployment : TurnPhase.Player);
            private set
            {
                phase = value;
                phaseChanged = true;
            }
        }

        private TurnPhase phase;
        private bool phaseChanged;

        public bool IsPlayerTurn => Phase == TurnPhase.Player;

        /// <summary>Vrai pendant la phase de déploiement (avant le tour 1).</summary>
        public bool IsDeployment => Phase == TurnPhase.Deployment;

        /// <summary>Réglage appliqué par les outils d'éditeur : la mission commence-t-elle par le déploiement ?</summary>
        public void SetStartsWithDeployment(bool value)
        {
            startWithDeployment = value;
        }

        /// <summary>
        /// Vrai pendant la remise en place d'une mission sauvegardée (étape 55), avant la première image : les personnages reprennent
        /// leur état un par un, donc rien ne se joue encore (ni fin de mission, ni repérage, ni sons).
        /// </summary>
        public bool IsRestoring { get; private set; }

        /// <summary>La mission reprend à ce tour du joueur, sans déploiement. À appeler avant le démarrage des autres systèmes.</summary>
        internal void BeginRestore(int turnNumber)
        {
            startWithDeployment = false;
            Phase = TurnPhase.Player;
            TurnNumber = Mathf.Max(1, turnNumber);
            IsRestoring = true;
        }

        /// <summary>Tout est en place : le joueur a la main.</summary>
        internal void EndRestore()
        {
            IsRestoring = false;
            Debug.Log(LogPrefix + "Mission reprise au tour " + TurnNumber + ".", this);
        }

        /// <summary>Termine le déploiement et commence le tour 1. Retourne false hors de la phase de déploiement.</summary>
        public bool StartMission()
        {
            if (Phase != TurnPhase.Deployment)
            {
                return false;
            }

            Phase = TurnPhase.Player;
            missionStartFrame = Time.frameCount; // la touche Entrée qui lance la mission ne termine pas aussi le tour 1
            Debug.Log(LogPrefix + "Déploiement terminé : début du tour " + TurnNumber + ".", this);
            PhaseChanged?.Invoke(Phase);
            return true;
        }

        /// <summary>Faux pendant la phase ennemie, ou tant qu'un système bloque la fin du tour (ex. un soldat en mouvement).</summary>
        public bool CanEndTurn
        {
            get
            {
                if (!IsPlayerTurn || IsRestoring)
                {
                    return false;
                }
                for (int i = 0; i < blockers.Count; i++)
                {
                    if (blockers[i].IsBlockingTurnEnd)
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        /// <summary>Termine le tour du joueur et lance la phase ennemie. Retourne false si c'est impossible pour l'instant.</summary>
        public bool EndTurn()
        {
            if (!CanEndTurn || Time.frameCount == missionStartFrame)
            {
                return false;
            }

            Phase = TurnPhase.Enemy;
            enemyPhaseTimeLeft = enemyPhaseDuration;
            Debug.Log(LogPrefix + "Tour " + TurnNumber + " : phase ennemie.", this);
            NotifyPhaseChanged();
            enemyPhaseRunner?.BeginEnemyPhase();
            return true;
        }

        /// <summary>
        /// Inscrit le système qui déroule la phase ennemie (null pour revenir à la phase vide minutée).
        /// Appelé par l'intelligence artificielle ennemie à son activation.
        /// </summary>
        public void SetEnemyPhaseRunner(IEnemyPhaseRunner runner)
        {
            enemyPhaseRunner = runner;
        }

        /// <summary>Retire le système qui déroule la phase ennemie, seulement si c'est bien celui inscrit.</summary>
        public void ClearEnemyPhaseRunner(IEnemyPhaseRunner runner)
        {
            if (enemyPhaseRunner == runner)
            {
                enemyPhaseRunner = null;
            }
        }

        /// <summary>
        /// Arrête définitivement les tours (victoire ou défaite) : plus aucun camp ne joue,
        /// la fin de tour devient impossible. Appelé par la gestion de la mission.
        /// </summary>
        public void EndMission()
        {
            if (Phase == TurnPhase.MissionOver)
            {
                return;
            }

            Phase = TurnPhase.MissionOver;
            Debug.Log(LogPrefix + "Mission terminée au tour " + TurnNumber + ".", this);
            PhaseChanged?.Invoke(Phase);
        }

        /// <summary>Inscrit un système qui peut bloquer la fin du tour.</summary>
        public void RegisterBlocker(ITurnEndBlocker blocker)
        {
            if (blocker != null && !blockers.Contains(blocker))
            {
                blockers.Add(blocker);
            }
        }

        public void UnregisterBlocker(ITurnEndBlocker blocker)
        {
            blockers.Remove(blocker);
        }

        private void Update()
        {
            // Avec une intelligence artificielle, c'est elle qui termine la phase ennemie.
            if (Phase != TurnPhase.Enemy || enemyPhaseRunner != null)
            {
                return;
            }

            enemyPhaseTimeLeft -= Time.deltaTime;
            if (enemyPhaseTimeLeft <= 0f)
            {
                CompleteEnemyPhase();
            }
        }

        /// <summary>
        /// Termine la phase ennemie et commence le tour suivant du joueur.
        /// Appelé par l'intelligence artificielle quand tous les ennemis ont joué (sans effet hors de la phase ennemie).
        /// </summary>
        public void CompleteEnemyPhase()
        {
            if (Phase != TurnPhase.Enemy)
            {
                return;
            }

            Phase = TurnPhase.Player;
            TurnNumber++;
            Debug.Log(LogPrefix + "Début du tour " + TurnNumber + ".", this);
            NotifyPhaseChanged();
            TurnStarted?.Invoke(TurnNumber);
        }

        /// <summary>
        /// Vrai pendant l'annonce d'un changement de camp : les systèmes sont en train d'être prévenus un par un.
        /// Une mission qui se termine à ce moment attend l'image suivante (MissionController).
        /// </summary>
        public bool IsChangingPhase { get; private set; }

        private void NotifyPhaseChanged()
        {
            IsChangingPhase = true;
            try
            {
                PhaseChanged?.Invoke(Phase);
            }
            finally
            {
                IsChangingPhase = false;
            }
        }
    }
}
