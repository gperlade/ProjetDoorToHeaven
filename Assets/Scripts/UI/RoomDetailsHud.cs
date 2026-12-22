using DoorToHeaven.BaseManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>Fiche de la salle sélectionnée dans la base (nom, rôle, taille, capacité, énergie), cachée sans sélection.</summary>
    [DisallowMultipleComponent]
    public sealed class RoomDetailsHud : MonoBehaviour
    {
        [SerializeField] private BaseRoomSelection selection;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailsLabel;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(BaseRoomSelection roomSelection, GameObject panelRoot, Text title, Text details)
        {
            selection = roomSelection;
            panel = panelRoot;
            titleLabel = title;
            detailsLabel = details;
        }

        private void Awake()
        {
            panel?.SetActive(false);
        }

        private void OnEnable()
        {
            if (selection != null)
            {
                selection.SelectionChanged += OnSelectionChanged;
            }
        }

        private void OnDisable()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= OnSelectionChanged;
            }
        }

        private void OnSelectionChanged(BaseRoomView room)
        {
            bool show = room != null && room.Data != null;
            panel?.SetActive(show);
            if (!show)
            {
                return;
            }
            if (titleLabel != null)
            {
                titleLabel.text = room.Data.DisplayName.ToUpperInvariant();
            }
            if (detailsLabel != null)
            {
                detailsLabel.text = BaseRules.FormatRoomDetails(room.Data, room.Room);
            }
        }
    }
}
