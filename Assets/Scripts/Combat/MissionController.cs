using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Fin de mission, placé sur l'objet "Mission". Surveille les éliminations (événement Died de chaque personnage) :
    /// victoire quand tous les ennemis sont éliminés, défaite quand toute l'escouade l'est (MissionRules).
    /// Les tours s'arrêtent aussitôt ; MissionEnded est annoncé après un court délai, le temps de voir la chute.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionController : MonoBehaviour
    {
        private const string LogPrefix = "[MissionController] ";

        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Délai avant d'afficher le résultat, en secondes.")]
        [SerializeField, Min(0f)] private float resultDelay = 1.5f;

        private readonly List<Health> players = new List<Health>();
        private readonly List<Health> enemies = new List<Health>();
        private float resultTimeLeft = -1f;

        /// <summary>Prévient que la mission est terminée (victoire ou défaite).</summary>
        public event Action<MissionOutcome> MissionEnded;

        public MissionOutcome Outcome { get; private set; } = MissionOutcome.InProgress;

        /// <summary>Réglage appliqué par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns)
        {
            turnManager = turns;
        }

        private void Awake()
        {
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
        }

        private void Start()
        {
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (!unit.TryGetComponent(out Health health))
                {
                    continue;
                }

                (unit.Team == UnitTeam.Enemy ? enemies : players).Add(health);
                health.Died += OnUnitDied;
            }
            Debug.Log(LogPrefix + $"Mission : {players.Count} soldats contre {enemies.Count} ennemis.", this);
        }

        private void OnDestroy()
        {
            foreach (Health health in players) if (health != null) health.Died -= OnUnitDied;
            foreach (Health health in enemies) if (health != null) health.Died -= OnUnitDied;
        }

        private void Update()
        {
            if (resultTimeLeft < 0f)
            {
                return;
            }

            resultTimeLeft -= Time.deltaTime;
            if (resultTimeLeft < 0f)
            {
                MissionEnded?.Invoke(Outcome);
            }
        }

        private void OnUnitDied(Health health)
        {
            if (Outcome != MissionOutcome.InProgress)
            {
                return;
            }

            Outcome = MissionRules.Evaluate(CountAlive(players), CountAlive(enemies));
            if (Outcome == MissionOutcome.InProgress)
            {
                return;
            }

            Debug.Log(LogPrefix + (Outcome == MissionOutcome.Victory ? "Victoire !" : "Défaite."), this);
            if (turnManager != null)
            {
                turnManager.EndMission();
            }
            resultTimeLeft = resultDelay;
        }

        private static int CountAlive(List<Health> team)
        {
            int alive = 0;
            foreach (Health health in team)
            {
                if (health != null && !health.IsDead)
                {
                    alive++;
                }
            }
            return alive;
        }
    }
}
