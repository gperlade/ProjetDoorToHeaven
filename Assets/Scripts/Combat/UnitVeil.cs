using System;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Voile pris à un Ashrak (étape 118), allumé par le soldat qui le porte à la place d'une grenade. Même règle que pour l'Ashrak lui-même :
    /// - à plus de RevealRadius cases, aucun ennemi ne le voit : ni tir, ni vigilance, ni alerte. Seul un Ashrak connaît sa propre technologie ;
    /// - il dure quelques tours, tour ennemi compris ;
    /// - il tombe dès que le soldat attaque ou qu'il est blessé. Son premier tir compte comme une embuscade.
    /// Ajouté au soldat quand il l'allume ; l'affichage est dans VeilView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitVeil : MonoBehaviour, IUnitStatus
    {
        /// <summary>Distance, en cases, à laquelle un ennemi devine le soldat voilé.</summary>
        public const int RevealRadius = UnitCloak.RevealRadius;

        private int lastTurn;
        private Unit unit;
        private TurnManager turns;
        private Health health;
        private ShotController shots;
        private MeleeController melee;
        private SkillController skills;

        public event Action<IUnitStatus> StatusChanged;

        /// <summary>Un voile s'allume (vrai) ou s'éteint (faux).</summary>
        public static event Action<UnitVeil, bool> Switched;

        public Unit Unit => unit != null ? unit : unit = GetComponent<Unit>();

        public bool IsActive { get; private set; }

        /// <summary>Dernier tour où il fonctionne, tour ennemi compris.</summary>
        internal int LastTurn => IsActive ? lastTurn : 0;

        /// <summary>Tours restants, celui-ci compris.</summary>
        public int TurnsLeft => IsActive ? Mathf.Max(0, lastTurn - Turn + 1) : 0;

        private int Turn => turns != null ? turns.TurnNumber : 1;

        /// <summary>Vrai si ce personnage est voilé.</summary>
        public static bool IsVeiled(Component target)
        {
            return target != null && target.TryGetComponent(out UnitVeil veil) && veil.IsActive;
        }

        /// <summary>Vrai si ce personnage est voilé et trop loin de cette case pour qu'on le devine.</summary>
        public static bool Hides(Unit target, GridPosition observerCell)
        {
            return target != null && Hides(target, target.GridPosition, observerCell);
        }

        /// <summary>Même question pour un soldat en chemin ou qui voudrait aller sur targetCell.</summary>
        public static bool Hides(Component target, GridPosition targetCell, GridPosition observerCell)
        {
            return IsVeiled(target) && !IsWithinReveal(targetCell, observerCell);
        }

        /// <summary>Distance à vol d'oiseau, comme pour la vue (public pour les tests).</summary>
        public static bool IsWithinReveal(GridPosition targetCell, GridPosition observerCell)
        {
            int dx = targetCell.X - observerCell.X;
            int dz = targetCell.Z - observerCell.Z;
            return dx * dx + dz * dz <= RevealRadius * RevealRadius;
        }

        /// <summary>Allume le voile de ce soldat pour ce nombre de tours, celui-ci compris.</summary>
        public static UnitVeil Raise(Unit soldier, int duration)
        {
            UnitVeil veil = GetOrAdd(soldier);
            veil.Switch(true, veil.Turn + Mathf.Max(1, duration) - 1);
            return veil;
        }

        /// <summary>Reprise d'une mission sauvegardée (étape 55).</summary>
        internal static void Restore(Unit soldier, int savedLastTurn)
        {
            if (savedLastTurn > 0)
            {
                GetOrAdd(soldier).Switch(true, savedLastTurn);
            }
        }

        private static UnitVeil GetOrAdd(Unit soldier)
        {
            return soldier.TryGetComponent(out UnitVeil veil) ? veil : soldier.gameObject.AddComponent<UnitVeil>();
        }

        /// <summary>Le voile s'éteint.</summary>
        public void Drop() => Switch(false, 0);

        private void Switch(bool on, int until)
        {
            lastTurn = until;
            if (IsActive == on)
            {
                return;
            }
            IsActive = on;
            Debug.Log($"[UnitVeil] {Unit.DisplayName} : voile {(on ? "allumé, " + TurnsLeft + " tour(s)" : "éteint")}.", this);
            StatusChanged?.Invoke(this);
            Switched?.Invoke(this, on);
        }

        private void Awake()
        {
            turns = FindAnyObjectByType<TurnManager>();
            shots = FindAnyObjectByType<ShotController>();
            melee = FindAnyObjectByType<MeleeController>();
            skills = FindAnyObjectByType<SkillController>();
            health = GetComponent<Health>();
        }

        private void OnEnable()
        {
            if (turns != null)
            {
                turns.TurnStarted += OnTurnStarted;
            }
            if (health != null)
            {
                health.Damaged += OnDamaged;
            }
            if (shots != null)
            {
                shots.ShotResolved += OnAttack;
                shots.CoverShot += OnCoverShot;
            }
            if (melee != null)
            {
                melee.Struck += OnAttack;
            }
            if (skills != null)
            {
                skills.SkillUsed += OnSkillUsed;
            }
        }

        private void OnDisable()
        {
            if (turns != null)
            {
                turns.TurnStarted -= OnTurnStarted;
            }
            if (health != null)
            {
                health.Damaged -= OnDamaged;
            }
            if (shots != null)
            {
                shots.ShotResolved -= OnAttack;
                shots.CoverShot -= OnCoverShot;
            }
            if (melee != null)
            {
                melee.Struck -= OnAttack;
            }
            if (skills != null)
            {
                skills.SkillUsed -= OnSkillUsed;
            }
        }

        private void OnTurnStarted(int turn)
        {
            if (IsActive && TurnsLeft <= 0)
            {
                Drop();
            }
            else if (IsActive)
            {
                StatusChanged?.Invoke(this); // le nombre de tours affiché change
            }
        }

        private void OnDamaged(Health target, int amount) => Drop();

        private void OnAttack(Unit attacker, Unit target, ShotResult result) => DropFor(attacker);

        private void OnCoverShot(Unit attacker, Vector3 position) => DropFor(attacker);

        /// <summary>Soigner un camarade ne trahit personne ; viser un ennemi, si.</summary>
        private void OnSkillUsed(Unit user, Unit target, SkillData skill, int effect)
        {
            if (target != null && target.Team != Unit.Team)
            {
                DropFor(user);
            }
        }

        private void DropFor(Unit attacker)
        {
            if (attacker == Unit)
            {
                Drop();
            }
        }
    }
}
