using DoorToHeaven.Campaign;
using DoorToHeaven.Skills;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Points de tactique dans la fiche d'un soldat (étape 114) : une compétence laissée de côté affiche son prix, et le bouton APPRENDRE, à la
    /// place de CHOISIR, la lui donne. Le bouton est créé à l'ouverture de la première fiche.
    /// </summary>
    public sealed partial class SoldierSheetHud
    {
        private static readonly Color LearnColor = new Color(0.16f, 0.42f, 0.36f, 1f);

        private static readonly Color OfferColor = new Color(0.10f, 0.25f, 0.22f, 1f);

        private Button learnButton;
        private Text learnLabel;

        internal Button LearnButton => learnButton;

        /// <summary>Case d'une compétence laissée de côté qu'il peut encore apprendre : son nom et son prix.</summary>
        internal static string FormatOffer(SkillTreeNode node)
        {
            return $"<b>{node.displayName}</b>\n<size=14>À APPRENDRE : {CampaignTactics.GetCost(node.rank)} PTS</size>";
        }

        /// <summary>« Points de tactique : 9 ».</summary>
        private static string FormatPool()
        {
            int points = CampaignSession.Current != null ? CampaignSession.Current.tacticsPoints : 0;
            return $"<color={HeadingColor}>Points de tactique de l'équipe : {points}</color>";
        }

        /// <summary>Bouton APPRENDRE pour la compétence montrée. Retourne la ligne à écrire sous son détail (vide : rien à apprendre).</summary>
        private string RefreshLearning(SoldierRecord soldier, SkillTreeNode node)
        {
            if (learnButton == null && chooseButton != null)
            {
                learnButton = RuntimeUi.CloneButton(chooseButton, chooseButton.transform.parent, "LearnSkillButton", string.Empty);
                learnButton.image.color = LearnColor;
                learnLabel = learnButton.GetComponentInChildren<Text>(true);
                learnLabel.fontSize = 20;
                learnButton.onClick.AddListener(Learn);
                CreateDebugPoints();
            }
            LearnCheck check = CampaignTactics.Check(CampaignSession.Current, soldier, node, settings.ProgressionRules, settings.TechnologyRules);
            if (learnButton != null)
            {
                learnButton.gameObject.SetActive(check != LearnCheck.NotOffered);
                learnButton.interactable = check == LearnCheck.Ok;
            }
            if (check == LearnCheck.NotOffered)
            {
                return string.Empty;
            }
            int cost = CampaignTactics.GetCost(node.rank);
            if (learnLabel != null)
            {
                learnLabel.text = $"APPRENDRE\n<size=16>{cost} points</size>";
            }
            string reason = CampaignTactics.FormatCheck(check, cost - CampaignSession.Current.tacticsPoints);
            return "\n" + FormatPool() + (reason.Length > 0 ? " — " + reason : string.Empty);
        }

        /// <summary>OUTIL DE TEST PROVISOIRE, à retirer avec le bouton « +10 XP (TEST) » : des points de tactique sans jouer de mission.</summary>
        private void CreateDebugPoints()
        {
            if (debugXpButton == null)
            {
                return;
            }
            Button button = RuntimeUi.CloneButton(debugXpButton, debugXpButton.transform.parent, "DebugTacticsButton", $"+{DebugPoints} TACTIQUE (TEST)");
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition += Vector2.left * (rect.sizeDelta.x + 16f);
            button.GetComponentInChildren<Text>(true).fontSize = 18;
            button.interactable = true;
            button.onClick.AddListener(() =>
            {
                CampaignSession.Current.tacticsPoints += DebugPoints;
                Refresh();
            });
        }

        private const int DebugPoints = 5;

        private void Learn()
        {
            CampaignState state = CampaignSession.Current;
            if (CampaignTactics.TryLearn(state, state?.FindSoldier(soldierId), selectedNodeId, settings.ProgressionRules, settings.TechnologyRules) != LearnCheck.Ok)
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
