using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Parcours des soldats (étape 166) : la fenêtre s'ouvre depuis une fiche, ou depuis le mémorial de l'onglet HISTORIQUE.
    /// </summary>
    public sealed partial class PersonnelHud
    {
        private static readonly Vector2 MemorialButtonSize = new Vector2(150f, 32f);

        private SoldierStoryWindow story;

        internal SoldierStoryWindow StoryWindow => story;

        private bool IsStoryOpen => story != null && story.IsOpen;

        internal void OpenStory(int soldierId)
        {
            CampaignState state = CampaignSession.Current;
            if (closeButton == null || panel == null || settings == null)
            {
                return;
            }
            if (story == null)
            {
                story = SoldierStoryWindow.Create(panel.transform, closeButton);
            }
            story.Open(state, state?.FindSoldier(soldierId), settings.ProgressionRules);
        }

        /// <summary>Ligne d'un soldat tombé, avec un petit bouton PARCOURS au bout de sa deuxième ligne.</summary>
        private void AddMemorialLine(int soldierId, string text)
        {
            Text line = UiList.AddLine(historyLines, historyLineTemplate, historyContent, text);
            if (line == null || closeButton == null)
            {
                return;
            }
            Button open = RuntimeUi.CloneButton(closeButton, line.transform, "MemorialStoryButton", "PARCOURS");
            var rect = (RectTransform)open.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = MemorialButtonSize;
            open.GetComponentInChildren<Text>(true).fontSize = 17;
            open.interactable = true;
            open.onClick.AddListener(() => OpenStory(soldierId));
        }
    }
}
