using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Séquelle d'un soldat dans sa fiche (étape 96) : le bouton SOIGNER LA SÉQUELLE, au bas de la colonne de gauche, l'envoie à l'infirmerie.
    /// Le bouton est créé à l'ouverture de la première fiche.
    /// </summary>
    public sealed partial class SoldierSheetHud
    {
        private static readonly Color TreatmentColor = new Color(0.45f, 0.2f, 0.34f, 1f);

        private Button treatButton;
        private Text treatLabel;

        internal Button TreatButton => treatButton;

        private void RefreshTreatment(SoldierRecord soldier)
        {
            TraumaRules rules = settings.MedicalRules.Trauma;
            if (treatButton == null && chooseButton != null && infoLabel != null)
            {
                treatButton = RuntimeUi.CloneButton(chooseButton, infoLabel.transform.parent, "TreatTraumaButton", string.Empty);
                var rect = (RectTransform)treatButton.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
                rect.anchoredPosition = infoLabel.rectTransform.offsetMin;
                treatButton.image.color = TreatmentColor;
                treatLabel = treatButton.GetComponentInChildren<Text>(true);
                treatLabel.fontSize = 20;
                treatButton.onClick.AddListener(Treat);
            }
            if (treatButton == null)
            {
                return;
            }
            TreatmentCheck check = CampaignTrauma.Check(CampaignSession.Current, soldier, rules);
            treatButton.gameObject.SetActive(check != TreatmentCheck.NoTrauma);
            treatButton.interactable = check == TreatmentCheck.Ok;
            if (check != TreatmentCheck.NoTrauma)
            {
                treatLabel.text = CampaignTrauma.FormatButton(rules);
            }
        }

        private void Treat()
        {
            CampaignState state = CampaignSession.Current;
            if (CampaignTrauma.TryTreat(state, state?.FindSoldier(soldierId), settings.MedicalRules) != TreatmentCheck.Ok)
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
