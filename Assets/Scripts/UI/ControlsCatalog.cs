using System.Collections.Generic;
using System.Text;
using UnityEngine.InputSystem;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Liste des commandes affichée dans le menu des options (étape 44). Les touches sont lues dans les actions du projet
    /// (InputSystem_Actions) : la liste suit toujours les vraies touches, avec les lettres du clavier branché (ZQSD ou WASD).
    /// </summary>
    public static class ControlsCatalog
    {
        private static readonly Dictionary<string, string> frenchNames = new Dictionary<string, string>
        {
            { "<Mouse>/leftButton", "Clic gauche" }, { "<Mouse>/rightButton", "Clic droit" }, { "<Mouse>/middleButton", "Clic molette" },
            { "<Mouse>/scroll/y", "Molette" }, { "<Keyboard>/enter", "Entrée" }, { "<Keyboard>/escape", "Échap" }, { "<Keyboard>/tab", "Tab" },
            { "<Keyboard>/pageUp", "Page haut" }, { "<Keyboard>/pageDown", "Page bas" }, { "<Keyboard>/f1", "F1" }
        };

        /// <summary>Texte, puis carte et action du projet ; sans carte, la touche est donnée directement.</summary>
        private static readonly (string label, string map, string action)[] entries =
        {
            ("Déplacer la caméra", "Camera", "Move"),
            ("Faire glisser la caméra", "Camera", "Pan"),
            ("Zoomer", "Camera", "Zoom"),
            ("Tourner à gauche", "Camera", "RotateLeft"),
            ("Tourner à droite", "Camera", "RotateRight"),
            ("Étage au-dessus, en dessous", "Camera", "FloorUp+FloorDown"),
            ("Choisir un soldat", "Tactical", "Select"),
            ("Soldat suivant", "Tactical", "NextUnit"),
            ("Se déplacer", "Tactical", "MoveOrder"),
            ("Montrer les intérieurs", null, "Alt gauche"),
            ("Fiche du personnage", "Tactical", "UnitDetails"),
            ("Menu pause, annuler", "Tactical", "Cancel"),
            ("Viser, tirer", "Tactical", "AimMode"),
            ("Cible suivante", "Tactical", "NextTarget"),
            ("Vigilance", "Tactical", "Overwatch"),
            ("Se mettre à l'abri", "Tactical", "HunkerDown"),
            ("Recharger", "Tactical", "Reload"),
            ("Grenade", "Tactical", "Grenade"),
            ("Compétence, 2e compétence", "Tactical", "Skill+Skill2"),
            ("Stabiliser", "Tactical", "Stabilize"),
            ("Corps à corps", "Tactical", "Melee"),
            ("Interagir", "Tactical", "Interact"),
            ("Confirmer, fin de tour", "Tactical", "EndTurn"),
            ("Sauvegarde, chargement rapides", null, "F5, F9")
        };

        /// <summary>Nombre de commandes affichées.</summary>
        public static int Count => entries.Length;

        public static string GetLabel(int index) => entries[index].label;

        /// <summary>Touches d'une commande : « Z Q S D », « Clic gauche », « 1 » ; « ? » si l'action n'existe plus.</summary>
        public static string GetKeys(int index, InputActionAsset actions)
        {
            (string _, string map, string action) = entries[index];
            if (map == null)
            {
                return action;
            }
            var text = new StringBuilder();
            foreach (string name in action.Split('+'))
            {
                InputAction found = actions != null ? actions.FindAction(map + "/" + name) : null;
                if (text.Length > 0)
                {
                    text.Append(", ");
                }
                text.Append(found != null ? Describe(found) : "?");
            }
            return text.ToString();
        }

        /// <summary>Touches d'une action donnée par « Carte/Action » (ex. « Tactical/Reload ») ; « ? » si elle n'existe pas.</summary>
        public static string GetKeys(string mapAndAction, InputActionAsset actions)
        {
            InputAction found = actions != null ? actions.FindAction(mapAndAction) : null;
            return found != null ? Describe(found) : "?";
        }

        private static string Describe(InputAction action)
        {
            var text = new StringBuilder();
            foreach (InputBinding binding in action.bindings)
            {
                string path = binding.effectivePath;
                if (binding.isComposite || string.IsNullOrEmpty(path) || path.Contains("/numpad"))
                {
                    continue; // pavé numérique : mêmes chiffres, pas répétés
                }
                if (text.Length > 0)
                {
                    text.Append(' ');
                }
                text.Append(DescribeKey(path));
            }
            return ReorderMoveKeys(action, text.ToString());
        }

        /// <summary>Haut, bas, gauche, droite dans le fichier ; l'ordre habituel est haut, gauche, bas, droite (ZQSD).</summary>
        private static string ReorderMoveKeys(InputAction action, string keys)
        {
            string[] parts = keys.Split(' ');
            return action.name == "Move" && parts.Length == 4 ? $"{parts[0]} {parts[2]} {parts[1]} {parts[3]}" : keys;
        }

        /// <summary>Nom affiché d'une touche ; une lettre suit la disposition du clavier branché.</summary>
        internal static string DescribeKey(string path)
        {
            if (frenchNames.TryGetValue(path, out string french))
            {
                return french;
            }
            string key = path.Substring(path.LastIndexOf('/') + 1);
            if (key.Length == 1 && char.IsLetter(key[0]) && Keyboard.current != null
                && Keyboard.current.TryGetChildControl(key) is InputControl control && !string.IsNullOrEmpty(control.displayName))
            {
                return control.displayName.ToUpperInvariant();
            }
            return key.ToUpperInvariant();
        }
    }
}
