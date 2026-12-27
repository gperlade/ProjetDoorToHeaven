using DoorToHeaven.Campaign;
using DoorToHeaven.Skills;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Réentraînement dans la fiche d'un soldat (étape 148) : le bouton RÉENTRAÎNER prend la place de CHOISIR quand une compétence acquise est
    /// montrée. Il demande une confirmation, car tout est à choisir de nouveau. Créé à l'ouverture de la première fiche.
    /// </summary>
    public sealed partial class SoldierSheetHud
    {
        private static readonly Color RetrainColor = new Color(0.30f, 0.30f, 0.44f, 1f);
        private static readonly Color ConfirmColor = new Color(0.62f, 0.22f, 0.16f, 1f);

        private Button retrainButton;
        private Text retrainLabel;
        private bool confirmsRetraining;

        internal Button RetrainButton => retrainButton;

        /// <summary>Bouton RÉENTRAÎNER quand rien n'est à choisir ni à apprendre ici. Retourne la ligne à écrire sous le détail (vide : pas de bouton).</summary>
        private string RefreshRetraining(SoldierRecord soldier, SkillTreeNode node, SkillNodeState nodeState)
        {
            if (retrainButton == null && chooseButton != null)
            {
                retrainButton = RuntimeUi.CloneButton(chooseButton, chooseButton.transform.parent, "RetrainButton", string.Empty);
                retrainLabel = retrainButton.GetComponentInChildren<Text>(true);
                retrainLabel.fontSize = 20;
                retrainButton.onClick.AddListener(Retrain);
            }
            RetrainRules rules = settings.RetrainRules;
            RetrainCheck check = node != null && nodeState != SkillNodeState.Acquired ? RetrainCheck.NotOffered
                : CampaignRetraining.Check(CampaignSession.Current, soldier, rules, settings.ProgressionRules, settings.TechnologyRules);
            confirmsRetraining &= check == RetrainCheck.Ok;
            if (retrainButton != null)
            {
                retrainButton.gameObject.SetActive(check != RetrainCheck.NotOffered);
                retrainButton.interactable = check == RetrainCheck.Ok;
                retrainButton.image.color = confirmsRetraining ? ConfirmColor : RetrainColor;
                retrainLabel.text = confirmsRetraining ? "CONFIRMER\n<size=16>il oublie tout</size>"
                    : $"RÉENTRAÎNER\n<size=16>{CampaignRules.FormatBudget(rules.Cost)}</size>";
            }
            string details = CampaignRetraining.FormatDetails(soldier, check, rules, settings.ProgressionRules);
            return details.Length > 0 ? $"\n<color={NoteColor}>{details}</color>" : string.Empty;
        }

        /// <summary>Premier clic : le bouton demande confirmation. Second clic : c'est fait.</summary>
        private void Retrain()
        {
            if (!confirmsRetraining)
            {
                confirmsRetraining = true;
                Refresh();
                return;
            }
            confirmsRetraining = false;
            CampaignState state = CampaignSession.Current;
            if (CampaignRetraining.TryRetrain(state, state?.FindSoldier(soldierId), settings.RetrainRules, settings.ProgressionRules, settings.TechnologyRules,
                settings.MedicalRules.Fatigue) != RetrainCheck.Ok)
            {
                Refresh();
                return;
            }
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
            selectedNodeId = null; // le premier choix à refaire est montré
            SoldierChanged?.Invoke();
            Refresh();
        }
    }
}
