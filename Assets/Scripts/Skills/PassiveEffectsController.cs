using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Passifs qui agissent d'eux-mêmes, placé sur "Squad" : Symbiote (Jaffa) rend des points de vie au début
    /// de chaque tour du joueur, sans dépasser le maximum. Les autres passifs (Discipline, Gadgets, Observateur)
    /// sont lus directement par les systèmes concernés (PassiveRules).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelectionController))]
    public sealed class PassiveEffectsController : MonoBehaviour
    {
        private const string LogPrefix = "[PassiveEffectsController] ";

        [Tooltip("Gestionnaire des tours (début du tour du joueur). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private UnitSelectionController selection;

        /// <summary>Prévient qu'un passif vient d'agir : soldat, passif, effet obtenu (points de vie rendus).</summary>
        public event Action<Unit, PassiveData, int> PassiveTriggered;

        /// <summary>Réglage appliqué par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns)
        {
            turnManager = turns;
        }

        /// <summary>Applique les passifs de début de tour à l'escouade (appelé au début de chaque tour du joueur).</summary>
        public void ApplyTurnStartPassives(IReadOnlyList<Unit> squad)
        {
            for (int i = 0; i < squad.Count; i++)
            {
                Unit unit = squad[i];
                if (!TargetFinder.IsInPlay(unit))
                {
                    continue;
                }

                int healed = ApplyRegeneration(unit);
                if (healed > 0)
                {
                    PassiveData passive = PassiveRules.GetPassive(unit);
                    Debug.Log(LogPrefix + $"{passive.DisplayName} : {unit.DisplayName} récupère {healed} point(s) de vie.", this);
                    PassiveTriggered?.Invoke(unit, passive, healed);
                }
            }
        }

        /// <summary>Symbiote : soigne le personnage de sa régénération. Retourne les points rendus (0 sans ce passif ou sans blessure).</summary>
        internal static int ApplyRegeneration(Unit unit)
        {
            int regeneration = PassiveRules.GetRegeneration(unit);
            return regeneration > 0 && unit.TryGetComponent(out Health health) ? health.Heal(regeneration) : 0;
        }

        private void Awake()
        {
            selection = GetComponent<UnitSelectionController>();
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
        }

        private void OnEnable()
        {
            if (turnManager != null)
            {
                turnManager.TurnStarted += OnTurnStarted;
            }
        }

        private void OnDisable()
        {
            if (turnManager != null)
            {
                turnManager.TurnStarted -= OnTurnStarted;
            }
        }

        private void OnTurnStarted(int turnNumber)
        {
            ApplyTurnStartPassives(selection.Units);
        }
    }
}
