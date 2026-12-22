using DoorToHeaven.BaseManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre de validation de la base (creuser, démolir) : un texte, VALIDER et ANNULER.
    /// Elle couvre tout l'écran pendant qu'elle est ouverte, pour qu'aucun clic n'atteigne la base derrière.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ConfirmDialogHud : MonoBehaviour
    {
        [SerializeField] private BaseConstructionController construction;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text messageLabel;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(BaseConstructionController constructionController, GameObject panelRoot, Text message, Button confirm, Button cancel)
        {
            construction = constructionController;
            panel = panelRoot;
            messageLabel = message;
            confirmButton = confirm;
            cancelButton = cancel;
        }

        private void Awake()
        {
            panel?.SetActive(false);
        }

        private void OnEnable()
        {
            confirmButton?.onClick.AddListener(OnConfirm);
            cancelButton?.onClick.AddListener(OnCancel);
            if (construction != null)
            {
                construction.ConfirmationRequested += OnRequested;
                construction.ConfirmationClosed += OnClosed;
            }
        }

        private void OnDisable()
        {
            confirmButton?.onClick.RemoveListener(OnConfirm);
            cancelButton?.onClick.RemoveListener(OnCancel);
            if (construction != null)
            {
                construction.ConfirmationRequested -= OnRequested;
                construction.ConfirmationClosed -= OnClosed;
            }
        }

        private void OnRequested(string message)
        {
            if (messageLabel != null)
            {
                messageLabel.text = message;
            }
            panel?.SetActive(true);
        }

        private void OnClosed()
        {
            panel?.SetActive(false);
        }

        private void OnConfirm()
        {
            construction?.Confirm();
        }

        private void OnCancel()
        {
            construction?.CancelConfirmation();
        }
    }
}
