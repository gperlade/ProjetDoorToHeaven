using System;
using System.Collections;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Info-bulles de la mission (étape 152) : donne son texte à chaque bouton de la barre d'actions, aux ordres d'escouade et aux vignettes.
    /// Les textes sont dans ActionHints ; ici, seulement ce qu'il faut lire dans le jeu pour les écrire. Créé par TacticalHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionHints : MonoBehaviour
    {
        private TurnManager turns;
        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private RectTransform unitPanel;
        private GridManager gridManager;
        private GrenadeController grenades;
        private MeleeController melee;
        private StabilizeController stabilize;
        private SkillController skills;
        private InteractController interact;
        private SidearmController sidearm;
        private SquadMoveController group;
        private OverwatchController overwatch;
        private AirSupportController support;

        public static MissionHints Create(TacticalHud hud, TurnManager turnManager, UnitSelectionController unitSelection, RectTransform soldierPanel)
        {
            var hints = hud.gameObject.AddComponent<MissionHints>();
            hints.turns = turnManager;
            hints.selection = unitSelection;
            hints.unitPanel = soldierPanel;
            return hints;
        }

        // Une image plus tard : les boutons créés pendant le jeu (arme de poing, groupe, F-302) existent alors tous.
        private IEnumerator Start()
        {
            yield return null;
            modeState = selection.GetComponent<TacticalModeState>();
            gridManager = FindAnyObjectByType<GridManager>();
            grenades = FindAnyObjectByType<GrenadeController>();
            melee = FindAnyObjectByType<MeleeController>();
            stabilize = FindAnyObjectByType<StabilizeController>();
            skills = FindAnyObjectByType<SkillController>();
            interact = FindAnyObjectByType<InteractController>();
            sidearm = FindAnyObjectByType<SidearmController>();
            group = FindAnyObjectByType<SquadMoveController>();
            overwatch = FindAnyObjectByType<OverwatchController>();
            support = FindAnyObjectByType<AirSupportController>();

            foreach (Button button in GetComponentsInChildren<Button>(true))
            {
                Button hovered = button;
                Func<string> text = GetText(button.name, hovered);
                if (text != null)
                {
                    HoverTip.Attach(button, text, button.name == "SquadMoveButton" || button.name == "WatchAllButton");
                }
            }
            HoverTip.Attach(unitPanel, () => ActionHints.FormatSoldier(selection.SelectedUnit));
            var list = FindAnyObjectByType<SquadListHud>();
            for (int i = 0; list != null && i < selection.Units.Count; i++)
            {
                Unit unit = selection.Units[i];
                HoverTip.Attach(list.FindTile(unit), () => ActionHints.FormatSoldier(unit), true);
            }
        }

        private Func<string> GetText(string buttonName, Button button)
        {
            switch (buttonName)
            {
                case "AimButton": return () => ActionHints.FormatShot(ShotCost, Reason(button, unit => ActionHints.GetShotReason(unit, ShotCost)));
                case "OverwatchButton": return () => ActionHints.FormatOverwatch(Reason(button, unit => ActionHints.GetOverwatchReason(unit, ShotCost)));
                case "HunkerButton": return () => ActionHints.FormatHunker(Reason(button, unit => ActionHints.GetHunkerReason(unit, gridManager != null ? gridManager.Grid : null)));
                case "ReloadButton": return () => ActionHints.FormatReload(ReloadCost, Reason(button, unit => ActionHints.GetReloadReason(unit, ReloadCost)));
                case "GrenadeButton": return () => grenades == null ? string.Empty : ActionHints.FormatGrenade(grenades.Item,
                    Reason(button, unit => ActionHints.GetGrenadeReason(unit, grenades.Item, grenades.SelectedUnitGrenades, grenades.Patient != null)));
                case "SkillButton": return () => FormatSkill(button, UnitSkills.ClassSlot);
                case "SpecialSkillButton": return () => FormatSkill(button, UnitSkills.SpecialSlot);
                case "AncientSkillButton": return () => FormatSkill(button, UnitSkills.AncientSlot);
                case "MeleeButton": return () => melee == null ? string.Empty : ActionHints.FormatMelee(Reason(button, unit => ActionHints.GetPointsReason(unit, MeleeRules.ActionCost)));
                case "StabilizeButton": return () => stabilize == null ? string.Empty : ActionHints.FormatStabilize(Reason(button, GetStabilizeReason));
                case "SidearmButton": return FormatSwap;
                case "InteractButton": return () => FormatInteraction(button);
                case "SquadMoveButton": return () => group == null ? string.Empty : ActionHints.FormatGroup(button.interactable ? string.Empty : ActionHints.GetGroupReason(group.GetBlock()));
                case "WatchAllButton": return () => ActionHints.FormatWatchAll(button.interactable || overwatch == null ? string.Empty
                    : turns.IsPlayerTurn ? "aucun soldat n'a de quoi tirer." : ActionHints.NotYourTurn);
                case "AirSupportButton": return () => support == null ? string.Empty
                    : ActionHints.FormatAirSupport(support.Phase, Reason(button, unit => ActionHints.GetPointsReason(unit, AirSupportRules.ActionCost)));
                case "EndTurnButton": return () => ActionHints.FormatEndTurn(TurnFlowHud.CountActive(selection.Units), SquadExposure.Count);
                default: return null;
            }
        }

        private int ShotCost => selection.SelectedUnit != null ? ShotController.GetShotCost(selection.SelectedUnit) : 1;

        private int ReloadCost => selection.SelectedUnit != null ? ReloadController.GetCost(selection.SelectedUnit) : 1;

        /// <summary>Raison d'un bouton grisé : ce qui empêche tout, sinon ce qui empêche cette action.</summary>
        private string Reason(Button button, Func<Unit, string> getReason)
        {
            if (button.interactable)
            {
                return string.Empty;
            }
            string common = ActionHints.GetCommonReason(selection.SelectedUnit, turns.IsPlayerTurn, modeState != null ? modeState.Current : TacticalMode.Move, selection.Units);
            return common.Length > 0 ? common : getReason(selection.SelectedUnit);
        }

        private static string GetStabilizeReason(Unit unit)
        {
            string points = ActionHints.GetPointsReason(unit, 1);
            return points.Length > 0 ? points : "aucun soldat à terre à côté de lui.";
        }

        private string FormatSkill(Button button, int slot)
        {
            UnitSkills owned = skills != null ? skills.SelectedUnitSkills : null;
            SkillData skill = owned != null ? owned.GetSkill(slot) : null;
            if (skill == null)
            {
                return string.Empty;
            }
            int cost = SkillController.GetActionCost(selection.SelectedUnit, skill);
            return ActionHints.FormatSkill(skill, slot, cost, owned.GetCooldown(slot), owned.GetUsesLeft(slot),
                Reason(button, unit => ActionHints.GetSkillReason(unit, owned, slot, cost, skills.CurrentTurn)));
        }

        private string FormatSwap()
        {
            UnitSidearm carried = sidearm != null ? sidearm.Selected : selection.SelectedUnit != null ? selection.SelectedUnit.GetComponent<UnitSidearm>() : null;
            if (carried == null || carried.Stowed == null)
            {
                return string.Empty;
            }
            string reason = carried.CanSwap ? string.Empty : "l'autre arme est vide.";
            return ActionHints.FormatSwap(carried.Stowed.DisplayName, reason.Length > 0 ? reason : ActionHints.GetPointsReason(selection.SelectedUnit, 1));
        }

        private string FormatInteraction(Button button)
        {
            IMissionInteraction action = interact != null ? interact.Available : null;
            return action == null ? string.Empty : ActionHints.Compose(action.Label + " ({Tactical/Interact})", "Agir avec ce qui se trouve à côté du soldat, ou à sa portée.",
                ActionHints.FormatCost(action.ActionCost), action.IsBlocked ? "il faut d'abord libérer la place." : Reason(button, unit => ActionHints.GetPointsReason(unit, action.ActionCost)));
        }
    }
}
