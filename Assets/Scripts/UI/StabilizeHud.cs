using DoorToHeaven.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Bouton "STABILISER (7)" (étape 33), placé sur le Canvas "TacticalHud", dans la ligne d'actions en bas au centre.
    /// Il n'apparaît que lorsqu'un soldat est à terre, et il est grisé si le soldat sélectionné ne peut pas le relever
    /// (pas à côté, plus de point…).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StabilizeHud : MonoBehaviour
    {
        [Tooltip("Action « Stabiliser ». Si vide, celle de la scène est recherchée.")]
        [SerializeField] private StabilizeController stabilize;
        [SerializeField] private Button stabilizeButton;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(StabilizeController controller, Button button)
        {
            stabilize = controller;
            stabilizeButton = button;
        }

        private void Awake()
        {
            if (stabilize == null)
            {
                stabilize = FindAnyObjectByType<StabilizeController>();
            }
            if (stabilize == null)
            {
                Debug.LogError("[StabilizeHud] Aucun StabilizeController trouvé : le bouton Stabiliser est désactivé.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            stabilizeButton?.onClick.AddListener(OnButtonClicked);
        }

        private void OnDisable()
        {
            stabilizeButton?.onClick.RemoveListener(OnButtonClicked);
        }

        private void Update()
        {
            if (stabilizeButton == null)
            {
                return;
            }

            bool visible = stabilize.AnySoldierDown;
            if (stabilizeButton.gameObject.activeSelf != visible)
            {
                stabilizeButton.gameObject.SetActive(visible);
            }

            bool interactable = visible && stabilize.CanStabilize;
            if (stabilizeButton.interactable != interactable)
            {
                stabilizeButton.interactable = interactable;
            }
        }

        private void OnButtonClicked()
        {
            stabilize.TryStabilize();

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
