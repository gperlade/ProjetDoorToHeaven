using UnityEngine;

namespace DoorToHeaven.Core
{
    /// <summary>
    /// Partage de la touche Échap entre les fenêtres (étape 36).
    /// Un script qui utilise Échap pour fermer quelque chose (fenêtre, visée, construction) appelle Consume ;
    /// le menu pause, qui lit Échap après tous les autres (LateUpdate), ne s'ouvre que si personne ne l'a utilisée.
    /// Ainsi, Échap ferme d'abord la fenêtre ouverte, puis ouvre le menu pause au second appui.
    /// </summary>
    public static class UiEscape
    {
        private static int consumedFrame = -1;

        /// <summary>Signale que l'appui sur Échap de cette image a déjà servi.</summary>
        public static void Consume()
        {
            consumedFrame = Time.frameCount;
        }

        /// <summary>Vrai si un script a déjà utilisé Échap pendant cette image.</summary>
        public static bool ConsumedThisFrame => consumedFrame == Time.frameCount;
    }
}
