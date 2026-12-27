using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Vignette d'un soldat dans la liste des personnages (SquadListHud) : portrait (ou, sans portrait, l'initiale du nom),
    /// cadre lumineux quand il est sélectionné, voile gris et mention « ÉLIMINÉ » s'il est mort,
    /// ou « À TERRE » et les tours restants pour le secourir (étape 33).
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
        [Tooltip("Insigne de grade, dans le coin de la vignette (étape 34).")]
        [SerializeField] private RankInsignia rankInsignia;

        private const float OverlayTextTop = -42f;

        private Text overlayLabel;
        private string eliminatedText;

        public Button Button => GetComponent<Button>();
        /// <summary>Vrai si le voile est affiché : éliminé, à terre, prisonnier, rentré ou sous l'emprise du Nish'ta.</summary>
        internal bool HasOverlay => eliminatedOverlay != null && eliminatedOverlay.activeSelf;
        internal Font Font => initialLabel != null ? initialLabel.font : null;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Image portrait, Text initial, Outline outline, GameObject eliminated, RankInsignia insignia = null)
        {
            rankInsignia = insignia;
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

        /// <summary>Place l'état du soldat (étape 134) sous le voile, et remonte un peu l'initiale pour lui laisser le bas de la vignette.</summary>
        internal void PlaceUnderOverlay(RectTransform status)
        {
            if (eliminatedOverlay != null)
            {
                status.SetSiblingIndex(eliminatedOverlay.transform.GetSiblingIndex());
                foreach (Text label in eliminatedOverlay.GetComponentsInChildren<Text>(true))
                {
                    label.rectTransform.offsetMax = new Vector2(0f, OverlayTextTop); // sous l'initiale : on voit encore de qui il s'agit
                }
            }
            if (initialLabel != null)
            {
                initialLabel.rectTransform.anchoredPosition += new Vector2(0f, 10f);
                initialLabel.fontSize = 40;
            }
        }

        /// <summary>Insigne du grade (0 : pas d'insigne).</summary>
        public void SetRank(int rank, bool jaffa)
        {
            if (rankInsignia != null)
            {
                rankInsignia.SetRank(rank, jaffa);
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
            SetOverlayText(eliminatedText);
            if (eliminatedOverlay != null && eliminatedOverlay.activeSelf != eliminated)
            {
                eliminatedOverlay.SetActive(eliminated);
            }
            Button.interactable = !eliminated;
        }

        /// <summary>Soldat à terre : voile et « À TERRE », avec les tours restants pour le secourir (0 : hors compte à rebours).</summary>
        public void SetDowned(int turnsLeft)
        {
            if (eliminatedOverlay != null && !eliminatedOverlay.activeSelf)
            {
                eliminatedOverlay.SetActive(true);
            }
            SetOverlayText(FormatDowned(turnsLeft));
            Button.interactable = false;
        }

        /// <summary>Soldat absent du combat (étape 40d) : voile et mention, « PRISONNIER » ou « RENTRÉ ».</summary>
        public void SetStatus(string status)
        {
            if (eliminatedOverlay != null && !eliminatedOverlay.activeSelf)
            {
                eliminatedOverlay.SetActive(true);
            }
            SetOverlayText(status);
            Button.interactable = false;
        }

        /// <summary>« À TERRE\n3 tours » (« À TERRE » seul hors compte à rebours).</summary>
        public static string FormatDowned(int turnsLeft)
        {
            return turnsLeft > 0 ? $"À TERRE\n{turnsLeft} tour{(turnsLeft > 1 ? "s" : string.Empty)}" : "À TERRE";
        }

        private void SetOverlayText(string text)
        {
            if (eliminatedOverlay == null)
            {
                return;
            }
            if (overlayLabel == null)
            {
                overlayLabel = eliminatedOverlay.GetComponentInChildren<Text>(true);
                eliminatedText = overlayLabel != null ? overlayLabel.text : string.Empty;
                text ??= eliminatedText;
            }
            if (overlayLabel != null && text != null)
            {
                overlayLabel.text = text;
            }
        }
    }
}
