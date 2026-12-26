using System.Collections.Generic;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Onglet COMMANDES des options (étapes 44 et 62) : toutes les commandes et leurs touches. Un clic sur une touche attend la nouvelle ;
    /// Échap renonce. Si la touche servait ailleurs, les deux commandes échangent leurs touches (règles dans KeyBindings).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ControlsPage : MonoBehaviour
    {
        internal const string DefaultMessage = "Cliquez sur une touche pour la changer.\n<size=18>Le pavé numérique double les chiffres et Entrée.</size>";

        [Tooltip("Colonnes remplies l'une après l'autre.")]
        [SerializeField] private RectTransform[] columns = new RectTransform[0];
        [Tooltip("Modèle d'une ligne (désactivé), copié pour chaque commande.")]
        [SerializeField] private ControlRow rowTemplate;
        [SerializeField] private Text messageLabel;

        private readonly List<ControlRow> rows = new List<ControlRow>();
        private ControlRow listening;

        /// <summary>Vrai pendant l'attente d'une touche : le clavier ne sert alors à rien d'autre.</summary>
        public bool IsListening => listening != null;

        /// <summary>Lignes affichées (pour les tests).</summary>
        internal IReadOnlyList<ControlRow> Rows => rows;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(RectTransform[] rowColumns, ControlRow template, Text message)
        {
            columns = rowColumns;
            rowTemplate = template;
            messageLabel = message;
        }

        private void OnEnable()
        {
            CreateRows();
            listening = null;
            Refresh(DefaultMessage);
        }

        private void OnDisable()
        {
            listening = null;
        }

        private void Update()
        {
            if (listening == null || Keyboard.current == null)
            {
                return;
            }
            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume();
                listening = null;
                Refresh(DefaultMessage);
                return;
            }
            string pressed = KeyBindings.GetPressedKey(Keyboard.current);
            if (pressed != null)
            {
                Assign(pressed);
            }
        }

        /// <summary>Remet les touches de départ (bouton VALEURS DE DÉPART de cet onglet).</summary>
        public void ResetKeys()
        {
            listening = null;
            GameOptionsStore.ResetKeys();
            Refresh("Touches de départ remises.");
        }

        internal void Listen(ControlRow row)
        {
            listening = listening == row ? null : row;
            Refresh(listening == null ? DefaultMessage : $"Appuyez sur la nouvelle touche : <b>{row.Command.Label}</b>.\n<size=18>Échap : garder la touche actuelle.</size>");
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null); // sinon Entrée cliquerait à nouveau sur le bouton
            }
        }

        /// <summary>Donne la touche à la commande en attente. Une touche refusée laisse l'attente en cours.</summary>
        internal void Assign(string path)
        {
            if (listening == null)
            {
                return;
            }
            KeyCommand command = listening.Command;
            RebindResult result = KeyBindings.Rebind(command, path, GameOptionsStore.Current, InputSystem.actions, out KeyCommand swapped);
            if (result != RebindResult.Reserved)
            {
                listening = null;
            }
            Refresh(FormatResult(result, command, swapped, ControlsCatalog.DescribeKey(path)));
        }

        /// <summary>Message affiché après un choix (interne : lu par les tests).</summary>
        internal static string FormatResult(RebindResult result, KeyCommand command, KeyCommand swapped, string key)
        {
            switch (result)
            {
                case RebindResult.Changed:
                    return $"{command.Label} : <b>{key}</b>.";
                case RebindResult.Swapped:
                    return $"{command.Label} : <b>{key}</b>.\n<size=18>Échange : « {swapped.Label} » prend l'ancienne touche "
                        + $"<b>{ControlsCatalog.GetKeys(swapped, InputSystem.actions)}</b>.</size>";
                case RebindResult.Reserved:
                    return $"La touche <b>{key}</b> est réservée. Choisissez-en une autre.\n<size=18>Échap : garder la touche actuelle.</size>";
                default:
                    return DefaultMessage;
            }
        }

        private void CreateRows()
        {
            if (rows.Count > 0 || rowTemplate == null || columns.Length == 0)
            {
                return;
            }
            IReadOnlyList<KeyCommand> commands = KeyBindings.Commands;
            int perColumn = Mathf.CeilToInt(commands.Count / (float)columns.Length);
            for (int i = 0; i < commands.Count; i++)
            {
                ControlRow row = Instantiate(rowTemplate, columns[i / perColumn]);
                row.name = "Control_" + commands[i].Id.Replace('/', '_');
                row.gameObject.SetActive(true);
                row.Bind(commands[i], Listen);
                rows.Add(row);
            }
        }

        private void Refresh(string message)
        {
            foreach (ControlRow row in rows)
            {
                row.Show(ControlsCatalog.GetKeys(row.Command, InputSystem.actions), row == listening);
            }
            if (messageLabel != null)
            {
                messageLabel.text = message;
            }
        }
    }
}
