using System.Text;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Interface de la vigilance, placée sur le Canvas "TacticalHud" :
    /// - bouton "VIGILANCE (2)" dans la ligne d'actions en bas au centre (2e) (il devient "ANNULER (Échap)" pendant le choix) ;
    /// - panneau d'aide en bas au centre pendant le choix : consignes et nombre de gardes surveillés.
    /// Les textes ne sont mis à jour que lorsque le choix change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OverwatchHud : MonoBehaviour
    {
        private const string OverwatchButtonLabel = "VIGILANCE\n<size=16>({Tactical/Overwatch})</size>";
        private const string CancelButtonLabel = "ANNULER\n<size=16>(Échap)</size>";

        [Tooltip("Contrôleur de vigilance. Si vide, celui de la scène est recherché.")]
        [SerializeField] private OverwatchController overwatch;

        [Header("Panneau d'aide")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailsLabel;
        [SerializeField] private Text hintLabel;

        [Header("Bouton")]
        [SerializeField] private Button overwatchButton;
        [SerializeField] private Text overwatchButtonText;

        private readonly StringBuilder builder = new StringBuilder();

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(OverwatchController controller, GameObject panelRoot, Text title, Text details, Text hint,
            Button button, Text buttonText)
        {
            overwatch = controller;
            panel = panelRoot;
            titleLabel = title;
            detailsLabel = details;
            hintLabel = hint;
            overwatchButton = button;
            overwatchButtonText = buttonText;
        }

        private void Awake()
        {
            if (overwatch == null)
            {
                overwatch = FindAnyObjectByType<OverwatchController>();
            }
            if (overwatch == null)
            {
                Debug.LogError("[OverwatchHud] Aucun OverwatchController trouvé : l'interface de vigilance est désactivée.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            overwatch.ChoiceStarted += Refresh;
            overwatch.ChoiceEnded += Refresh;
            overwatch.DirectionChanged += Refresh;
            KeyBindings.Changed += Refresh;
            if (overwatchButton != null)
            {
                overwatchButton.onClick.AddListener(OnOverwatchButtonClicked);
            }
            Refresh();
        }

        private void OnDisable()
        {
            overwatch.ChoiceStarted -= Refresh;
            overwatch.ChoiceEnded -= Refresh;
            overwatch.DirectionChanged -= Refresh;
            KeyBindings.Changed -= Refresh;
            if (overwatchButton != null)
            {
                overwatchButton.onClick.RemoveListener(OnOverwatchButtonClicked);
            }
        }

        private void Update()
        {
            bool interactable = overwatch.IsChoosing || overwatch.CanStartOverwatch;
            if (overwatchButton != null && overwatchButton.interactable != interactable)
            {
                overwatchButton.interactable = interactable;
            }
        }

        private void OnOverwatchButtonClicked()
        {
            if (overwatch.IsChoosing)
            {
                overwatch.CancelOverwatch();
            }
            else
            {
                overwatch.TryStartOverwatch();
            }

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void Refresh()
        {
            if (overwatchButtonText != null)
            {
                overwatchButtonText.text = overwatch.IsChoosing ? CancelButtonLabel : ControlsCatalog.Format(OverwatchButtonLabel);
            }

            if (panel != null)
            {
                panel.SetActive(overwatch.IsChoosing);
            }
            if (!overwatch.IsChoosing)
            {
                return;
            }

            SetText(titleLabel, "VIGILANCE");

            int count = overwatch.WatchedEnemies.Count;
            builder.Clear();
            builder.Append("Orientez la zone surveillée avec la souris.\n");
            if (count == 0)
            {
                builder.Append("Aucun garde visible dans cette zone pour l'instant.");
            }
            else
            {
                builder.Append(count).Append(count > 1 ? " gardes visibles dans cette zone." : " garde visible dans cette zone.");
            }
            builder.Append("\nCoût : tous les points d'action restants.");
            SetText(detailsLabel, builder.ToString());
            SetText(hintLabel, "Clic gauche : valider   ·   Échap ou clic droit : annuler");
        }

        private static void SetText(Text label, string value)
        {
            if (label != null)
            {
                label.text = value;
            }
        }
    }
}
