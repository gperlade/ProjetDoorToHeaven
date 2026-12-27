using System;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>Bouton PARCOURS en bas de la colonne de gauche de la fiche (étape 166), créé à l'ouverture de la première fiche.</summary>
    public sealed partial class SoldierSheetHud
    {
        private const float StoryButtonHeight = 50f;
        private const float StoryButtonGap = 12f;

        private Button storyButton;

        /// <summary>Le joueur veut lire le parcours de ce soldat (son numéro).</summary>
        public event Action<int> StoryAsked;

        internal Button StoryButton => storyButton;

        private void CreateStoryButton()
        {
            if (storyButton != null || closeButton == null || infoLabel == null)
            {
                return;
            }
            RectTransform info = infoLabel.rectTransform;
            storyButton = RuntimeUi.CloneButton(closeButton, info.parent, "SoldierStoryButton", "BIOGRAPHIE ET PARCOURS");
            var rect = (RectTransform)storyButton.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(info.offsetMin.x, info.offsetMin.y);
            rect.sizeDelta = new Vector2(info.offsetMax.x - info.offsetMin.x, StoryButtonHeight);
            storyButton.GetComponentInChildren<Text>(true).fontSize = 20;
            storyButton.interactable = true;
            storyButton.onClick.AddListener(() => StoryAsked?.Invoke(soldierId));

            // Le texte de la colonne s'arrête au-dessus du bouton.
            info.offsetMin += Vector2.up * (StoryButtonHeight + StoryButtonGap);
            RuntimeUi.ShrinkToFit(infoLabel, 14);
        }
    }
}
