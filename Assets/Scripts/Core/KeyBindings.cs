using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Core
{
    /// <summary>Touche choisie par le joueur pour une commande, à la place de celle de départ (étape 62).</summary>
    [Serializable]
    public sealed class KeyOverride
    {
        /// <summary>KeyCommand.Id.</summary>
        public string command;
        /// <summary>Touche au format du projet : « &lt;Keyboard&gt;/g ». C'est une place sur le clavier, pas une lettre.</summary>
        public string path;
    }

    /// <summary>Une commande de l'onglet COMMANDES des options.</summary>
    public sealed class KeyCommand
    {
        public KeyCommand(string label, bool canChange, string part, string fixedKeys, params string[] actions)
        {
            Label = label;
            CanChange = canChange;
            Part = part;
            FixedKeys = fixedKeys;
            Actions = actions;
            Id = actions.Length == 0 ? label : part == null ? actions[0] : actions[0] + "." + part;
        }

        /// <summary>« Tactical/Reload », ou « Camera/Move.up » pour un des quatre sens de la caméra. Écrit dans les préférences.</summary>
        public string Id { get; }
        public string Label { get; }
        /// <summary>Actions du projet déclenchées par cette touche (« Carte/Action »).</summary>
        public IReadOnlyList<string> Actions { get; }
        /// <summary>Sens d'un déplacement (« up », « down », « left », « right ») ; null pour une action simple.</summary>
        public string Part { get; }
        /// <summary>Texte des touches gérées hors des actions du projet (Alt, F5…) ; null sinon.</summary>
        public string FixedKeys { get; }
        /// <summary>Faux pour la souris et les touches fixes.</summary>
        public bool CanChange { get; }
    }

    public enum RebindResult
    {
        Changed,
        /// <summary>La touche servait à une autre commande : les deux commandes ont échangé leurs touches.</summary>
        Swapped,
        SameKey,
        /// <summary>Touche fixe du jeu, du pavé numérique ou de Windows : refusée.</summary>
        Reserved
    }

    /// <summary>
    /// Touches choisies par le joueur (étape 62). Le fichier InputSystem_Actions garde toujours les touches de départ : les choix du joueur
    /// sont dans ses préférences (GameOptions.keys) et posés par-dessus au lancement du jeu. Une touche ne sert jamais à deux commandes :
    /// prendre une touche occupée échange les deux.
    /// Le pavé numérique double les chiffres et Entrée : il suit la commande placée sur la touche principale.
    /// </summary>
    public static class KeyBindings
    {
        private const string KeyboardPrefix = "<Keyboard>/";
        private const string NumpadMark = "/numpad";

        /// <summary>Ordre d'affichage : première colonne puis seconde.</summary>
        private static readonly KeyCommand[] commands =
        {
            Key("Caméra : avancer", "up", "Camera/Move"),
            Key("Caméra : reculer", "down", "Camera/Move"),
            Key("Caméra : à gauche", "left", "Camera/Move"),
            Key("Caméra : à droite", "right", "Camera/Move"),
            Key("Tourner à gauche", null, "Camera/RotateLeft"),
            Key("Tourner à droite", null, "Camera/RotateRight"),
            Key("Étage au-dessus", null, "Camera/FloorUp"),
            Key("Étage en dessous", null, "Camera/FloorDown"),
            Key("Soldat suivant", null, "Tactical/NextUnit"),
            Key("Fiche du personnage", null, "Tactical/UnitDetails"),
            Key("Journal du combat", null, "Tactical/CombatLog"),
            Key("Confirmer, fin de tour", null, "Tactical/EndTurn", "Tactical/Confirm"),
            Fixed("Choisir un soldat", "Tactical/Select"),
            Fixed("Se déplacer", "Tactical/MoveOrder"),
            Key("Point de passage (avec clic droit)", null, "Tactical/Waypoint"),
            Key("Déplacement de groupe", null, "Tactical/GroupMove"),
            Fixed("Faire glisser la caméra", "Camera/Pan"),
            Fixed("Zoomer", "Camera/Zoom"),
            Key("Viser, tirer", null, "Tactical/AimMode"),
            Key("Cible suivante", null, "Tactical/NextTarget"),
            Key("Vigilance", null, "Tactical/Overwatch"),
            Key("Vigilance pour tous", null, "Tactical/WatchAll"),
            Key("Se mettre à l'abri", null, "Tactical/HunkerDown"),
            Key("Recharger", null, "Tactical/Reload"),
            Key("Changer d'arme", null, "Tactical/SwapWeapon"),
            Key("Grenade", null, "Tactical/Grenade"),
            Key("Appui d'un F-302", null, "Tactical/AirSupport"),
            Key("Compétence de la classe", null, "Tactical/Skill"),
            Key("Compétence de spécialisation", null, "Tactical/Skill2"),
            Key("Pouvoir des Anciens", null, "Tactical/Ancient"),
            Key("Stabiliser", null, "Tactical/Stabilize"),
            Key("Corps à corps", null, "Tactical/Melee"),
            Key("Interagir", null, "Tactical/Interact"),
            Fixed("Menu pause, annuler", "Tactical/Cancel"),
            new KeyCommand("Toit ou intérieur, tous les feuillages", false, null, "Alt gauche"),
            new KeyCommand("Sauvegarde, chargement rapides", false, null, "F5, F9")
        };

        /// <summary>Touches que le jeu lit directement, ou que Windows utilise.</summary>
        private static readonly HashSet<string> reservedKeys = new HashSet<string>
        {
            "escape", "f5", "f9", "leftAlt", "leftMeta", "rightMeta", "contextMenu", "printScreen", "anyKey", "IMESelected"
        };

        /// <summary>Prévient les textes qui citent une touche.</summary>
        public static event Action Changed;

        public static IReadOnlyList<KeyCommand> Commands => commands;

        private static KeyCommand Key(string label, string part, params string[] actions) => new KeyCommand(label, true, part, null, actions);

        private static KeyCommand Fixed(string label, string action) => new KeyCommand(label, false, null, null, action);

        public static KeyCommand Find(string id) => Array.Find(commands, command => command.Id == id);

        /// <summary>Pose les touches du joueur sur les actions du projet ; une commande jamais changée retrouve sa touche de départ.</summary>
        public static void Apply(GameOptions options, InputActionAsset actions)
        {
            if (options == null || actions == null)
            {
                return;
            }
            foreach (KeyCommand command in commands)
            {
                if (!command.CanChange)
                {
                    continue;
                }
                string path = GetPath(command, options, actions);
                foreach (string name in command.Actions)
                {
                    SetPath(actions.FindAction(name), command.Part, path);
                }
            }
            Changed?.Invoke();
        }

        /// <summary>Touche d'une commande : celle du joueur, sinon celle de départ.</summary>
        public static string GetPath(KeyCommand command, GameOptions options, InputActionAsset actions)
        {
            KeyOverride chosen = options.keys.Find(key => key.command == command.Id);
            return chosen != null ? chosen.path : GetDefaultPath(command, actions);
        }

        /// <summary>
        /// Donne une touche à une commande et applique le changement. Si une autre commande utilisait cette touche, elle reçoit l'ancienne
        /// (« swapped »).
        /// </summary>
        public static RebindResult Rebind(KeyCommand command, string path, GameOptions options, InputActionAsset actions, out KeyCommand swapped)
        {
            swapped = null;
            if (command == null || !command.CanChange || IsReserved(path))
            {
                return RebindResult.Reserved;
            }
            string previous = GetPath(command, options, actions);
            if (previous == path)
            {
                return RebindResult.SameKey;
            }
            swapped = Array.Find(commands, other => other != command && other.CanChange && GetPath(other, options, actions) == path);
            Store(command, path, options, actions);
            if (swapped != null)
            {
                Store(swapped, previous, options, actions);
            }
            Apply(options, actions);
            return swapped != null ? RebindResult.Swapped : RebindResult.Changed;
        }

        public static bool IsReserved(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith(KeyboardPrefix, StringComparison.Ordinal))
            {
                return true;
            }
            string key = path.Substring(KeyboardPrefix.Length);
            return reservedKeys.Contains(key) || IsNumpadTwin(key);
        }

        /// <summary>Touche enfoncée pendant cette image, au format du projet ; null si aucune.</summary>
        public static string GetPressedKey(Keyboard keyboard)
        {
            if (keyboard == null)
            {
                return null;
            }
            foreach (var key in keyboard.allKeys)
            {
                if (key != null && key.wasPressedThisFrame)
                {
                    return KeyboardPrefix + key.name;
                }
            }
            return null;
        }

        /// <summary>Retire les choix illisibles, en double ou devenus inutiles (fichier modifié à la main, commande disparue).</summary>
        internal static void Sanitize(List<KeyOverride> keys)
        {
            var seenCommands = new HashSet<string>();
            var seenPaths = new HashSet<string>();
            keys.RemoveAll(key => key == null || IsReserved(key.path) || Find(key.command)?.CanChange != true
                || !seenCommands.Add(key.command) || !seenPaths.Add(key.path));
        }

        /// <summary>Vrai pour une liaison du fichier placée sur le pavé numérique : elle double la touche principale.</summary>
        internal static bool IsNumpadBinding(InputBinding binding) => binding.path != null && binding.path.Contains(NumpadMark);

        private static void Store(KeyCommand command, string path, GameOptions options, InputActionAsset actions)
        {
            options.keys.RemoveAll(key => key.command == command.Id);
            if (path != GetDefaultPath(command, actions))
            {
                options.keys.Add(new KeyOverride { command = command.Id, path = path });
            }
        }

        private static string GetDefaultPath(KeyCommand command, InputActionAsset actions)
        {
            InputAction action = command.Actions.Count > 0 ? actions.FindAction(command.Actions[0]) : null;
            if (action != null)
            {
                foreach (InputBinding binding in action.bindings)
                {
                    if (IsBindingOf(binding, command.Part) && !IsNumpadBinding(binding))
                    {
                        return binding.path;
                    }
                }
            }
            return string.Empty;
        }

        private static void SetPath(InputAction action, string part, string path)
        {
            if (action == null)
            {
                return;
            }
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (!IsBindingOf(binding, part))
                {
                    continue;
                }
                string wanted = IsNumpadBinding(binding) ? GetNumpadTwin(path) : path;
                if (wanted == binding.effectivePath)
                {
                    continue;
                }
                if (wanted == binding.path)
                {
                    action.RemoveBindingOverride(i);
                }
                else
                {
                    action.ApplyBindingOverride(i, wanted);
                }
            }
        }

        private static bool IsBindingOf(InputBinding binding, string part)
        {
            return !binding.isComposite && (part == null || binding.name == part);
        }

        /// <summary>« 4 » donne le 4 du pavé, Entrée celui du pavé ; une autre touche n'a pas de double (texte vide : liaison coupée).</summary>
        private static string GetNumpadTwin(string path)
        {
            string key = path.StartsWith(KeyboardPrefix, StringComparison.Ordinal) ? path.Substring(KeyboardPrefix.Length) : string.Empty;
            return key == "enter" ? KeyboardPrefix + "numpadEnter"
                : key.Length == 1 && char.IsDigit(key[0]) ? KeyboardPrefix + "numpad" + key
                : string.Empty;
        }

        private static bool IsNumpadTwin(string key)
        {
            return key == "numpadEnter" || (key.Length == 7 && key.StartsWith("numpad", StringComparison.Ordinal) && char.IsDigit(key[6]));
        }
    }
}
