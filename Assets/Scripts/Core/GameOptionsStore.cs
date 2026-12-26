using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Core
{
    /// <summary>
    /// Préférences en cours (étape 44), lues au lancement du jeu dans « options.json », à côté du dossier des sauvegardes, et écrites
    /// à la fermeture du menu des options. Un fichier absent ou illisible redonne les valeurs de départ.
    /// Applique aussi ce qui dépend de Unity : son, synchronisation verticale, limite d'images et fenêtre.
    /// </summary>
    public static class GameOptionsStore
    {
        private const string LogPrefix = "[GameOptions] ";
        private const string FileName = "options.json";

        private static GameOptions current;
        private static bool diskDisabled;

        /// <summary>Préférences en cours ; jamais null.</summary>
        public static GameOptions Current => current ??= LoadFromDisk();

        private static string DefaultPath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Tests automatiques : préférences données, sans lire ni écrire le fichier du joueur.</summary>
        internal static void UseForTests(GameOptions options)
        {
            current = options ?? new GameOptions();
            diskDisabled = true;
            ApplyKeys();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            current = null;
            diskDisabled = false;
            Apply(Current);
            ApplyKeys();
        }

        /// <summary>Remet les valeurs de départ, sauf les conseils déjà lus et les touches (sans écrire le fichier : Save le fera).</summary>
        public static void ResetToDefaults()
        {
            current = new GameOptions { seenTips = Current.seenTips, keys = Current.keys };
        }

        /// <summary>Remet toutes les touches de départ.</summary>
        public static void ResetKeys()
        {
            Current.keys.Clear();
            ApplyKeys();
        }

        /// <summary>Pose les touches du joueur sur les actions du projet (étape 62).</summary>
        public static void ApplyKeys()
        {
            KeyBindings.Apply(Current, InputSystem.actions);
        }

        /// <summary>Écrit les préférences. Retourne false en cas d'échec (message dans la Console) : le jeu continue.</summary>
        public static bool Save()
        {
            return diskDisabled || Write(Current, DefaultPath);
        }

        /// <summary>Son et images par seconde. L'affichage n'est pas modifié dans l'éditeur Unity (il garderait le réglage).</summary>
        public static void Apply(GameOptions options)
        {
            AudioListener.volume = options.masterVolume / 100f;
            if (Application.isEditor)
            {
                return;
            }
            QualitySettings.vSyncCount = options.vSync ? 1 : 0;
            Application.targetFrameRate = options.frameLimit > 0 ? options.frameLimit : -1;
        }

        /// <summary>
        /// Change la fenêtre du jeu. À appeler seulement après un changement demandé par le joueur : Unity retient lui-même
        /// la dernière fenêtre d'un lancement à l'autre.
        /// </summary>
        public static void ApplyWindow(GameOptions options)
        {
            if (Application.isEditor)
            {
                return;
            }
            Vector2Int size = GetWindowSize(options, Display.main.systemWidth, Display.main.systemHeight);
            Screen.SetResolution(size.x, size.y, options.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        /// <summary>
        /// Taille de l'image : celle choisie, ou celle de l'écran. Une fenêtre de la taille de l'écran ou plus grande est
        /// réduite à 80 % de l'écran, pour garder sa barre de titre visible.
        /// </summary>
        public static Vector2Int GetWindowSize(GameOptions options, int screenWidth, int screenHeight)
        {
            bool native = options.resolutionWidth <= 0 || options.resolutionHeight <= 0;
            int width = native ? screenWidth : options.resolutionWidth;
            int height = native ? screenHeight : options.resolutionHeight;
            if (!options.fullscreen && (width >= screenWidth || height >= screenHeight))
            {
                return new Vector2Int(Mathf.RoundToInt(screenWidth * 0.8f), Mathf.RoundToInt(screenHeight * 0.8f));
            }
            return new Vector2Int(width, height);
        }

        private static GameOptions LoadFromDisk()
        {
            return diskDisabled ? new GameOptions() : Read(DefaultPath);
        }

        /// <summary>Lit un fichier de préférences ; valeurs de départ s'il est absent ou illisible.</summary>
        internal static GameOptions Read(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var options = new GameOptions();
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(path), options); // une valeur absente garde celle de départ
                    options.Sanitize();
                    return options;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning(LogPrefix + $"Préférences illisibles ({path}), valeurs de départ utilisées : {exception.Message}");
            }
            return new GameOptions();
        }

        internal static bool Write(GameOptions options, string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(options, true));
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning(LogPrefix + $"Impossible d'enregistrer les préférences ({path}) : {exception.Message}");
                return false;
            }
        }
    }
}
