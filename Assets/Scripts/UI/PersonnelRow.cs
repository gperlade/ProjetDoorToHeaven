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

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Text text, Button primary, Button secondary)
        {
            label = text;
            primaryButton = primary;
            secondaryButton = secondary;
        }
    }
}
