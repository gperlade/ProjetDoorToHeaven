using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Une ligne des listes de la fenêtre PERSONNEL : un texte et jusqu'à quatre boutons
    /// (soldat : PROMOTION, FICHE, RENOMMER et RENVOYER ; candidat : RECRUTER). Sert de modèle, copié pour chaque ligne.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PersonnelRow : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private Button primaryButton;
        [SerializeField] private Button secondaryButton;
        [Tooltip("Troisième bouton, à gauche des deux autres (facultatif : PROMOTION, étape 34).")]
        [SerializeField] private Button tertiaryButton;
        [Tooltip("Quatrième bouton (facultatif : FICHE, étape 37).")]
        [SerializeField] private Button fourthButton;

        public Text Label => label;
        public Button PrimaryButton => primaryButton;
        public Button SecondaryButton => secondaryButton;
        public Button TertiaryButton => tertiaryButton;
        public Button FourthButton => fourthButton;

        /// <summary>Change le texte des boutons (null : texte inchangé).</summary>
        public void SetButtonTexts(string primary, string secondary)
        {
            SetButtonText(primaryButton, primary);
            SetButtonText(secondaryButton, secondary);
        }

        private static void SetButtonText(Button button, string text)
        {
            if (button == null || text == null)
            {
                return;
            }
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.text = text;
            }
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Text text, Button primary, Button secondary, Button tertiary = null, Button fourth = null)
        {
            tertiaryButton = tertiary;
            fourthButton = fourth;
            label = text;
            primaryButton = primary;
            secondaryButton = secondary;
        }
    }
}
