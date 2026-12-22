using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Une ligne des listes de la fenêtre PERSONNEL : un texte et jusqu'à deux boutons
    /// (soldat : RENOMMER et RENVOYER ; candidat : RECRUTER). Sert de modèle, copié pour chaque ligne.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PersonnelRow : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private Button primaryButton;
        [SerializeField] private Button secondaryButton;

        public Text Label => label;
        public Button PrimaryButton => primaryButton;
        public Button SecondaryButton => secondaryButton;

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
        public void Configure(Text text, Button primary, Button secondary)
        {
            label = text;
            primaryButton = primary;
            secondaryButton = secondary;
        }
    }
}
