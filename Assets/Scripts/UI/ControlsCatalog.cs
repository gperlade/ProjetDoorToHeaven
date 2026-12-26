using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DoorToHeaven.Core;
using UnityEngine.InputSystem;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Noms des touches affichés au joueur (étapes 44 et 62). Ils sont lus dans les actions du projet, avec les choix du joueur : aucun texte
    /// du jeu n'écrit une touche en dur. Une lettre suit la disposition du clavier branché (ZQSD ou WASD).
    /// </summary>
    public static class ControlsCatalog
    {
        /// <summary>Touche citée dans un texte : « {Tactical/Reload} ».</summary>
        private static readonly Regex KeyPattern = new Regex(@"\{([A-Za-z]+/[A-Za-z0-9]+)\}");

        private static readonly Dictionary<string, string> frenchNames = new Dictionary<string, string>
        {
            { "<Mouse>/leftButton", "Clic gauche" }, { "<Mouse>/rightButton", "Clic droit" }, { "<Mouse>/middleButton", "Clic molette" },
            { "<Mouse>/scroll/y", "Molette" }, { "<Keyboard>/enter", "Entrée" }, { "<Keyboard>/escape", "Échap" }, { "<Keyboard>/tab", "Tab" },
            { "<Keyboard>/pageUp", "Page haut" }, { "<Keyboard>/pageDown", "Page bas" }, { "<Keyboard>/space", "Espace" },
            { "<Keyboard>/leftShift", "Maj gauche" }, { "<Keyboard>/rightShift", "Maj droite" }, { "<Keyboard>/leftCtrl", "Ctrl gauche" },
            { "<Keyboard>/rightCtrl", "Ctrl droit" }, { "<Keyboard>/leftAlt", "Alt gauche" }, { "<Keyboard>/rightAlt", "Alt Gr" },
            { "<Keyboard>/backspace", "Retour arrière" }, { "<Keyboard>/delete", "Suppr" }, { "<Keyboard>/insert", "Inser" },
            { "<Keyboard>/home", "Début" }, { "<Keyboard>/end", "Fin" }, { "<Keyboard>/capsLock", "Verr. maj" },
            { "<Keyboard>/numLock", "Verr. num" }, { "<Keyboard>/scrollLock", "Arrêt défil" }, { "<Keyboard>/pause", "Pause" },
            { "<Keyboard>/upArrow", "Flèche haut" }, { "<Keyboard>/downArrow", "Flèche bas" }, { "<Keyboard>/leftArrow", "Flèche gauche" },
            { "<Keyboard>/rightArrow", "Flèche droite" }, { "<Keyboard>/numpadPlus", "+ du pavé" }, { "<Keyboard>/numpadMinus", "− du pavé" },
            { "<Keyboard>/numpadMultiply", "× du pavé" }, { "<Keyboard>/numpadDivide", "/ du pavé" }, { "<Keyboard>/numpadPeriod", ". du pavé" }
        };

        /// <summary>Touche d'une action (« Tactical/Reload »), choix du joueur compris.</summary>
        public static string GetKeys(string mapAndAction) => GetKeys(mapAndAction, InputSystem.actions);

        /// <summary>Touches d'une action donnée par « Carte/Action » (ex. « Z Q S D », « 4 ») ; « ? » si elle n'existe pas.</summary>
        public static string GetKeys(string mapAndAction, InputActionAsset actions)
        {
            InputAction found = actions != null ? actions.FindAction(mapAndAction) : null;
            return found != null ? Describe(found, null) : "?";
        }

        /// <summary>Touche affichée en face d'une commande de l'onglet COMMANDES.</summary>
        public static string GetKeys(KeyCommand command, InputActionAsset actions)
        {
            if (command.FixedKeys != null)
            {
                return command.FixedKeys;
            }
            InputAction found = actions != null ? actions.FindAction(command.Actions[0]) : null;
            return found != null ? Describe(found, command.Part) : "?";
        }

        /// <summary>Remplace les touches citées entre accolades : « ABRI ({Tactical/HunkerDown}) » donne « ABRI (3) ».</summary>
        public static string Format(string text, bool bold = false) => Format(text, InputSystem.actions, bold);

        public static string Format(string text, InputActionAsset actions, bool bold)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : KeyPattern.Replace(text, match =>
            {
                string keys = GetKeys(match.Groups[1].Value, actions);
                return bold ? "<b>" + keys + "</b>" : keys;
            });
        }

        private static string Describe(InputAction action, string part)
        {
            var keys = new List<string>();
            foreach (InputBinding binding in action.bindings)
            {
                string path = binding.effectivePath;
                if (!binding.isComposite && !string.IsNullOrEmpty(path) && !KeyBindings.IsNumpadBinding(binding) // pavé : mêmes chiffres
                    && (part == null || binding.name == part))
                {
                    keys.Add(DescribeKey(path));
                }
            }
            if (action.name == "Move" && keys.Count == 4)
            {
                (keys[1], keys[2]) = (keys[2], keys[1]); // haut, bas, gauche, droite dans le fichier ; l'ordre habituel est ZQSD
            }
            var text = new StringBuilder();
            foreach (string key in keys)
            {
                text.Append(text.Length > 0 ? " " : string.Empty).Append(key);
            }
            return text.ToString();
        }

        /// <summary>Nom affiché d'une touche ; une lettre ou un signe suit la disposition du clavier branché.</summary>
        internal static string DescribeKey(string path)
        {
            if (frenchNames.TryGetValue(path, out string french))
            {
                return french;
            }
            string key = path.Substring(path.LastIndexOf('/') + 1);
            bool isNumber = key.Length == 1 && char.IsDigit(key[0]); // clavier français : « 1 » plutôt que « & »
            if (!isNumber && Keyboard.current != null && Keyboard.current.TryGetChildControl(key) is InputControl control
                && !string.IsNullOrWhiteSpace(control.displayName))
            {
                return control.displayName.ToUpperInvariant();
            }
            return key.ToUpperInvariant();
        }
    }
}
