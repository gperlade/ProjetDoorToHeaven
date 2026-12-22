using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Core
{
    /// <summary>
    /// Coupe les touches du jeu pendant qu'une fenêtre bloquante est ouverte (fenêtre de détail F1) :
    /// toutes les actions des cartes données sont désactivées, sauf celles de la liste autorisée.
    /// Une action désactivée ne signale plus rien (WasPressedThisFrame reste faux) : les scripts qui la lisent
    /// n'ont rien à vérifier. Unlock réactive exactement les actions coupées par Lock, et seulement celles-là.
    /// </summary>
    public sealed class InputActionLock
    {
        private readonly List<InputAction> disabledActions = new List<InputAction>();

        public bool IsLocked { get; private set; }

        /// <summary>Désactive les actions actives des cartes nommées, sauf les actions autorisées.</summary>
        public void Lock(InputActionAsset actions, IReadOnlyList<string> mapNames, IReadOnlyList<string> allowedActionNames)
        {
            if (IsLocked || actions == null || mapNames == null)
            {
                return;
            }

            IsLocked = true;
            for (int m = 0; m < mapNames.Count; m++)
            {
                InputActionMap map = actions.FindActionMap(mapNames[m]);
                if (map == null)
                {
                    continue;
                }
                foreach (InputAction action in map.actions)
                {
                    if (action.enabled && !IsAllowed(action.name, allowedActionNames))
                    {
                        action.Disable();
                        disabledActions.Add(action);
                    }
                }
            }
        }

        /// <summary>Réactive les actions coupées par Lock.</summary>
        public void Unlock()
        {
            for (int i = 0; i < disabledActions.Count; i++)
            {
                disabledActions[i]?.Enable();
            }
            disabledActions.Clear();
            IsLocked = false;
        }

        /// <summary>Vrai si le nom d'action fait partie de la liste autorisée (public pour les tests).</summary>
        public static bool IsAllowed(string actionName, IReadOnlyList<string> allowedActionNames)
        {
            if (allowedActionNames == null)
            {
                return false;
            }
            for (int i = 0; i < allowedActionNames.Count; i++)
            {
                if (allowedActionNames[i] == actionName)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
