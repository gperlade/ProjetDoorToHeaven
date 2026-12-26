using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Sarcophage goa'uld dans la fiche d'un blessé (étape 115) : le bouton SARCOPHAGE, au-dessus de celui de la séquelle, le guérit aussitôt.
    /// Il n'apparaît que si la base en a un. Créé à l'ouverture de la première fiche.
    /// </summary>
    public sealed partial class SoldierSheetHud
    {
        private const float SarcophagusOffset = 80f;
        private static readonly Color SarcophagusColor = new Color(0.55f, 0.42f, 0.12f, 1f);

        private Button sarcophagusButton;
        private Text sarcophagusLabel;

        internal Button SarcophagusButton => sarcophagusButton;

        private void RefreshSarcophagus(SoldierRecord soldier)
        {
            if (sarcophagusButton == null && chooseButton != null && infoLabel != null)
            {
                sarcophagusButton = RuntimeUi.CloneButton(chooseButton, infoLabel.transform.parent, "SarcophagusButton", string.Empty);
                var rect = (RectTransform)sarcophagusButton.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
                rect.anchoredPosition = infoLabel.rectTransform.offsetMin + Vector2.up * SarcophagusOffset;
                sarcophagusButton.image.color = SarcophagusColor;
                sarcophagusLabel = sarcophagusButton.GetComponentInChildren<Text>(true);
                sarcophagusLabel.fontSize = 20;
                sarcophagusButton.onClick.AddListener(UseSarcophagus);
            }
            if (sarcophagusButton == null)
            {
                return;
            }
            SarcophagusCheck check = CampaignSarcophagus.Check(CampaignSession.Current, soldier, settings.MedicalRules);
            sarcophagusButton.gameObject.SetActive(check != SarcophagusCheck.NotOffered);
            sarcophagusButton.interactable = check == SarcophagusCheck.Ok;
            if (check != SarcophagusCheck.NotOffered)
            {
                sarcophagusLabel.text = CampaignSarcophagus.FormatButton(CampaignSession.Current, soldier, settings.MedicalRules);
            }
        }

        private void UseSarcophagus()
        {
            CampaignState state = CampaignSession.Current;
            if (CampaignSarcophagus.TryUse(state, state?.FindSoldier(soldierId), settings.MedicalRules) != SarcophagusCheck.Ok)
            {
                return;
            }
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
            SoldierChanged?.Invoke();
            Refresh();
        }
    }
}
