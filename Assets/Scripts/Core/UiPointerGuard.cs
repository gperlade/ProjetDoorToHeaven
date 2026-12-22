using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.Core
{
    /// <summary>
    /// Répond à la question "la souris est-elle au-dessus de l'interface ?".
    /// Les scripts de jeu (sélection, déplacement, caméra) l'utilisent pour ignorer
    /// les clics destinés aux boutons de l'interface.
    ///
    /// À appeler depuis Update ou LateUpdate, pas depuis un rappel d'action de l'Input System
    /// (Unity afficherait un avertissement : l'état de l'interface y date de l'image précédente).
    /// </summary>
    public static class UiPointerGuard
    {
        public static bool IsPointerOverUi()
        {
            EventSystem eventSystem = EventSystem.current;
            return eventSystem != null && eventSystem.IsPointerOverGameObject();
        }

        /// <summary>
        /// Vrai pendant la saisie d'un texte (champ de texte actif, ex. renommer un soldat) :
        /// les touches du clavier servent alors à écrire, pas à piloter la caméra.
        /// </summary>
        public static bool IsTyping()
        {
            EventSystem eventSystem = EventSystem.current;
            GameObject selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            return selected != null && selected.TryGetComponent(out InputField field) && field.isFocused;
        }
    }
}
