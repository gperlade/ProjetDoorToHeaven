using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Écrans d'un autre format que 16:9 (étape 127) : l'interface est dessinée pour 1920 × 1080. Ce cadre entier reste toujours visible, et la place en
    /// plus s'ajoute sur les côtés (écran large) ou en haut et en bas (16:10, 4:3). Avant, les grandes fenêtres pouvaient dépasser de l'écran.
    /// S'applique à chaque scène chargée : rien à régler. En 16:9, rien ne change.
    /// </summary>
    internal static class CanvasFit
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // Après les Awake de la scène, avant les Start : les calculs de mise en page partent de la bonne taille.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (CanvasScaler scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include))
            {
                Fit(scaler);
            }
        }

        internal static void Fit(CanvasScaler scaler)
        {
            if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize || scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand)
            {
                return;
            }
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (scaler.isActiveAndEnabled)
            {
                // La taille est recalculée tout de suite, sans attendre la prochaine image.
                scaler.enabled = false;
                scaler.enabled = true;
            }
        }
    }
}
