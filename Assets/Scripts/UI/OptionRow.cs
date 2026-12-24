using System;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>Ligne du menu des options : texte et aide à gauche, « ◄ valeur ► » à droite. Copiée d'un modèle par OptionsPanel.</summary>
    [DisallowMultipleComponent]
    public sealed class OptionRow : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private Text help;
        [SerializeField] private Text value;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;

        /// <summary>Réglage affiché.</summary>
        public OptionEntry Entry { get; private set; }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Text labelText, Text helpText, Text valueText, Button previous, Button next)
        {
            label = labelText;
            help = helpText;
            value = valueText;
            previousButton = previous;
            nextButton = next;
        }

        public void Bind(OptionEntry entry, Action<OptionRow, int> onStep)
        {
            Entry = entry;
            label.text = entry.Label;
            help.text = entry.Help;
            previousButton.onClick.AddListener(() => onStep(this, -1));
            nextButton.onClick.AddListener(() => onStep(this, 1));
        }

        public void Refresh(GameOptions options)
        {
            value.text = Entry.Format(options);
        }
    }
}
