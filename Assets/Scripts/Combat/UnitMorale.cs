using System;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Moral d'un personnage (étape 66), placé sur chaque soldat et chaque ennemi. Quand il tombe, chaque camarade proche risque
    /// d'être « secoué » (MoraleRules) : un point d'action en moins à son prochain tour, et un malus de visée jusqu'à la fin de ce tour.
    /// Ne se cumule pas ; jamais secoués : les super-soldats, les chefs uniques, et le binôme de celui qui tombe (il se bat pour lui).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitMorale : MonoBehaviour, IUnitStatus
    {
        private const string LogPrefix = "[UnitMorale] ";

        /// <summary>Nom de l'état et du malus dans le détail d'un tir.</summary>
        public const string Label = "Secoué";

        [Tooltip("Réglages communs (Assets/Data/Soldiers/MoraleSettings.asset). Vide : ce personnage n'est jamais secoué.")]
        [SerializeField] private MoraleSettings settings;

        // Même mécanique que « assommé » (étape 38) : attend la prochaine phase de son camp, la subit, puis se termine.
        private readonly StunState state = new StunState();
        private TurnManager turnManager;
        private Health health;
        private Unit unit;
        private bool pendingSpend;

        public event Action<IUnitStatus> StatusChanged;

        /// <summary>Un personnage vient d'être secoué (texte flottant).</summary>
        public static event Action<Unit> Shaken;

        public MoraleSettings Settings => settings;
        public Unit Unit => unit != null ? unit : unit = GetComponent<Unit>();
        public bool IsActive => state.IsStunned && TargetFinder.IsInPlay(Unit);

        /// <summary>Réglages appliqués par les outils d'éditeur (prefabs) et les tests.</summary>
        public void Configure(MoraleSettings moraleSettings) => settings = moraleSettings;

        /// <summary>Malus de visée d'un tireur secoué (0 : aucun).</summary>
        public static int GetAimPenalty(Unit shooter)
        {
            return shooter != null && shooter.TryGetComponent(out UnitMorale morale) && morale.IsActive && morale.settings != null
                ? morale.settings.AimPenalty : 0;
        }

        /// <summary>Ligne de la fenêtre de détail (F1) ; vide s'il n'est pas secoué.</summary>
        public static string Format(Unit owner)
        {
            if (owner == null || !owner.TryGetComponent(out UnitMorale morale) || !morale.IsActive || morale.settings == null)
            {
                return string.Empty;
            }
            string aim = morale.settings.AimPenalty > 0 ? $"−{morale.settings.AimPenalty} en visée" : string.Empty;
            string points = morale.state.IsPending && morale.settings.LostActionPoints > 0
                ? $"{morale.settings.LostActionPoints} action de moins à son prochain tour" : string.Empty;
            return Label + " : " + points + (points.Length > 0 && aim.Length > 0 ? ", " : string.Empty) + aim;
        }

        /// <summary>État enregistré avec la mission (étape 55).</summary>
        internal bool SavedPending => state.IsPending;
        internal bool SavedActive => state.IsSkippingPhase;

        internal void RestoreState(bool pending, bool active)
        {
            pendingSpend = false; // les points d'action enregistrés en tiennent déjà compte
            state.Restore(pending, active);
            StatusChanged?.Invoke(this);
        }

        /// <summary>Secoue le personnage. Retourne faux s'il l'est déjà ou s'il est hors jeu.</summary>
        public bool TryShake()
        {
            if (settings == null || state.IsStunned || !TargetFinder.IsInPlay(Unit))
            {
                return false;
            }
            state.Stun();
            Debug.Log(LogPrefix + $"{Unit.DisplayName} est secoué par la chute d'un camarade.", this);
            StatusChanged?.Invoke(this);
            Shaken?.Invoke(Unit);
            return true;
        }

        private void Awake()
        {
            turnManager = FindAnyObjectByType<TurnManager>();
            health = GetComponent<Health>();
        }

        private void OnEnable()
        {
            if (turnManager != null)
            {
                turnManager.TurnStarted += OnTurnStarted;
                turnManager.PhaseChanged += OnPhaseChanged;
            }
            if (health != null)
            {
                health.Died += OnFell;
            }
        }

        private void OnDisable()
        {
            if (turnManager != null)
            {
                turnManager.TurnStarted -= OnTurnStarted;
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
            if (health != null)
            {
                health.Died -= OnFell;
            }
        }

        /// <summary>Ce personnage tombe : les camarades proches risquent d'être secoués.</summary>
        private void OnFell(Health fallen)
        {
            if (state.Clear())
            {
                StatusChanged?.Invoke(this);
            }
            if (settings == null || !settings.Enabled || Unit.IsCaptive || Unit.IsVehicle)
            {
                return;
            }
            var map = FindAnyObjectByType<MissionMapBuilder>();
            int seed = map != null ? map.Seed : 0;
            int turn = turnManager != null ? turnManager.TurnNumber : 0;
            foreach (UnitMorale witness in FindObjectsByType<UnitMorale>())
            {
                if (witness != this && witness.GetChance(Unit) > MoraleRules.Roll(seed, turn, Unit.DisplayName, witness.Unit.DisplayName))
                {
                    witness.TryShake();
                }
            }
        }

        /// <summary>Chance que ce personnage soit secoué par la chute d'un camarade (0 : trop loin, autre camp, insensible).</summary>
        internal int GetChance(Unit fallen)
        {
            if (settings == null || Unit.IsVehicle || fallen.Team != Unit.Team || !TargetFinder.IsInPlay(Unit)
                || !UnitEnemyType.IsWithinRadius(fallen.GridPosition, Unit.GridPosition, settings.Radius))
            {
                return 0;
            }
            bool isPartner = TryGetComponent(out UnitBond bond) && bond.Partner == fallen;
            EnemyTypeData fallenType = UnitEnemyType.GetData(fallen);
            int chance = MoraleRules.GetChance(settings, Unit.Team, TryGetComponent(out UnitRank rank) ? rank.Rank : 0,
                fallenType != null && fallenType.AuraAimBonus > 0, isPartner || UnitStun.IsImmuneByNature(Unit)
                || Skills.UnitPerks.Get(this, Skills.PerkType.ClearMind) > 0); // antidote (étape 120)
            return chance <= 0 ? 0 : Mathf.Clamp(chance + UnitFatigue.GetShakenBonus(this) + UnitTrauma.GetShakenBonus(this), 0, 100); // étapes 86 et 96
        }

        // Tour du joueur : les points d'action sont remplis par le même événement, on retire donc le point perdu à la fin de l'image.
        private void OnTurnStarted(int turnNumber) => OnPhaseStarted(UnitTeam.Player, true);

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Enemy)
            {
                OnPhaseStarted(UnitTeam.Enemy, false);
            }
        }

        private void OnPhaseStarted(UnitTeam phaseTeam, bool spendLater)
        {
            switch (state.OnPhaseStarted(phaseTeam == Unit.Team))
            {
                case StunPhaseEffect.LoseTurn:
                    pendingSpend = spendLater;
                    if (!spendLater)
                    {
                        SpendLostPoints();
                    }
                    break;
                case StunPhaseEffect.WakeUp:
                    StatusChanged?.Invoke(this);
                    break;
            }
        }

        private void LateUpdate()
        {
            if (pendingSpend)
            {
                pendingSpend = false;
                SpendLostPoints();
            }
        }

        private void SpendLostPoints()
        {
            if (settings != null && TryGetComponent(out UnitActionPoints points))
            {
                points.TrySpend(Mathf.Min(settings.LostActionPoints, points.Current));
            }
        }
    }
}
