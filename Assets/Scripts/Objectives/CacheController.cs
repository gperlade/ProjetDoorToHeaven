using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Caches ennemies de la mission (étape 71), créé par MissionMapBuilder : prises par les soldats, évacuées par l'ennemi à la fin de
    /// leur dernier tour. Les matériaux pris rentrent avec l'escouade (CampaignMissionBridge).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CacheController : MonoBehaviour
    {
        private const string LogPrefix = "[CacheController] ";

        private readonly List<MissionCache> caches = new List<MissionCache>();
        private TurnManager turns;
        private GridManager gridManager;

        /// <summary>L'état a changé (l'interface se met à jour).</summary>
        public event Action Changed;

        /// <summary>Un soldat vient de prendre une cache.</summary>
        public static event Action<MissionCache, Unit> Taken;

        /// <summary>L'ennemi vient d'évacuer une cache.</summary>
        public static event Action<MissionCache> Evacuated;

        public IReadOnlyList<MissionCache> Caches => caches;
        public TacticalGrid Grid => gridManager != null ? gridManager.Grid : null;

        /// <summary>Caches encore à prendre.</summary>
        public int Remaining
        {
            get
            {
                int count = 0;
                for (int i = 0; i < caches.Count; i++)
                {
                    count += caches[i].IsAvailable ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>Tours avant la prochaine évacuation, celui en cours compris (0 : plus de cache).</summary>
        public int NextTurnsLeft
        {
            get
            {
                int best = 0;
                int turn = turns != null ? Mathf.Max(1, turns.TurnNumber) : 1;
                for (int i = 0; i < caches.Count; i++)
                {
                    int left = caches[i].TurnLimit - turn + 1;
                    if (caches[i].IsAvailable && (best == 0 || left < best))
                    {
                        best = Mathf.Max(1, left);
                    }
                }
                return best;
            }
        }

        public void Initialize(TurnManager turnManager, GridManager grid)
        {
            turns = turnManager;
            gridManager = grid;
            if (turns != null)
            {
                turns.PhaseChanged += OnPhaseChanged;
            }
        }

        public void Add(MissionCache cache, GridPosition cell, int turnLimit, (int naquadah, int trinium) content)
        {
            cache.Setup(this, cell, turnLimit, content);
            caches.Add(cache);
        }

        /// <summary>
        /// Matériaux rapportés. zoneSecured : tous les ennemis sont éliminés avant l'évacuation, personne n'emportera les caches restantes.
        /// </summary>
        public (int naquadah, int trinium) GetHaul(bool zoneSecured)
        {
            int naquadah = 0, trinium = 0;
            for (int i = 0; i < caches.Count; i++)
            {
                if (caches[i].IsTaken || (zoneSecured && caches[i].IsAvailable))
                {
                    naquadah += caches[i].Naquadah;
                    trinium += caches[i].Trinium;
                }
            }
            return (naquadah, trinium);
        }

        internal void Take(MissionCache cache, Unit unit)
        {
            if (!cache.IsAvailable)
            {
                return;
            }
            cache.Remove(true);
            Debug.Log(LogPrefix + $"{unit.DisplayName} prend une cache : {CampaignMaterials.Format(cache.Naquadah, cache.Trinium)}.", this);
            Taken?.Invoke(cache, unit);
            Changed?.Invoke();
        }

        internal void Capture(List<CacheSnapshot> saved)
        {
            saved.Clear();
            for (int i = 0; i < caches.Count; i++)
            {
                saved.Add(new CacheSnapshot { taken = caches[i].IsTaken, lost = caches[i].IsLost });
            }
        }

        internal void RestoreState(List<CacheSnapshot> saved)
        {
            for (int i = 0; saved != null && i < saved.Count && i < caches.Count; i++)
            {
                if (saved[i].taken || saved[i].lost)
                {
                    caches[i].Remove(saved[i].taken);
                }
            }
            Changed?.Invoke();
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Enemy)
            {
                for (int i = 0; i < caches.Count; i++)
                {
                    if (caches[i].IsAvailable && turns.TurnNumber >= caches[i].TurnLimit)
                    {
                        caches[i].Remove(false);
                        Debug.Log(LogPrefix + $"Cache évacuée en {caches[i].Cell}.", this);
                        Evacuated?.Invoke(caches[i]);
                    }
                }
            }
            Changed?.Invoke();
        }

        private void OnDestroy()
        {
            if (turns != null)
            {
                turns.PhaseChanged -= OnPhaseChanged;
            }
        }
    }
}
