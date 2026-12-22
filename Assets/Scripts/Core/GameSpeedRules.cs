using UnityEngine;

namespace DoorToHeaven.Core
{
    /// <summary>
    /// Règles de la vitesse du jeu (logique pure, testée). GameDesign, « Vitesse du jeu » :
    /// trois vitesses (×1, ×2, ×4) qui accélèrent tout le jeu ; les annonces restent lisibles au moins 0,4 seconde.
    /// </summary>
    public static class GameSpeedRules
    {
        /// <summary>Vitesses proposées, dans l'ordre des boutons.</summary>
        public static readonly float[] Speeds = { 1f, 2f, 4f };

        /// <summary>Durée minimale (temps réel, en secondes) d'affichage d'une annonce avant l'action qu'elle annonce.</summary>
        public const float MinAnnouncementSeconds = 0.4f;

        /// <summary>Vitesse valide la plus proche parmi Speeds (×1 si la valeur n'a pas de sens).</summary>
        public static float Sanitize(float speed)
        {
            float best = Speeds[0];
            for (int i = 1; i < Speeds.Length; i++)
            {
                if (Mathf.Abs(Speeds[i] - speed) < Mathf.Abs(best - speed))
                {
                    best = Speeds[i];
                }
            }
            return best;
        }

        /// <summary>
        /// Temps réel d'attente après une annonce : la pause prévue (à vitesse ×1) divisée par la vitesse, mais au moins
        /// MinAnnouncementSeconds pour rester lisible, sans jamais dépasser la pause prévue.
        /// </summary>
        public static float GetAnnouncementRealSeconds(float delayAtNormalSpeed, float speed)
        {
            if (delayAtNormalSpeed <= 0f)
            {
                return 0f;
            }
            if (speed <= 0f)
            {
                return delayAtNormalSpeed;
            }
            float minimum = Mathf.Min(MinAnnouncementSeconds, delayAtNormalSpeed);
            return Mathf.Max(delayAtNormalSpeed / speed, minimum);
        }

        /// <summary>Attente à utiliser dans une coroutine après une annonce (temps réel, selon la vitesse en cours).</summary>
        public static WaitForSecondsRealtime WaitAfterAnnouncement(float delayAtNormalSpeed)
        {
            return new WaitForSecondsRealtime(GetAnnouncementRealSeconds(delayAtNormalSpeed, Time.timeScale));
        }
    }
}
