using System;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Soldat soumis au Nish'ta (étape 119) : il n'obéit plus au joueur et tire sur ses camarades pendant le tour ennemi
    /// (EnemyTurnController.Puppets). Il retrouve ses esprits :
    /// - quand le prêtre est éliminé ou capturé ;
    /// - quand un camarade le secoue, ou l'électrise d'un tir de zat'nik'tel (NishtaInteraction) ;
    /// - au bout de quelques tours, ou s'il ne reste personne d'autre debout.
    /// Il est ensuite immunisé jusqu'à la fin de la mission. Ajouté au soldat la première fois ; l'affichage est dans NishtaView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitNishta : MonoBehaviour
    {
        /// <summary>Points d'action d'un soldat qui revient à lui pendant le tour du joueur.</summary>
        public const int PointsWhenFreed = 1;

        private Unit unit;
        private TurnManager turns;
        private UnitActionPoints points;
        private Unit priest;
        private int lastTurn;

        /// <summary>Un soldat passe sous contrôle (vrai) ou revient à lui (faux).</summary>
        public static event Action<UnitNishta, bool> Switched;

        public Unit Unit => unit != null ? unit : unit = GetComponent<Unit>();

        public bool IsActive => Unit.IsControlled;

        /// <summary>Le prêtre qui le contrôle (null : aucun).</summary>
        public Unit Priest => IsActive ? priest : null;

        /// <summary>Dernier tour où il joue pour l'ennemi (0 : libre).</summary>
        internal int LastTurn => IsActive ? lastTurn : 0;

        /// <summary>Déjà libéré pendant cette mission.</summary>
        internal bool HasRecovered { get; private set; }

        /// <summary>Tours ennemis pendant lesquels il va encore jouer pour l'ennemi.</summary>
        public int TurnsLeft => IsActive ? Mathf.Max(1, lastTurn - Turn + (IsEnemyPhase ? 0 : 1)) : 0;

        private bool IsEnemyPhase => turns != null && turns.Phase == TurnPhase.Enemy;

        private int Turn => turns != null ? turns.TurnNumber : 1;

        public static bool IsImmune(Unit soldier) => soldier != null && soldier.TryGetComponent(out UnitNishta state) && state.HasRecovered;

        /// <summary>Le prêtre prend le contrôle de ce soldat pour ce nombre de tours ennemis, à partir du prochain.</summary>
        public static UnitNishta Take(Unit soldier, Unit priest, int duration)
        {
            UnitNishta state = GetOrAdd(soldier);
            state.Begin(priest, state.Turn + Mathf.Max(1, duration) - (state.IsEnemyPhase ? 0 : 1)); // ce tour ennemi-ci est déjà joué
            if (soldier.TryGetComponent(out UnitOverwatch overwatch) && overwatch.IsActive)
            {
                overwatch.End();
            }
            if (soldier.TryGetComponent(out UnitHunker hunker) && hunker.IsActive)
            {
                hunker.End();
            }
            if (soldier.TryGetComponent(out UnitVeil veil))
            {
                veil.Drop(); // étape 118 : il ne se cache plus de ses nouveaux maîtres
            }
            Debug.Log($"[UnitNishta] {soldier.DisplayName} est sous l'emprise du Nish'ta, {duration} tour(s).", soldier);
            Switched?.Invoke(state, true);
            return state;
        }

        /// <summary>Reprise d'une mission sauvegardée (étape 55).</summary>
        internal static void Restore(Unit soldier, int savedLastTurn, Unit savedPriest, bool recovered)
        {
            if (savedLastTurn <= 0 && !recovered)
            {
                return;
            }
            UnitNishta state = GetOrAdd(soldier);
            state.HasRecovered = recovered;
            if (savedLastTurn > 0)
            {
                state.Begin(savedPriest, savedLastTurn);
                Switched?.Invoke(state, true);
            }
        }

        private static UnitNishta GetOrAdd(Unit soldier)
        {
            return soldier.TryGetComponent(out UnitNishta state) ? state : soldier.gameObject.AddComponent<UnitNishta>();
        }

        /// <summary>Il revient à lui. Libéré pendant le tour du joueur, il est encore étourdi : une seule action. Au début d'un tour, il les a toutes.</summary>
        public void Release(bool isDazed = true)
        {
            if (!IsActive)
            {
                return;
            }
            StopWatchingPriest();
            HasRecovered = true;
            if (isDazed && points != null && points.Current > PointsWhenFreed)
            {
                points.RestoreState(PointsWhenFreed);
            }
            Debug.Log($"[UnitNishta] {Unit.DisplayName} n'est plus sous l'emprise du Nish'ta.", this);
            Unit.SetControlled(false);
            Switched?.Invoke(this, false);
        }

        private void Begin(Unit controller, int until)
        {
            StopWatchingPriest();
            priest = controller;
            lastTurn = until;
            if (priest != null)
            {
                priest.Eliminated += OnPriestLost;
            }
            Unit.SetControlled(true);
        }

        private void Awake()
        {
            turns = FindAnyObjectByType<TurnManager>();
            points = GetComponent<UnitActionPoints>();
        }

        private void OnEnable()
        {
            if (turns != null)
            {
                turns.TurnStarted += OnTurnStarted;
            }
            Unit.DownedChanged += OnFallen;
            Unit.Eliminated += OnFallen;
        }

        private void OnDisable()
        {
            if (turns != null)
            {
                turns.TurnStarted -= OnTurnStarted;
            }
            Unit.DownedChanged -= OnFallen;
            Unit.Eliminated -= OnFallen;
            StopWatchingPriest();
        }

        private void StopWatchingPriest()
        {
            if (priest != null)
            {
                priest.Eliminated -= OnPriestLost;
            }
            priest = null;
        }

        private void OnPriestLost(Unit lost) => Release();

        /// <summary>À terre ou mort : il n'obéit plus à personne.</summary>
        private void OnFallen(Unit fallen)
        {
            if (fallen.IsDowned || fallen.IsEliminated)
            {
                Release();
            }
        }

        private void OnTurnStarted(int turn)
        {
            if (IsActive && (turn > lastTurn || !HasFreeComrade()))
            {
                Release(false);
            }
        }

        /// <summary>Vrai s'il reste un camarade que le joueur peut encore commander.</summary>
        private bool HasFreeComrade()
        {
            foreach (Unit other in FindObjectsByType<Unit>())
            {
                if (other != Unit && other.Team == Unit.Team && TargetFinder.IsInPlay(other))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
