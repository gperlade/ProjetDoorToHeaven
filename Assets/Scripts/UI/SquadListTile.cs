using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Vignette d'un soldat dans la liste des personnages (SquadListHud) : portrait (ou, sans portrait, l'initiale du nom),
    /// cadre lumineux quand il est sélectionné, voile gris et mention « ÉLIMINÉ » s'il est mort.
    /// Placée sur le modèle de vignette créé par l'outil de construction de scène.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class SquadListTile : MonoBehaviour
    {
        [SerializeField] private Image portraitImage;
        [SerializeField] private Text initialLabel;
        [Tooltip("Contour lumineux du soldat sélectionné.")]
        [SerializeField] private Outline selectedOutline;
        [Tooltip("Voile et mention affichés quand le soldat est éliminé.")]
        [SerializeField] private GameObject eliminatedOverlay;

        public Button Button => GetComponent<Button>();

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Image portrait, Text initial, Outline outline, GameObject eliminated)
        {
            portraitImage = portrait;
            initialLabel = initial;
            selectedOutline = outline;
            eliminatedOverlay = eliminated;
        }

        /// <summary>Portrait s'il existe, sinon l'initiale du nom.</summary>
        public void SetIdentity(Sprite portrait, string unitName)
        {
            bool hasPortrait = portrait != null;
            if (portraitImage != null)
            {
                portraitImage.sprite = portrait;
                portraitImage.enabled = hasPortrait;
            }
            if (initialLabel != null)
            {
                initialLabel.text = SquadListHud.FormatInitial(unitName);
                initialLabel.enabled = !hasPortrait;
            }
        }

        public void SetSelected(bool selected)
        {
            if (selectedOutline != null && selectedOutline.enabled != selected)
            {
                selectedOutline.enabled = selected;
            }
        }

        public void SetEliminated(bool eliminated)
        {
            if (eliminatedOverlay != null && eliminatedOverlay.activeSelf != eliminated)
            {
                eliminatedOverlay.SetActive(eliminated);
            }
            Button.interactable = !eliminated;
        }
    }
}
