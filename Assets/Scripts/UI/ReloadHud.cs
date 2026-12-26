using DoorToHeaven.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Bouton "RECHARGER (4)", placé sur le Canvas "TacticalHud", dans la ligne d'actions en bas au centre (4e).
    /// Il est grisé quand le soldat sélectionné ne peut pas recharger (chargeur plein, plus de point…),
    /// et caché quand son arme n'a pas besoin de munitions (lance Jaffa).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ReloadHud : MonoBehaviour
    {
        [Tooltip("Action « Recharger ». Si vide, celle de la scène est recherchée.")]
        [SerializeField] private ReloadController reload;
        [SerializeField] private Button reloadButton;

        private const string LabelFormat = "RECHARGER\n<size=16>({Tactical/Reload})</size>";
        private const string FreeLabelFormat = "RECHARGER\n<size=16>({Tactical/Reload}) gratuit</size>";

        private bool shownFree;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(ReloadController controller, Button button)
        {
            reload = controller;
            reloadButton = button;
        }

        private void Awake()
        {
            if (reload == null)
            {
                reload = FindAnyObjectByType<ReloadController>();
            }
            if (reload == null)
            {
                Debug.LogError("[ReloadHud] Aucun ReloadController trouvé : le bouton Recharger est désactivé.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (reloadButton != null)
            {
                reloadButton.onClick.AddListener(OnReloadButtonClicked);
            }
        }

        private void OnDisable()
        {
            if (reloadButton != null)
            {
                reloadButton.onClick.RemoveListener(OnReloadButtonClicked);
            }
        }

        private void Update()
        {
            if (reloadButton == null)
            {
                return;
            }

            bool visible = reload.SelectedWeaponUsesAmmo;
            if (reloadButton.gameObject.activeSelf != visible)
            {
                reloadButton.gameObject.SetActive(visible);
            }

            bool free = reload.SelectedFreeReloads > 0; // étape 100
            if (free != shownFree && reloadButton.GetComponentInChildren<KeyLabel>(true) is KeyLabel label)
            {
                shownFree = free;
                label.Configure(free ? FreeLabelFormat : LabelFormat);
            }

            bool interactable = reload.CanReload;
            if (reloadButton.interactable != interactable)
            {
                reloadButton.interactable = interactable;
            }
        }

        private void OnReloadButtonClicked()
        {
            reload.TryReload();

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
