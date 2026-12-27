using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Campaign;
using DoorToHeaven.Skills;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fiche d'un porteur du gène des Anciens (étape 91) : le bouton GÈNE DES ANCIENS montre les trois pouvoirs à la place de l'arbre de la
    /// classe, et le bouton CHOISIR devient ÉVEILLER. Les deux boutons ajoutés sont créés à l'ouverture de la première fiche.
    /// </summary>
    public sealed partial class SoldierSheetHud
    {
        private const float AncientIntroHeight = 150f;
        private const float AncientCellHeight = 210f;
        private static readonly Color AncientColor = new Color(0.13f, 0.36f, 0.47f, 1f);

        private Button ancientToggle;
        private Text ancientToggleLabel;
        private Button awakenButton;
        private Text awakenLabel;
        private bool showsAncients;
        private string selectedPower;

        internal Button AncientToggle => ancientToggle;
        internal Button AwakenButton => awakenButton;

        private AncientRules Ancients => settings.StoryRules?.Ancients;

        private void CreateAncientButtons()
        {
            if (ancientToggle != null || chooseButton == null)
            {
                return;
            }
            ancientToggle = RuntimeUi.CloneButton(chooseButton, chooseButton.transform.parent, "AncientGeneButton", string.Empty);
            var rect = (RectTransform)ancientToggle.transform;
            rect.anchoredPosition += new Vector2(0f, rect.sizeDelta.y + 16f);
            if (ancientToggle.TryGetComponent(out Image image))
            {
                image.color = AncientColor;
            }
            ancientToggleLabel = ancientToggle.GetComponentInChildren<Text>(true);
            ancientToggleLabel.fontSize = 20;
            ancientToggle.onClick.AddListener(ToggleAncients);

            awakenButton = RuntimeUi.CloneButton(chooseButton, chooseButton.transform.parent, "AwakenButton", string.Empty);
            awakenLabel = awakenButton.GetComponentInChildren<Text>(true);
            awakenLabel.fontSize = 22;
            awakenButton.onClick.AddListener(AwakenSelected);
        }

        private void ToggleAncients()
        {
            showsAncients = !showsAncients;
            Refresh();
        }

        /// <summary>Remplace l'arbre par les pouvoirs si le joueur l'a demandé. Vrai si la partie droite de la fiche est faite.</summary>
        private bool RefreshAncients(SoldierRecord soldier)
        {
            CreateAncientButtons();
            AncientRules rules = Ancients;
            bool carrier = rules != null && soldier.gene == AncientGeneStatus.Carrier;
            showsAncients &= carrier;
            if (ancientToggle == null)
            {
                return false;
            }
            ancientToggle.gameObject.SetActive(carrier);
            ancientToggleLabel.text = showsAncients ? "COMPÉTENCES\nDE LA CLASSE" : "GÈNE DES ANCIENS";
            awakenButton.gameObject.SetActive(showsAncients && !CampaignAncients.IsAwakened(soldier));
            if (!showsAncients)
            {
                return false;
            }
            HideSkillButtons();
            if (CampaignAncients.IsAwakened(soldier))
            {
                selectedPower = soldier.ancientPower;
            }
            else if (rules.FindPower(selectedPower) == null)
            {
                selectedPower = rules.Powers[0].name;
            }
            BuildPowers(soldier, rules);
            RefreshPowerDetails(soldier, rules);
            return true;
        }

        /// <summary>
        /// CHOISIR, APPRENDRE et RÉENTRAÎNER concernent les compétences de la classe et sont au même endroit qu'ÉVEILLER : ils laissent leur place
        /// (étape 174 ; RÉENTRAÎNER recouvrait ÉVEILLER). RefreshDetails les remontre au retour à l'arbre.
        /// </summary>
        private void HideSkillButtons()
        {
            confirmsRetraining = false;
            foreach (Button button in new[] { chooseButton, learnButton, retrainButton })
            {
                if (button != null)
                {
                    button.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>Une phrase, puis les pouvoirs côte à côte dans la zone de l'arbre.</summary>
        private void BuildPowers(SoldierRecord soldier, AncientRules rules)
        {
            Clear();
            float width = treeArea.rect.width;
            Text intro = AddLabel(FormatAncientIntro(soldier, rules), 0f, 0f, width, AncientIntroHeight, TextAnchor.UpperLeft);
            if (intro != null)
            {
                intro.fontStyle = FontStyle.Normal;
            }
            float cell = (width - CellGap * (rules.Powers.Count - 1)) / rules.Powers.Count;
            for (int i = 0; i < rules.Powers.Count; i++)
            {
                SkillData power = rules.Powers[i];
                Button button = Instantiate(nodeTemplate, treeArea);
                button.gameObject.SetActive(true);
                button.name = "Power_" + power.name;
                Place((RectTransform)button.transform, i * (cell + CellGap), AncientIntroHeight, cell, AncientCellHeight);
                bool awakened = soldier.ancientPower == power.name;
                bool lost = !awakened && CampaignAncients.IsAwakened(soldier);
                if (button.targetGraphic != null)
                {
                    button.targetGraphic.color = awakened ? acquiredColor : lost ? notChosenColor : AncientColor;
                }
                Text label = button.GetComponentInChildren<Text>(true);
                if (label != null)
                {
                    string state = awakened ? "ÉVEILLÉ" : lost ? "NON RETENU" : "À ÉVEILLER";
                    label.text = $"<size=22><b>{power.DisplayName}</b></size>\n{power.Description}\n<size=14>{state}</size>";
                    label.color = lost ? new Color(0.55f, 0.55f, 0.58f) : Color.white;
                }
                if (button.TryGetComponent(out Outline outline))
                {
                    outline.enabled = power.name == selectedPower;
                }
                string id = power.name;
                button.onClick.AddListener(() =>
                {
                    selectedPower = id;
                    Refresh();
                });
                spawned.Add(button.gameObject);
            }
        }

        /// <summary>Phrase au-dessus des pouvoirs (publique pour les tests).</summary>
        public static string FormatAncientIntro(SoldierRecord soldier, AncientRules rules)
        {
            string name = soldier.ShortName;
            return CampaignAncients.IsAwakened(soldier)
                ? $"<b>{CampaignAncients.FormatProgress(soldier, rules)}</b>\nLe pouvoir de {name} grandit à chaque mission dont ce soldat revient."
                : $"<b>{name} descend des Anciens, les bâtisseurs des portes des étoiles.</b>\nUn seul de ces pouvoirs peut être éveillé, et ce choix est "
                    + $"définitif. L'éveil prend {rules.AwakeningDays} jours dans un lit d'infirmerie. Le pouvoir grandit ensuite toutes les "
                    + $"{rules.MissionsPerLevel} missions, jusqu'au niveau {rules.MaxLevel}.";
        }

        private void RefreshPowerDetails(SoldierRecord soldier, AncientRules rules)
        {
            SkillData power = rules.FindPower(selectedPower);
            int current = CampaignAncients.GetLevel(soldier, rules);
            var text = new StringBuilder();
            text.Append("<b><color=").Append(HeadingColor).Append('>').Append(power.DisplayName.ToUpperInvariant()).Append("</color></b>  <size=18>touche ")
                .Append(SkillHud.GetSlotKey(UnitSkills.AncientSlot)).Append(" en mission</size>\n");
            for (int level = 1; level <= rules.MaxLevel; level++)
            {
                string line = $"Niveau {level} : {FormatPowerStats(power, level)}";
                text.Append(level == current ? "<b>" + line + "</b>" : $"<color={NoteColor}>{line}</color>").Append('\n');
            }
            if (!CampaignAncients.IsAwakened(soldier))
            {
                AwakeningCheck check = CampaignAncients.Check(CampaignSession.Current, soldier, power.name, rules);
                awakenButton.interactable = check == AwakeningCheck.Ok;
                awakenLabel.text = "ÉVEILLER\n<size=18>" + CampaignRules.FormatBudget(rules.AwakeningCost) + "</size>";
                string reason = CampaignAncients.FormatCheck(check);
                text.Append(reason.Length > 0 ? $"<color=#FF8A70>{reason}</color>" : $"<color={HeadingColor}>Choix définitif.</color>");
            }
            SetText(detailsLabel, text.ToString().TrimEnd('\n'));
        }

        /// <summary>« 3 dégâts, portée 10 cases, repos 3 tours » à un niveau donné (public pour les tests).</summary>
        public static string FormatPowerStats(SkillData power, int level)
        {
            var modifiers = new List<SkillModifier>();
            CampaignAncients.CollectModifiers(power, level, modifiers);
            int strength = power.Power + SkillTreeRules.Sum(modifiers, PerkType.SkillPower);
            var parts = new List<string>
            {
                power.Kind == SkillKind.AncientWave ? $"{strength} dégâts"
                    : power.Kind == SkillKind.AncientShield ? $"bouclier {strength} points" : $"{strength} points de vie",
                $"portée {Mathf.RoundToInt(power.RangeInCells)} cases"
            };
            if (power.HasLimitedUses)
            {
                parts.Add($"{power.UsesPerMission + SkillTreeRules.Sum(modifiers, PerkType.SkillUses)} par mission");
            }
            int rest = Mathf.Max(0, power.CooldownTurns - SkillTreeRules.Sum(modifiers, PerkType.SkillCooldown));
            if (rest > 0)
            {
                parts.Add($"repos {rest} tour{(rest > 1 ? "s" : string.Empty)}");
            }
            return string.Join(", ", parts);
        }

        private void AwakenSelected()
        {
            SoldierRecord soldier = CampaignSession.Current?.FindSoldier(soldierId);
            AwakeningCheck check = CampaignAncients.TryAwaken(CampaignSession.Current, soldier, selectedPower, Ancients, settings.MedicalRules);
            if (check != AwakeningCheck.Ok)
            {
                Debug.LogWarning(LogPrefix + CampaignAncients.FormatCheck(check), this);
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
