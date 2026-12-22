using DoorToHeaven.BaseManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>Interface de la base : étage regardé (« ÉTAGE 1 / 3 ») et boutons Monter / Descendre.</summary>
    [DisallowMultipleComponent]
    public sealed class BaseFloorHud : MonoBehaviour
    {
        [SerializeField] private BaseFloorController floors;
        [SerializeField] private Text floorLabel;
        [SerializeField] private Button upButton;
        [SerializeField] private Button downButton;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(BaseFloorController floorController, Text label, Button up, Button down)
        {
            floors = floorController;
            floorLabel = label;
            upButton = up;
            downButton = down;
        }

        private void OnEnable()
        {
            if (floors != null)
            {
                floors.FloorChanged += OnFloorChanged;
            }
            upButton?.onClick.AddListener(OnUpClicked);
            downButton?.onClick.AddListener(OnDownClicked);
        }

        private void OnDisable()
        {
            if (floors != null)
            {
                floors.FloorChanged -= OnFloorChanged;
            }
            upButton?.onClick.RemoveListener(OnUpClicked);
            downButton?.onClick.RemoveListener(OnDownClicked);
        }

        private void OnUpClicked()
        {
            floors?.GoUp();
        }

        private void OnDownClicked()
        {
            floors?.GoDown();
        }

        private void OnFloorChanged(int floor)
        {
            if (floorLabel != null)
            {
                floorLabel.text = BaseLayout.FormatFloor(floor, floors.FloorCount);
            }
            if (upButton != null)
            {
                upButton.interactable = floors.CanGoUp;
            }
            if (downButton != null)
            {
                downButton.interactable = floors.CanGoDown;
            }
        }
    }
}
