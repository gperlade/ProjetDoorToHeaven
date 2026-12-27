using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>Onglets du menu des options, dans l'ordre des boutons.</summary>
    public enum OptionTab
    {
        Game,
        Camera,
        Display,
        Sound,
        Controls,
        Help
    }

    /// <summary>Un réglage du menu : son texte, sa valeur affichée et ce que font les flèches ◄ et ►.</summary>
    public sealed class OptionEntry
    {
        private readonly Func<GameOptions, string> format;
        private readonly Action<GameOptions, int> step;

        public OptionEntry(OptionTab tab, string label, string help, Func<GameOptions, string> format, Action<GameOptions, int> step,
            bool changesWindow = false)
        {
            Tab = tab;
            Label = label;
            Help = help;
            this.format = format;
            this.step = step;
            ChangesWindow = changesWindow;
        }

        public OptionTab Tab { get; }
        public string Label { get; }
        public string Help { get; }
        /// <summary>Vrai si ce réglage change la fenêtre du jeu (plein écran, résolution).</summary>
        public bool ChangesWindow { get; }

        public string Format(GameOptions options) => format(options);

        /// <summary>direction : −1 pour ◄, +1 pour ►.</summary>
        public void Step(GameOptions options, int direction) => step(options, direction < 0 ? -1 : 1);
    }

    /// <summary>
    /// Liste des réglages du menu des options (étape 44). Ajouter un réglage : une variable dans GameOptions, une ligne ici, et sa
    /// lecture dans le système concerné ; la fenêtre (OptionsPanel) l'affiche toute seule.
    /// </summary>
    public static class OptionCatalog
    {
        private static readonly string[] ActionCameraNames = { "Jamais", "Moments forts", "Toujours" };

        public static string GetTabName(OptionTab tab)
        {
            switch (tab)
            {
                case OptionTab.Game: return "JEU";
                case OptionTab.Camera: return "CAMÉRA";
                case OptionTab.Display: return "AFFICHAGE";
                case OptionTab.Sound: return "SON";
                case OptionTab.Controls: return "COMMANDES";
                default: return "AIDE";
            }
        }

        /// <summary>Tous les réglages. resolutions : tailles d'image proposées, de la plus petite à la plus grande.</summary>
        public static List<OptionEntry> Create(IReadOnlyList<Vector2Int> resolutions)
        {
            return new List<OptionEntry>
            {
                new OptionEntry(OptionTab.Game, "Vitesse au début des missions", "Vitesse du combat au lancement ; les boutons ×1, ×2 et ×4 restent libres.",
                    options => "×" + options.combatStartSpeed,
                    (options, direction) => options.combatStartSpeed = Mathf.RoundToInt(StepInList(ToInts(GameSpeedRules.Speeds), options.combatStartSpeed, direction))),
                Toggle(OptionTab.Game, "Soldat suivant automatique", "En combat, quand un soldat n'a plus de point d'action, le suivant est sélectionné.",
                    options => options.autoNextSoldier, (options, value) => options.autoNextSoldier = value),
                Toggle(OptionTab.Game, "Prévenir si un soldat n'a pas joué", "FIN DE TOUR le signale une fois ; un second appui termine le tour.",
                    options => options.warnIdleSoldier, (options, value) => options.warnIdleSoldier = value),
                Toggle(OptionTab.Game, "Fin de tour automatique", "Le tour se termine seul quand plus personne ne peut agir.",
                    options => options.autoEndTurn, (options, value) => options.autoEndTurn = value),
                Toggle(OptionTab.Game, "Répliques des soldats", "En mission, ils commentent ce qui arrive, à côté de leur vignette.",
                    options => options.squadLines, (options, value) => options.squadLines = value),
                Toggle(OptionTab.Game, "Pause : chantier terminé ou recrue arrivée", "Le temps de la base s'arrête pour laisser le temps de réagir.",
                    options => options.pauseOnProjectDone, (options, value) => options.pauseOnProjectDone = value),
                Toggle(OptionTab.Game, "Pause : soldat guéri", "Sinon, un simple message s'affiche.",
                    options => options.pauseOnHealed, (options, value) => options.pauseOnHealed = value),
                Toggle(OptionTab.Game, "Pause : adresse trouvée", "Quand les super-ordinateurs trouvent une nouvelle destination.",
                    options => options.pauseOnAddressFound, (options, value) => options.pauseOnAddressFound = value),
                Toggle(OptionTab.Game, "Composition de la porte", "Montre la porte qui s'ouvre au départ de chaque mission (un clic la passe).",
                    options => options.gateAnimation, (options, value) => options.gateAnimation = value),
                Toggle(OptionTab.Game, "Conseils", "Explique chaque situation la première fois. À relire dans l'onglet AIDE.",
                    options => options.showTips, (options, value) => options.showTips = value),

                new OptionEntry(OptionTab.Camera, "Caméra d'action", "Vue derrière le tireur. Moments forts : coup critique ou cible hors de combat.",
                    options => ActionCameraNames[options.actionCamera],
                    (options, direction) => options.actionCamera = (options.actionCamera + direction + ActionCameraNames.Length) % ActionCameraNames.Length),
                Percent(OptionTab.Camera, "Vitesse de déplacement", "Déplacement de la caméra au clavier et au bord de l'écran.",
                    GameOptions.MinCameraPercent, GameOptions.MaxCameraPercent,
                    options => options.cameraMovePercent, (options, value) => options.cameraMovePercent = value),
                Percent(OptionTab.Camera, "Sensibilité du clic molette", "Déplacement en maintenant le clic molette.",
                    GameOptions.MinCameraPercent, GameOptions.MaxCameraPercent,
                    options => options.cameraDragPercent, (options, value) => options.cameraDragPercent = value),
                Percent(OptionTab.Camera, "Vitesse du zoom", "Distance parcourue à chaque cran de molette.",
                    GameOptions.MinCameraPercent, GameOptions.MaxCameraPercent,
                    options => options.cameraZoomPercent, (options, value) => options.cameraZoomPercent = value),
                Toggle(OptionTab.Camera, "Inverser la rotation", "Échange le sens des touches de rotation.",
                    options => options.invertCameraRotation, (options, value) => options.invertCameraRotation = value),
                Toggle(OptionTab.Camera, "Défilement au bord de l'écran", "La caméra avance quand la souris touche un bord de l'écran.",
                    options => options.edgeScrolling, (options, value) => options.edgeScrolling = value),

                new OptionEntry(OptionTab.Display, "Mode d'affichage", "Sans effet dans l'éditeur Unity.",
                    options => options.fullscreen ? "Plein écran" : "Fenêtre", (options, direction) => options.fullscreen = !options.fullscreen, true),
                new OptionEntry(OptionTab.Display, "Résolution", "Taille de l'image. Sans effet dans l'éditeur Unity.",
                    FormatResolution, (options, direction) => StepResolution(options, resolutions, direction), true),
                Toggle(OptionTab.Display, "Synchronisation verticale", "Évite les coupures d'image ; suit la fréquence de l'écran.",
                    options => options.vSync, (options, value) => options.vSync = value),
                new OptionEntry(OptionTab.Display, "Limite d'images par seconde", "Utile sans synchronisation verticale : moins de bruit et de chaleur.",
                    options => options.frameLimit > 0 ? options.frameLimit.ToString() : "Aucune",
                    (options, direction) => options.frameLimit = StepInList(GameOptions.FrameLimits, options.frameLimit, direction)),

                Percent(OptionTab.Sound, "Volume général", "Tous les sons du jeu.", 0, 100,
                    options => options.masterVolume, (options, value) => options.masterVolume = value),
                Percent(OptionTab.Sound, "Effets", "Tirs, explosions, pas, porte des étoiles.", 0, 100,
                    options => options.effectsVolume, (options, value) => options.effectsVolume = value),
                Percent(OptionTab.Sound, "Interface", "Boutons et annonces.", 0, 100,
                    options => options.interfaceVolume, (options, value) => options.interfaceVolume = value),
                Percent(OptionTab.Sound, "Ambiance", "Vent, forêt, bruit de fond de la base.", 0, 100,
                    options => options.ambienceVolume, (options, value) => options.ambienceVolume = value)
            };
        }

        /// <summary>« Celle de l'écran » ou « 1920 × 1080 ».</summary>
        public static string FormatResolution(GameOptions options)
        {
            return options.resolutionWidth > 0 ? $"{options.resolutionWidth} × {options.resolutionHeight}" : "Celle de l'écran";
        }

        /// <summary>Tailles d'image de l'écran, sans doublon (Unity donne une entrée par fréquence), de la plus petite à la plus grande.</summary>
        public static List<Vector2Int> GetScreenResolutions(IEnumerable<Resolution> available)
        {
            var sizes = new List<Vector2Int>();
            foreach (Resolution resolution in available)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (size.x >= 1024 && size.y >= 720 && !sizes.Contains(size))
                {
                    sizes.Add(size);
                }
            }
            sizes.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return sizes;
        }

        private static OptionEntry Toggle(OptionTab tab, string label, string help, Func<GameOptions, bool> get, Action<GameOptions, bool> set)
        {
            return new OptionEntry(tab, label, help, options => get(options) ? "Oui" : "Non", (options, direction) => set(options, !get(options)));
        }

        private static OptionEntry Percent(OptionTab tab, string label, string help, int minimum, int maximum, Func<GameOptions, int> get,
            Action<GameOptions, int> set)
        {
            return new OptionEntry(tab, label, help, options => get(options) + " %",
                (options, direction) => set(options, Mathf.Clamp(get(options) + 10 * direction, minimum, maximum)));
        }

        private static int[] ToInts(float[] values) => Array.ConvertAll(values, value => Mathf.RoundToInt(value));

        /// <summary>Valeur suivante ou précédente d'une liste ; le premier et le dernier se suivent.</summary>
        private static int StepInList(int[] values, int current, int direction)
        {
            int index = Mathf.Max(0, Array.IndexOf(values, current));
            return values[(index + direction + values.Length) % values.Length];
        }

        /// <summary>Position 0 : celle de l'écran ; ensuite les tailles proposées.</summary>
        private static void StepResolution(GameOptions options, IReadOnlyList<Vector2Int> resolutions, int direction)
        {
            int count = (resolutions?.Count ?? 0) + 1;
            int index = 0;
            for (int i = 1; i < count; i++)
            {
                if (resolutions[i - 1].x == options.resolutionWidth && resolutions[i - 1].y == options.resolutionHeight)
                {
                    index = i;
                }
            }
            index = (index + direction + count) % count;
            options.resolutionWidth = index > 0 ? resolutions[index - 1].x : 0;
            options.resolutionHeight = index > 0 ? resolutions[index - 1].y : 0;
        }
    }
}
