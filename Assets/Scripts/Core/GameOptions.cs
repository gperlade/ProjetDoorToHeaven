using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Core
{
    /// <summary>
    /// Préférences du joueur (menu des options, étape 44). Communes à toutes les campagnes, et séparées des sauvegardes.
    /// Les valeurs ci-dessous sont celles de départ. Lecture et écriture : GameOptionsStore.
    /// </summary>
    [Serializable]
    public sealed class GameOptions
    {
        /// <summary>Réglages en pourcentage de la caméra : de 50 à 200 %, par pas de 10.</summary>
        public const int MinCameraPercent = 50;
        public const int MaxCameraPercent = 200;
        /// <summary>Limites d'images par seconde proposées (0 : aucune).</summary>
        public static readonly int[] FrameLimits = { 0, 30, 60, 120, 144, 240 };

        // Jeu
        /// <summary>Vitesse au début de chaque mission (1, 2 ou 4).</summary>
        public int combatStartSpeed = 1;
        /// <summary>Combat (étape 104) : la sélection passe au soldat suivant quand le sien n'a plus de point d'action.</summary>
        public bool autoNextSoldier = true;
        /// <summary>Combat : FIN DE TOUR prévient une fois quand un soldat n'a rien fait.</summary>
        public bool warnIdleSoldier = true;
        /// <summary>Combat : le tour se termine seul quand plus personne ne peut agir.</summary>
        public bool autoEndTurn;
        /// <summary>Combat (étape 135) : les soldats commentent ce qui arrive, à côté de leur vignette.</summary>
        public bool squadLines = true;
        /// <summary>Base : pause quand un chantier se termine ou qu'une recrue arrive.</summary>
        public bool pauseOnProjectDone = true;
        /// <summary>Base : pause quand un soldat est guéri.</summary>
        public bool pauseOnHealed;
        /// <summary>Base : pause quand une adresse est trouvée.</summary>
        public bool pauseOnAddressFound = true;
        /// <summary>Composition de la porte au départ de chaque mission (étape 53).</summary>
        public bool gateAnimation = true;
        /// <summary>Conseils montrés la première fois qu'une situation se présente (étape 60).</summary>
        public bool showTips = true;
        /// <summary>Identifiants des conseils déjà lus (TipCatalog).</summary>
        public List<string> seenTips = new List<string>();

        // Caméra
        public int cameraMovePercent = 100;
        public int cameraDragPercent = 100;
        public int cameraZoomPercent = 100;
        public bool invertCameraRotation;
        /// <summary>Caméra d'action (étape 110, ActionCameraMode) : 0 jamais, 1 moments forts, 2 toujours.</summary>
        public int actionCamera = 1;
        /// <summary>La caméra avance quand la souris touche le bord de l'écran.</summary>
        public bool edgeScrolling;

        // Affichage (0 × 0 : résolution de l'écran)
        public bool fullscreen = true;
        public int resolutionWidth;
        public int resolutionHeight;
        public bool vSync = true;
        public int frameLimit;

        // Son
        public int masterVolume = 100;
        public int effectsVolume = 100;
        public int interfaceVolume = 100;
        public int ambienceVolume = 100;

        // Commandes
        /// <summary>Touches changées par le joueur (étape 62) ; vide : touches de départ.</summary>
        public List<KeyOverride> keys = new List<KeyOverride>();

        public GameOptions Clone()
        {
            var copy = (GameOptions)MemberwiseClone();
            copy.seenTips = new List<string>(seenTips);
            copy.keys = new List<KeyOverride>(keys);
            return copy;
        }

        public bool IsTipSeen(string id) => seenTips.Contains(id);

        public void MarkTipSeen(string id)
        {
            if (!string.IsNullOrEmpty(id) && !seenTips.Contains(id))
            {
                seenTips.Add(id);
            }
        }

        /// <summary>Ramène chaque valeur dans ses limites (fichier modifié à la main ou venant d'une autre version).</summary>
        public void Sanitize()
        {
            combatStartSpeed = Mathf.RoundToInt(GameSpeedRules.Sanitize(combatStartSpeed));
            cameraMovePercent = SanitizePercent(cameraMovePercent, MinCameraPercent, MaxCameraPercent);
            cameraDragPercent = SanitizePercent(cameraDragPercent, MinCameraPercent, MaxCameraPercent);
            cameraZoomPercent = SanitizePercent(cameraZoomPercent, MinCameraPercent, MaxCameraPercent);
            actionCamera = Mathf.Clamp(actionCamera, 0, 2);
            masterVolume = SanitizePercent(masterVolume, 0, 100);
            effectsVolume = SanitizePercent(effectsVolume, 0, 100);
            interfaceVolume = SanitizePercent(interfaceVolume, 0, 100);
            ambienceVolume = SanitizePercent(ambienceVolume, 0, 100);
            seenTips ??= new List<string>();
            keys ??= new List<KeyOverride>();
            KeyBindings.Sanitize(keys);
            frameLimit = Array.IndexOf(FrameLimits, frameLimit) >= 0 ? frameLimit : 0;
            if (resolutionWidth < 640 || resolutionHeight < 480)
            {
                resolutionWidth = resolutionHeight = 0;
            }
        }

        private static int SanitizePercent(int value, int minimum, int maximum)
        {
            return Mathf.Clamp(Mathf.RoundToInt(value / 10f) * 10, minimum, maximum);
        }
    }
}
