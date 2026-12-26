using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Garde la barre d'actions entre le panneau du soldat et le bouton FIN DE TOUR (étape 91) : un soldat avec une spécialisation et un
    /// pouvoir des Anciens a huit boutons, la barre est alors réduite pour ne rien recouvrir. Créé par TacticalHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ActionBarFit : MonoBehaviour
    {
        private const float Gap = 10f;

        private RectTransform bar;
        private RectTransform left;
        private RectTransform right;
        private HorizontalLayoutGroup layout;
        private float shownWidth = -1f;
        private float shownSpace = -1f;

        public static void Create(RectTransform bar, RectTransform leftPanel, RectTransform rightPanel)
        {
            if (bar == null || leftPanel == null || rightPanel == null || !bar.TryGetComponent(out HorizontalLayoutGroup group))
            {
                return;
            }
            ActionBarFit fit = bar.gameObject.AddComponent<ActionBarFit>();
            fit.bar = bar;
            fit.left = leftPanel;
            fit.right = rightPanel;
            fit.layout = group;
        }

        /// <summary>Taille de la barre pour tenir dans l'espace libre : jamais agrandie (publique pour les tests).</summary>
        public static float GetScale(float width, float space)
        {
            return width <= 0f || space <= 0f || width <= space ? 1f : space / width;
        }

        private void LateUpdate()
        {
            // Les trois éléments ont le même parent : leurs bords se comparent directement.
            float start = left.localPosition.x + left.rect.xMax + Gap;
            float end = right.localPosition.x + right.rect.xMin - Gap;
            float width = layout.preferredWidth, space = end - start;
            if (Mathf.Approximately(width, shownWidth) && Mathf.Approximately(space, shownSpace))
            {
                return;
            }
            shownWidth = width;
            shownSpace = space;
            float scale = GetScale(width, space);
            bar.localScale = new Vector3(scale, scale, 1f);
            Vector3 position = bar.localPosition;
            position.x = (start + end) * 0.5f;
            bar.localPosition = position;
        }
    }
}
