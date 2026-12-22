using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Boutons de vitesse du jeu « ×1 », « ×2 », « ×4 », en haut à droite (placés sur le Canvas "TacticalHud").
    /// Le bouton de la vitesse en cours est mis en évidence.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameSpeedHud : MonoBehaviour
    {
        [Tooltip("Vitesse du jeu. Si vide, celle de la scène est recherchée.")]
        [SerializeField] private GameSpeedController gameSpeed;
        [Tooltip("Boutons, dans l'ordre des vitesses (×1, ×2, ×4).")]
        [SerializeField] private Button[] speedButtons;
        [SerializeField] private Color normalColor = new Color(0.12f, 0.16f, 0.20f, 0.9f);
        [SerializeField] private Color selectedColor = new Color(0.20f, 0.55f, 0.75f, 0.95f);

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GameSpeedController controller, Button[] buttons, Color normal, Color selected)
        {
            gameSpeed = controller;
            speedButtons = buttons;
            normalColor = normal;
            selectedColor = selected;
        }

        /// <summary>Texte d'un bouton de vitesse : « ×2 » (public pour les tests).</summary>
        public static string FormatSpeedLabel(float speed)
        {
            return "×" + Mathf.RoundToInt(speed);
        }

        private void Awake()
        {
            if (gameSpeed == null)
            {
                gameSpeed = FindAnyObjectByType<GameSpeedController>();
            }
            if (gameSpeed == null)
            {
                Debug.LogError("[GameSpeedHud] Aucun GameSpeedController trouvé : les boutons de vitesse sont désactivés.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (speedButtons != null)
            {
                for (int i = 0; i < speedButtons.Length; i++)
                {
                    if (speedButtons[i] != null && i < GameSpeedRules.Speeds.Length)
                    {
                        float speed = GameSpeedRules.Speeds[i];
                        speedButtons[i].onClick.AddListener(() => OnSpeedButtonClicked(speed));
                    }
                }
            }
            gameSpeed.SpeedChanged += OnSpeedChanged;
            Refresh(gameSpeed.CurrentSpeed);
        }

        private void OnDisable()
        {
            if (speedButtons != null)
            {
                for (int i = 0; i < speedButtons.Length; i++)
                {
                    if (speedButtons[i] != null)
                    {
                        speedButtons[i].onClick.RemoveAllListeners();
                    }
                }
            }
            gameSpeed.SpeedChanged -= OnSpeedChanged;
        }

        private void OnSpeedButtonClicked(float speed)
        {
            gameSpeed.SetSpeed(speed);

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void OnSpeedChanged(float speed)
        {
            Refresh(speed);
        }

        /// <summary>Met en évidence le bouton de la vitesse en cours.</summary>
        private void Refresh(float currentSpeed)
        {
            if (speedButtons == null)
            {
                return;
            }
            for (int i = 0; i < speedButtons.Length && i < GameSpeedRules.Speeds.Length; i++)
            {
                if (speedButtons[i] != null && speedButtons[i].targetGraphic != null)
                {
                    bool selected = Mathf.Approximately(GameSpeedRules.Speeds[i], currentSpeed);
                    speedButtons[i].targetGraphic.color = selected ? selectedColor : normalColor;
                }
            }
        }
    }
}
