using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Planeur de la mort (étape 68), placé sur "EnemyForces". Une fois l'alerte donnée, il survole la zone :
    /// - au début d'une phase ennemie, une bande de terrain est marquée en rouge là où se trouvent les soldats ;
    /// - le joueur a tout son tour pour en sortir, ou entrer dans un bâtiment ;
    /// - à la phase ennemie suivante, le planeur mitraille la bande : dégâts aux soldats (il épargne les siens), couvertures détruites.
    /// Le choix de la bande est dans GliderRules, le calendrier dans ReinforcementSchedule, l'image dans GliderView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GliderController : MonoBehaviour
    {
        private const string LogPrefix = "[GliderController] ";

        [Tooltip("Zone rouge et planeur. Sans lui, les tirs tombent sans image.")]
        [SerializeField] private GliderView view;

        private ReinforcementSchedule schedule = new ReinforcementSchedule(0);
        private MapRandom random = new MapRandom(1);
        private int damage;
        private GrenadeThrower explosives;
        private EnemyAwareness awareness;
        private CameraController cameraController;
        private readonly HashSet<Vector2Int> zone = new HashSet<Vector2Int>();

        /// <summary>Prévient qu'une bande vient d'être marquée (vrai) ou que le planeur ouvre le feu (faux).</summary>
        public event Action<bool> Announced;

        /// <summary>Un tir touche le sol à cet endroit.</summary>
        public event Action<Vector3> ShotLanded;

        /// <summary>Vrai entre l'annonce et le passage.</summary>
        public bool IsIncoming => schedule.IsIncoming;

        /// <summary>Bande marquée (valable si IsIncoming).</summary>
        public RectInt Strip { get; private set; }

        /// <summary>Passages pas encore faits.</summary>
        public int PassesLeft => schedule.WavesLeft;

        /// <summary>Vrai si ce personnage serait touché : dans la bande, et pas dans un bâtiment ni sur son toit.</summary>
        public bool IsExposed(Unit unit)
        {
            return IsIncoming && unit != null && zone.Contains(new Vector2Int(unit.GridPosition.X, unit.GridPosition.Z));
        }

        /// <summary>Réglage appliqué par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GliderView gliderView)
        {
            view = gliderView;
        }

        /// <summary>Passages de cette mission (0 : pas de planeur), donnés au lancement par MissionMapBuilder.</summary>
        public void SetPasses(int count, int passDamage, int restTurns, int seed, GrenadeThrower thrower)
        {
            schedule = new ReinforcementSchedule(count, restTurns);
            damage = passDamage;
            random = new MapRandom(seed);
            explosives = thrower;
        }

        internal GliderSnapshot Capture()
        {
            return new GliderSnapshot
            {
                passCount = schedule.WaveCount,
                nextPass = schedule.NextWave,
                incoming = schedule.IsIncoming,
                restLeft = schedule.RestLeft,
                strip = Strip,
                random = random.State
            };
        }

        internal void RestoreState(GliderSnapshot saved)
        {
            if (saved == null || saved.random == 0)
            {
                return; // sauvegarde d'avant l'étape 68 : le calendrier du départ reste valable
            }
            schedule.Restore(saved.passCount, saved.nextPass, saved.incoming, saved.restLeft);
            random.State = saved.random;
            if (saved.incoming)
            {
                Mark(saved.strip);
            }
        }

        private void Awake()
        {
            awareness = GetComponent<EnemyAwareness>();
            cameraController = FindAnyObjectByType<CameraController>();
        }

        /// <summary>Début de la phase ennemie : marque une bande, ou la mitraille. À utiliser avec « yield return ».</summary>
        public IEnumerator PlayPhaseStart(EnemyBehaviorData behavior)
        {
            TacticalGrid grid = awareness != null ? awareness.Grid : null;
            if (grid == null || PassesLeft == 0)
            {
                yield break;
            }
            switch (schedule.Advance(awareness.IsAlerted))
            {
                case ReinforcementStep.Announce:
                    yield return Announce(grid, behavior);
                    break;
                case ReinforcementStep.Arrive:
                    yield return Strike(grid, behavior);
                    break;
            }
        }

        private IEnumerator Announce(TacticalGrid grid, EnemyBehaviorData behavior)
        {
            var exposed = new List<Vector2Int>();
            foreach (Unit soldier in awareness.Soldiers)
            {
                if (TargetFinder.IsInPlay(soldier) && !IsCovered(grid, soldier.GridPosition.X, soldier.GridPosition.Z))
                {
                    exposed.Add(new Vector2Int(soldier.GridPosition.X, soldier.GridPosition.Z));
                }
            }
            if (!GliderRules.TryChooseStrip(exposed, grid.Width, grid.Depth, random, out RectInt strip))
            {
                schedule.Postpone(); // tout le monde est à l'abri : il repassera
                yield break;
            }
            Mark(strip);
            Debug.Log(LogPrefix + $"Bande marquée : {strip}, {exposed.Count} soldat(s) exposé(s) sur la carte.", this);
            if (cameraController != null)
            {
                cameraController.FocusOn(GetCenter(grid, strip));
            }
            Announced?.Invoke(true);
            yield return new WaitForSeconds(behavior.DelayAfterFocus);
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
        }

        private void Mark(RectInt strip)
        {
            TacticalGrid grid = awareness != null ? awareness.Grid : null;
            if (grid == null)
            {
                return;
            }
            Strip = strip;
            zone.Clear();
            List<Vector2Int> cells = GliderRules.GetZone(strip, grid, (x, z) => IsCovered(grid, x, z));
            zone.UnionWith(cells);
            view?.ShowZone(grid, cells);
        }

        private IEnumerator Strike(TacticalGrid grid, EnemyBehaviorData behavior)
        {
            if (cameraController != null)
            {
                cameraController.FocusOn(GetCenter(grid, Strip));
            }
            Announced?.Invoke(false);
            yield return new WaitForSeconds(behavior.DelayAfterFocus);
            var impacts = new List<Vector3>();
            for (int shot = 0; shot < GliderRules.ShotCount; shot++)
            {
                impacts.Add(GetCenter(grid, GliderRules.GetShot(Strip, shot)));
            }
            if (view != null)
            {
                yield return view.PlayPass(impacts, Hit);
            }
            else
            {
                for (int shot = 0; shot < impacts.Count; shot++)
                {
                    Hit(shot, impacts[shot]);
                }
            }
            zone.Clear();
            view?.HideZone();
            yield return new WaitForSeconds(behavior.DelayAfterShot);
        }

        /// <summary>Un tir du passage touche le sol : mêmes règles qu'une explosion, mais seulement sur les soldats exposés de la bande.</summary>
        private void Hit(int shot, Vector3 position)
        {
            RectInt square = GliderRules.GetShot(Strip, shot);
            ShotLanded?.Invoke(position);
            if (explosives == null || !HasExposedCell(square))
            {
                return; // le tir s'écrase sur un toit
            }
            explosives.Strafe(new GridPosition(square.xMin + 1, square.yMin + 1), damage, 1, unit => unit.Team == UnitTeam.Player
                && zone.Contains(new Vector2Int(unit.GridPosition.X, unit.GridPosition.Z)));
        }

        private bool HasExposedCell(RectInt square)
        {
            foreach (Vector2Int cell in square.allPositionsWithin)
            {
                if (zone.Contains(cell))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Vrai si un toit (praticable ou non) couvre cette colonne.</summary>
        private static bool IsCovered(TacticalGrid grid, int x, int z)
        {
            if (grid.HasUpperLevel(x, z))
            {
                return true;
            }
            for (int i = 0; i < RoofSection.ActiveRoofs.Count; i++)
            {
                if (RoofSection.ActiveRoofs[i].Covers(x, z))
                {
                    return true;
                }
            }
            return false;
        }

        private static Vector3 GetCenter(TacticalGrid grid, RectInt area)
        {
            var cell = new GridPosition(area.xMin + area.width / 2, area.yMin + area.height / 2);
            return grid.IsInside(cell) ? grid.GridToWorld(cell) : grid.GetFlatCellCenter(cell);
        }
    }
}
