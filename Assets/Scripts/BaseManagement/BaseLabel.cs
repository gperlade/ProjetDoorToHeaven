using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>
    /// Texte flottant de la base (nom de salle, chantier, aide au placement) : un texte et son ombre décalée,
    /// toujours tournés vers la caméra (FaceCamera). Créé par BaseView.CreateLabel.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseLabel : MonoBehaviour
    {
        private TextMesh shadow;
        private TextMesh text;

        public string Text => text != null ? text.text : string.Empty;

        public void Configure(TextMesh shadowMesh, TextMesh textMesh)
        {
            shadow = shadowMesh;
            text = textMesh;
        }

        public void SetText(string content)
        {
            if (text != null && text.text != content)
            {
                text.text = content;
            }
            if (shadow != null && shadow.text != content)
            {
                shadow.text = content;
            }
        }

        public void SetColor(Color color)
        {
            if (text != null)
            {
                text.color = color;
            }
        }
    }
}
