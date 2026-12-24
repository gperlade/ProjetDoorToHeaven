using DoorToHeaven.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Bouton "CORPS À CORPS (9)" (étape 38), placé sur le Canvas "TacticalHud", dans la ligne d'actions en bas au centre.
    /// Il n'apparaît que lorsqu'un ennemi est au contact du soldat sélectionné, et il est grisé si le soldat ne peut pas
    /// frapper (plus de point, pas son tour…).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MeleeHud : MonoBehaviour
    {
        [Tooltip("Action « Corps à corps ». Si vide, celle de la scène est recherchée.")]
        [SerializeField] private MeleeController melee;
        [SerializeField] private Button meleeButton;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(MeleeController controller, Button button)
        {
            melee = controller;
            meleeButton = button;
        }

        private void Awake()
        {
            if (melee == null)
            {
                melee = FindAnyObjectByType<MeleeController>();
            }
            if (melee == null)
            {
                Debug.LogError("[MeleeHud] Aucun MeleeController trouvé : le bouton Corps à corps est désactivé.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            meleeButton?.onClick.AddListener(OnButtonClicked);
        }

        private void OnDisable()
        {
            meleeButton?.onClick.RemoveListener(OnButtonClicked);
        }

        private void Update()
        {
            if (meleeButton == null)
            {
                return;
            }

            bool visible = melee.HasTargetInReach;
            if (meleeButton.gameObject.activeSelf != visible)
            {
                meleeButton.gameObject.SetActive(visible);
            }

            bool interactable = visible && melee.CanStrike;
            if (meleeButton.interactable != interactable)
            {
                meleeButton.interactable = interactable;
            }
        }

        private void OnButtonClicked()
        {
            melee.TryStrike();

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
