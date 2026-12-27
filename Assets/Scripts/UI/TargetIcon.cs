using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Icône d'une cible dans la rangée du ciblage rapide (TargetIconsHud) : lettre du garde dans un carré cliquable,
    /// chance de toucher écrite en dessous, contour lumineux quand c'est la cible choisie.
    /// Placée sur le modèle d'icône créé par l'outil de construction de scène.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TargetIcon : MonoBehaviour
    {
        [Tooltip("Carré cliquable de l'icône.")]
        [SerializeField] private Button button;
        [SerializeField] private Text letterLabel;
        [Tooltip("Chance de toucher, sous l'icône.")]
        [SerializeField] private Text hitChanceLabel;
        [Tooltip("Contour lumineux de la cible choisie.")]
        [SerializeField] private Outline selectedOutline;

        private CanvasGroup group;

        public Button Button => button;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Button iconButton, Text letter, Text hitChance, Outline outline)
        {
            button = iconButton;
            letterLabel = letter;
            hitChanceLabel = hitChance;
            selectedOutline = outline;
        }

        /// <summary>Lettre du garde et chance de toucher ; chance vide ou null : rien sous l'icône.</summary>
        public void SetContent(string letter, string hitChance)
        {
            if (letterLabel != null)
            {
                letterLabel.text = letter;
            }
            if (hitChanceLabel != null)
            {
                // Sans taux de succès (tir de suppression), la ligne sous l'icône est cachée.
                bool hasHitChance = !string.IsNullOrEmpty(hitChance);
                hitChanceLabel.text = hasHitChance ? hitChance : string.Empty;
                if (hitChanceLabel.enabled != hasHitChance)
                {
                    hitChanceLabel.enabled = hasHitChance;
                }
            }
        }

        /// <summary>Icône estompée : ennemi que le soldat ne peut pas toucher d'où il est (étape 153).</summary>
        internal void SetAlpha(float alpha)
        {
            if (group == null && !TryGetComponent(out group))
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }
            group.alpha = alpha;
        }

        public void SetSelected(bool selected)
        {
            if (selectedOutline != null && selectedOutline.enabled != selected)
            {
                selectedOutline.enabled = selected;
            }
        }
    }
}
