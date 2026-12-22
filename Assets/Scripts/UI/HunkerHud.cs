using DoorToHeaven.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Bouton "ABRI (3)", placé sur le Canvas "TacticalHud", dans la ligne d'actions en bas au centre (3e).
    /// Il est grisé quand le soldat sélectionné ne peut pas se mettre à l'abri (pas de point, pas de couverture…).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HunkerHud : MonoBehaviour
    {
        [Tooltip("Action « Se mettre à l'abri ». Si vide, celle de la scène est recherchée.")]
        [SerializeField] private HunkerController hunker;
        [SerializeField] private Button hunkerButton;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(HunkerController controller, Button button)
        {
            hunker = controller;
            hunkerButton = button;
        }

        private void Awake()
        {
            if (hunker == null)
            {
                hunker = FindAnyObjectByType<HunkerController>();
            }
            if (hunker == null)
            {
                Debug.LogError("[HunkerHud] Aucun HunkerController trouvé : le bouton Abri est désactivé.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (hunkerButton != null)
            {
                hunkerButton.onClick.AddListener(OnHunkerButtonClicked);
            }
        }

        private void OnDisable()
        {
            if (hunkerButton != null)
            {
                hunkerButton.onClick.RemoveListener(OnHunkerButtonClicked);
            }
        }

        private void Update()
        {
            bool interactable = hunker.CanHunker;
            if (hunkerButton != null && hunkerButton.interactable != interactable)
            {
                hunkerButton.interactable = interactable;
            }
        }

        private void OnHunkerButtonClicked()
        {
            hunker.TryHunker();

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
