using DoorToHeaven.BaseManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>Boutons de vitesse du temps de la base (PAUSE, ×1, ×6, ×24) : le bouton de la vitesse choisie est mis en valeur.</summary>
    [DisallowMultipleComponent]
    public sealed class ClockHud : MonoBehaviour
    {
        [SerializeField] private BaseClock clock;
        [Tooltip("Un bouton par vitesse, dans l'ordre de BaseClock.HoursPerSecond.")]
        [SerializeField] private Button[] speedButtons = new Button[0];
        [SerializeField] private Color normalColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        [SerializeField] private Color activeColor = new Color(0.85f, 0.62f, 0.18f, 0.95f);

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(BaseClock baseClock, Button[] buttons, Color normal, Color active)
        {
            clock = baseClock;
            speedButtons = buttons ?? new Button[0];
            normalColor = normal;
            activeColor = active;
        }

        private void OnEnable()
        {
            for (int i = 0; i < speedButtons.Length; i++)
            {
                int speed = i;
                speedButtons[i]?.onClick.AddListener(() => clock?.SetSpeed(speed));
            }
            if (clock != null)
            {
                clock.SpeedChanged += OnSpeedChanged;
            }
        }

        private void OnDisable()
        {
            foreach (Button button in speedButtons)
            {
                button?.onClick.RemoveAllListeners();
            }
            if (clock != null)
            {
                clock.SpeedChanged -= OnSpeedChanged;
            }
        }

        private void Start()
        {
            OnSpeedChanged(clock != null ? clock.SpeedIndex : 0);
        }

        private void OnSpeedChanged(int speed)
        {
            for (int i = 0; i < speedButtons.Length; i++)
            {
                if (speedButtons[i] != null && speedButtons[i].targetGraphic != null)
                {
                    speedButtons[i].targetGraphic.color = i == speed ? activeColor : normalColor;
                }
            }
        }
    }
}
