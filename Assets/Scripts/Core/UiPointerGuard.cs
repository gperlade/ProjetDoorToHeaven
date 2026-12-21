using UnityEngine.EventSystems;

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
    }
}
