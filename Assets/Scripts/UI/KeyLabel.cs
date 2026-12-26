using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Texte fixe d'un écran qui cite une touche (étape 62) : « ABRI ({Tactical/HunkerDown}) » s'affiche « ABRI (3) », et suit la touche
    /// choisie par le joueur dans les options.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Text))]
    public sealed class KeyLabel : MonoBehaviour
    {
        [Tooltip("Texte affiché ; les touches s'écrivent {Carte/Action}, avec les noms d'InputSystem_Actions.")]
        [SerializeField, TextArea] private string format;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(string text)
        {
            format = text;
            Refresh();
        }

        private void OnEnable()
        {
            KeyBindings.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            KeyBindings.Changed -= Refresh;
        }

        private void Refresh()
        {
            GetComponent<Text>().text = ControlsCatalog.Format(format);
        }
    }
}
