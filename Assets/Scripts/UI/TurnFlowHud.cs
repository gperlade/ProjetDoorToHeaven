using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Confort de jeu pendant le tour du joueur (étape 104), comme dans XCOM : la sélection passe au soldat suivant quand le sien n'a plus de point,
    /// le bouton FIN DE TOUR change de couleur quand plus personne ne peut agir, et il prévient une fois si un soldat n'a rien fait.
    /// Chaque comportement se règle dans les options. Créé par TacticalHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TurnFlowHud : MonoBehaviour
    {
        /// <summary>Temps laissé après la dernière action, en secondes réelles : on voit son effet avant que la caméra parte.</summary>
        public const float NextSoldierDelay = 0.7f;
        public const float AutoEndDelay = 1.2f;
        /// <summary>Durée pendant laquelle un second appui termine le tour malgré l'avertissement.</summary>
        public const float WarningDuration = 5f;

        private const string NormalFormat = "FIN DE TOUR\n<size=20>({Tactical/EndTurn})</size>";
        private static readonly Color DoneColor = new Color(0.72f, 0.52f, 0.1f, 1f);
        private static readonly Color WarningColor = new Color(0.62f, 0.2f, 0.14f, 1f);

        private TurnManager turns;
        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private Button endTurnButton;
        private KeyLabel label;
        private Color normalColor;
        private int shownState = -1;
        private Unit shownIdle;
        private UnitActionPoints watched;
        private int lastPoints;
        private bool wantsNext;
        private bool hasPlayed;
        private float readySince;
        private float warningEnd;
        private GateVortex vortex; // étape 142 (facultatif)
        private bool shownVortex;

        public static TurnFlowHud Create(TacticalHud hud, TurnManager turnManager, UnitSelectionController unitSelection, Button endTurn)
        {
            var flow = hud.gameObject.AddComponent<TurnFlowHud>();
            flow.turns = turnManager;
            flow.selection = unitSelection;
            flow.modeState = unitSelection.GetComponent<TacticalModeState>();
            flow.endTurnButton = endTurn;
            flow.label = endTurn.GetComponentInChildren<KeyLabel>(true);
            flow.normalColor = endTurn.targetGraphic != null ? endTurn.targetGraphic.color : Color.white;
            unitSelection.SelectionChanged += flow.OnSelectionChanged;
            turnManager.TurnStarted += flow.OnTurnStarted;
            flow.OnSelectionChanged(unitSelection.SelectedUnit);
            flow.vortex = FindAnyObjectByType<GateVortex>();
            return flow;
        }

        /// <summary>
        /// Le joueur demande la fin du tour. Si un soldat n'a rien fait, ou va être emporté par le vortex de la porte (étape 142), la première
        /// demande prévient seulement (vrai : le tour est fini).
        /// </summary>
        public bool RequestEndTurn()
        {
            if (!turns.CanEndTurn)
            {
                return false;
            }
            if (Time.unscaledTime >= warningEnd && FindWarned(out _) != null)
            {
                warningEnd = Time.unscaledTime + WarningDuration;
                return false;
            }
            warningEnd = 0f;
            return turns.EndTurn();
        }

        /// <summary>Soldat dont il faut prévenir avant de finir le tour (null : aucun). byVortex : il se tient devant la porte que l'ennemi va ouvrir.</summary>
        private Unit FindWarned(out bool byVortex)
        {
            Unit threatened = vortex != null && vortex.IsThreatening ? vortex.FindFriend() : null;
            byVortex = threatened != null;
            return byVortex ? threatened : GameOptionsStore.Current.warnIdleSoldier ? FindIdleSoldier(selection.Units) : null;
        }

        /// <summary>Un soldat en état d'agir qui a encore tous ses points (null : tous ont joué).</summary>
        public static Unit FindIdleSoldier(IReadOnlyList<Unit> soldiers)
        {
            for (int i = 0; i < soldiers.Count; i++)
            {
                if (CanAct(soldiers[i], out UnitActionPoints points) && points.Current >= points.Max)
                {
                    return soldiers[i];
                }
            }
            return null;
        }

        /// <summary>Un soldat au moins peut-il encore agir ?</summary>
        public static bool CanAnyoneAct(IReadOnlyList<Unit> soldiers) => CountActive(soldiers) > 0;

        /// <summary>Soldats qui peuvent encore agir.</summary>
        public static int CountActive(IReadOnlyList<Unit> soldiers)
        {
            int count = 0;
            for (int i = 0; i < soldiers.Count; i++)
            {
                count += CanAct(soldiers[i], out _) ? 1 : 0;
            }
            return count;
        }

        private static bool CanAct(Unit soldier, out UnitActionPoints points)
        {
            points = null;
            return soldier != null && TargetFinder.IsInPlay(soldier) && !UnitStun.IsStunned(soldier) && soldier.TryGetComponent(out points) && points.Current > 0;
        }

        private void OnDestroy()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= OnSelectionChanged;
            }
            if (turns != null)
            {
                turns.TurnStarted -= OnTurnStarted;
            }
        }

        private void OnSelectionChanged(Unit unit)
        {
            watched = unit != null ? unit.GetComponent<UnitActionPoints>() : null;
            lastPoints = watched != null ? watched.Current : 0;
            wantsNext = false; // choisir un soldat épuisé pour le regarder ne fait pas repartir la sélection
        }

        private void OnTurnStarted(int turn)
        {
            hasPlayed = false;
            warningEnd = 0f;
        }

        private void Update()
        {
            if (watched != null && watched.Current != lastPoints)
            {
                hasPlayed |= watched.Current < lastPoints;
                wantsNext = watched.Current <= 0;
                lastPoints = watched.Current;
            }
            bool ready = turns.CanEndTurn && (modeState == null || modeState.Current == TacticalMode.Move) && Time.timeScale > 0f;
            if (!ready)
            {
                readySince = Time.unscaledTime;
            }
            bool someoneCanAct = !turns.IsPlayerTurn || CanAnyoneAct(selection.Units);
            float waited = Time.unscaledTime - readySince;
            if (ready && wantsNext && waited >= NextSoldierDelay && someoneCanAct)
            {
                wantsNext = false;
                if (GameOptionsStore.Current.autoNextSoldier)
                {
                    selection.SelectNextReady();
                }
            }
            RefreshButton(someoneCanAct);
            if (ready && !someoneCanAct && hasPlayed && GameOptionsStore.Current.autoEndTurn && waited >= AutoEndDelay)
            {
                hasPlayed = false;
                turns.EndTurn();
            }
        }

        /// <summary>État du bouton : 0 ordinaire, 1 plus personne ne peut agir, 2 avertissement.</summary>
        private void RefreshButton(bool someoneCanAct)
        {
            bool warns = Time.unscaledTime < warningEnd;
            bool byVortex = false;
            Unit idle = warns ? FindWarned(out byVortex) : null;
            int state = idle != null ? 2 : turns.IsPlayerTurn && !someoneCanAct ? 1 : 0;
            if (state == shownState && idle == shownIdle && byVortex == shownVortex)
            {
                return;
            }
            shownState = state;
            shownIdle = idle;
            shownVortex = byVortex;
            if (label != null)
            {
                label.Configure(state == 2 ? FormatWarning(idle.DisplayName, byVortex) : NormalFormat);
            }
            if (endTurnButton.targetGraphic != null)
            {
                endTurnButton.targetGraphic.color = state == 2 ? WarningColor : state == 1 ? DoneColor : normalColor;
            }
        }

        private const int LongWarning = 25;

        /// <summary>Texte du bouton quand un soldat n'a rien fait : « BRAVO N'A PAS JOUÉ » ou « BRAVO : VORTEX ! », et la touche pour finir quand même.</summary>
        public static string FormatWarning(string soldierName, bool byVortex = false)
        {
            string warning = soldierName.ToUpperInvariant() + (byVortex ? " : VORTEX !" : " N'A PAS JOUÉ");
            int size = warning.Length > LongWarning ? 16 : 20; // étape 158 : un nom long sortait du bouton
            return $"<size={size}>{warning}</size>\n<size=17>({{Tactical/EndTurn}}) : finir quand même</size>";
        }
    }
}
