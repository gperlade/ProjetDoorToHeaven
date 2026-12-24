using System;
using UnityEngine;

namespace DoorToHeaven.Core
{
    /// <summary>
    /// Vitesse du jeu (GameDesign, « Vitesse du jeu »), placé sur l'objet "GameSpeed" de la scène.
    /// Applique la vitesse choisie (×1, ×2 ou ×4) à tout le jeu grâce à Time.timeScale : déplacements, tirs, pauses,
    /// tour ennemi. La caméra pilotée au clavier et à la souris reste en temps réel.
    /// Chaque lancement (et chaque « Recommencer ») repart à la vitesse choisie dans les options (×1 au départ).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameSpeedController : MonoBehaviour
    {
        private const string LogPrefix = "[GameSpeedController] ";

        /// <summary>Prévient que la vitesse a changé (le paramètre est la nouvelle vitesse).</summary>
        public event Action<float> SpeedChanged;

        /// <summary>Vitesse en cours (1, 2 ou 4).</summary>
        public float CurrentSpeed { get; private set; } = 1f;

        /// <summary>Change la vitesse du jeu (ramenée à la vitesse proposée la plus proche).</summary>
        public void SetSpeed(float speed)
        {
            float sanitized = GameSpeedRules.Sanitize(speed);
            if (Mathf.Approximately(sanitized, CurrentSpeed) && Mathf.Approximately(Time.timeScale, sanitized))
            {
                return;
            }

            CurrentSpeed = sanitized;
            Time.timeScale = sanitized;
            Debug.Log(LogPrefix + $"Vitesse du jeu : ×{sanitized:0}.", this);
            SpeedChanged?.Invoke(sanitized);
        }

        private void Awake()
        {
            CurrentSpeed = GameSpeedRules.Sanitize(GameOptionsStore.Current.combatStartSpeed);
            Time.timeScale = CurrentSpeed;
        }

        private void OnDestroy()
        {
            // Time.timeScale est global : on le remet à la normale en quittant la scène.
            Time.timeScale = 1f;
        }
    }
}
