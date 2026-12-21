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

    /// <summary>
    /// Gère les tours de jeu. Placé sur l'objet "TurnManager" de la scène.
    /// - Le premier tour porte le numéro 1.
    /// - EndTurn() passe au tour suivant et annonce TurnStarted : les soldats rechargent leurs points.
    /// - Pas de tour ennemi pour l'instant : le joueur rejoue aussitôt.
    ///
    /// Ce script ne connaît ni les soldats ni l'interface : ce sont eux qui l'écoutent.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TurnManager : MonoBehaviour
    {
        private const string LogPrefix = "[TurnManager] ";

        private readonly List<ITurnEndBlocker> blockers = new List<ITurnEndBlocker>();

        /// <summary>Prévient qu'un nouveau tour commence (le paramètre est son numéro).</summary>
        public event Action<int> TurnStarted;

        /// <summary>Numéro du tour en cours (à partir de 1).</summary>
        public int TurnNumber { get; private set; } = 1;

        /// <summary>Faux tant qu'un système bloque la fin du tour (ex. un soldat en mouvement).</summary>
        public bool CanEndTurn
        {
            get
            {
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

        /// <summary>Termine le tour en cours et commence le suivant. Retourne false si c'est impossible pour l'instant.</summary>
        public bool EndTurn()
        {
            if (!CanEndTurn)
            {
                return false;
            }

            TurnNumber++;
            Debug.Log(LogPrefix + "Début du tour " + TurnNumber + ".", this);
            TurnStarted?.Invoke(TurnNumber);
            return true;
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
    }
}
