using System;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>Ligne de l'onglet COMMANDES : nom de la commande, et sa touche sur un bouton (grisé si elle ne se change pas).</summary>
    [DisallowMultipleComponent]
    public sealed class ControlRow : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private Button keyButton;
        [SerializeField] private Text keyText;
        [SerializeField] private Color keyColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        [SerializeField] private Color listeningColor = new Color(0.62f, 0.46f, 0.12f, 1f);

        /// <summary>Commande affichée.</summary>
        public KeyCommand Command { get; private set; }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Text labelText, Button button, Text buttonText)
        {
            label = labelText;
            keyButton = button;
            keyText = buttonText;
        }

        public void Bind(KeyCommand command, Action<ControlRow> onClick)
        {
            Command = command;
            label.text = command.Label;
            keyButton.interactable = command.CanChange;
            keyButton.onClick.AddListener(() => onClick(this));
        }

        public void Show(string keys, bool listening)
        {
            keyText.text = listening ? "…" : string.IsNullOrEmpty(keys) ? "—" : keys;
            keyButton.targetGraphic.color = listening ? listeningColor : keyColor;
        }
    }
}
