using System;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// État « à l'abri » d'un soldat, placé sur chaque soldat (GameDesign, section « Couverture avancée ») :
    /// sa couverture compte un cran de plus face aux tireurs qu'elle couvre.
    /// Il se termine au début du tour suivant du joueur, ou si le soldat est éliminé.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitHunker : MonoBehaviour, IUnitStatus
    {
        [Tooltip("Gestionnaire des tours (fin de l'abri au début du tour du joueur). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Réglages de l'abri (malus pour les tireurs). Si vide, valeur par défaut (20).")]
        [SerializeField] private HunkerSettings settings;

        private Unit unit;

        /// <summary>Prévient que l'abri a commencé ou s'est terminé.</summary>
        public event Action<UnitHunker> Changed;

        /// <summary>Même avertissement que Changed, pour les affichages communs à tous les états (IUnitStatus).</summary>
        public event Action<IUnitStatus> StatusChanged;

        public bool IsActive { get; private set; }

        /// <summary>Malus supplémentaire pour les tireurs face auxquels ce soldat à l'abri est couvert.</summary>
        public int DefenseBonus => settings != null ? settings.DefenseBonus : HitChanceCalculator.HunkerBonus;

        /// <summary>Fichier de réglages utilisé (null : valeur par défaut).</summary>
        public HunkerSettings Settings => settings;

        public Unit Unit => unit != null ? unit : GetComponent<Unit>();

        /// <summary>Réglage appliqué par les outils d'éditeur (prefab du soldat).</summary>
        public void Configure(HunkerSettings hunkerSettings)
        {
            settings = hunkerSettings;
        }

        /// <summary>Met le soldat à l'abri. Les points d'action sont dépensés par l'appelant.</summary>
        public void Activate()
        {
            if (IsActive)
            {
                return;
            }

            IsActive = true;
            Changed?.Invoke(this);
            StatusChanged?.Invoke(this);
        }

        /// <summary>Termine l'abri (début du tour du joueur, élimination).</summary>
        public void End()
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            Changed?.Invoke(this);
            StatusChanged?.Invoke(this);
        }

        private void Awake()
        {
            unit = GetComponent<Unit>();
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
        }

        private void OnEnable()
        {
            if (unit != null)
            {
                unit.Eliminated += OnEliminated;
                unit.DownedChanged += OnDownedChanged;
            }
            if (turnManager != null)
            {
                turnManager.TurnStarted += OnTurnStarted;
            }
        }

        private void OnDisable()
        {
            if (unit != null)
            {
                unit.Eliminated -= OnEliminated;
                unit.DownedChanged -= OnDownedChanged;
            }
            if (turnManager != null)
            {
                turnManager.TurnStarted -= OnTurnStarted;
            }
        }

        private void OnTurnStarted(int turnNumber)
        {
            End();
        }

        /// <summary>Un soldat à terre (étape 33) ne garde ni sa vigilance ni son abri.</summary>
        private void OnDownedChanged(Unit changed)
        {
            if (changed.IsDowned)
            {
                OnEliminated(changed);
            }
        }

        private void OnEliminated(Unit eliminatedUnit)
        {
            End();
        }
    }
}
