using DoorToHeaven.Core;
using DoorToHeaven.Objectives;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Bouton de l'action « Interagir » (étape 40d), placé sur le Canvas "TacticalHud", au-dessus de FIN DE TOUR : « PRENDRE L'ARTEFACT (0) »,
    /// « COMPOSER LA PORTE (0) »… Il n'apparaît que si le soldat sélectionné est à côté de quelque chose, et il est grisé sans point d'action.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InteractHud : MonoBehaviour
    {
        [Tooltip("Action « Interagir ». Si vide, celle de la scène est recherchée.")]
        [SerializeField] private InteractController interact;
        [SerializeField] private Button button;
        [SerializeField] private Text label;

        private string shownLabel;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(InteractController controller, Button interactButton, Text buttonLabel)
        {
            interact = controller;
            button = interactButton;
            label = buttonLabel;
        }

        /// <summary>« PRENDRE L'ARTEFACT » et la touche, sur deux lignes.</summary>
        public static string FormatLabel(string action)
        {
            return action + ControlsCatalog.Format("\n<size=16>({Tactical/Interact})</size>");
        }

        private void Awake()
        {
            if (interact == null)
            {
                interact = FindAnyObjectByType<InteractController>();
            }
            if (interact == null || button == null)
            {
                Debug.LogError("[InteractHud] InteractController ou bouton manquant : le bouton Interagir est désactivé.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            button?.onClick.AddListener(OnButtonClicked);
            KeyBindings.Changed += ForgetShownLabel;
        }

        private void OnDisable()
        {
            button?.onClick.RemoveListener(OnButtonClicked);
            KeyBindings.Changed -= ForgetShownLabel;
        }

        /// <summary>Touche changée dans les options : le texte du bouton sera réécrit à la prochaine image.</summary>
        private void ForgetShownLabel()
        {
            shownLabel = null;
        }

        private void Update()
        {
            IMissionInteraction available = interact.Available;
            bool visible = available != null;
            if (button.gameObject.activeSelf != visible)
            {
                button.gameObject.SetActive(visible);
            }
            if (!visible)
            {
                return;
            }
            if (label != null && shownLabel != available.Label)
            {
                shownLabel = available.Label;
                label.text = FormatLabel(shownLabel);
            }
            bool interactable = interact.CanInteract;
            if (button.interactable != interactable)
            {
                button.interactable = interactable;
            }
        }

        private void OnButtonClicked()
        {
            interact.TryInteract();

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
