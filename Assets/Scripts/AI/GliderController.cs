using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Planeur de la mort (étape 68), placé sur "EnemyForces". Une fois l'alerte donnée, il survole la zone :
    /// - au début d'une phase ennemie, une bande de terrain est marquée en rouge là où se trouvent les soldats ;
    /// - le joueur a tout son tour pour en sortir, ou entrer dans un bâtiment ;
    /// - à la phase ennemie suivante, le planeur mitraille la bande : dégâts aux soldats (il épargne les siens), couvertures détruites.
    /// Étape 99 : à son passage, les soldats en vigilance à ciel ouvert tirent d'abord ; abattu, il s'écrase et ne revient plus.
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

        /// <summary>Les soldats en vigilance viennent de lui tirer dessus (étape 99) : dégâts de la salve, points de coque restants.</summary>
        public event Action<int, int> FiredUpon;

        /// <summary>Le planeur s'est écrasé à cet endroit (étape 99).</summary>
        public event Action<Vector3> Crashed;

        /// <summary>Points de coque au départ, et ceux qu'il reste (étape 99).</summary>
        public int MaxHull { get; private set; } = 1;
        public int Hull => Mathf.Max(0, MaxHull - hullDamage);

        /// <summary>Vrai si l'escouade l'a abattu (étape 99).</summary>
        public bool IsShotDown { get; private set; }

        /// <summary>Matériaux tirés de son épave : naquadah (x), trinium (y).</summary>
        public Vector2Int Wreck { get; private set; }

        private int hullDamage;
        private int aimPenalty;
        private ShotController shots;

        /// <summary>Vrai entre l'annonce et le passage.</summary>
        public bool IsIncoming => schedule.IsIncoming;

        /// <summary>Bande marquée (valable si IsIncoming).</summary>
        public RectInt Strip { get; private set; }

        /// <summary>Passages pas encore faits.</summary>
        public int PassesLeft => IsShotDown ? 0 : schedule.WavesLeft;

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

        /// <summary>Étape 99 : solidité du planeur de cette mission, malus pour le toucher, matériaux de son épave.</summary>
        public void SetHull(int points, int shotPenalty, Vector2Int wreckMaterials)
        {
            MaxHull = Mathf.Max(1, points);
            aimPenalty = shotPenalty;
            Wreck = wreckMaterials;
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
                random = random.State,
                hullDamage = hullDamage,
                shotDown = IsShotDown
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
            hullDamage = saved.hullDamage;
            IsShotDown = saved.shotDown;
            if (saved.incoming)
            {
                Mark(saved.strip);
            }
        }

        private void Awake()
        {
            awareness = GetComponent<EnemyAwareness>();
            cameraController = FindAnyObjectByType<CameraController>();
            shots = FindAnyObjectByType<ShotController>();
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
                if (TargetFinder.IsInPlay(soldier) && !UnitVeil.IsVeiled(soldier) && !IsCovered(grid, soldier.GridPosition.X, soldier.GridPosition.Z))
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
                yield return view.PlayPass(impacts, FireAtGlider, Hit, position => Crashed?.Invoke(position));
            }
            else if (!FireAtGlider(impacts[0] + Vector3.up * FallbackAltitude))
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

        /// <summary>
        /// Étape 99 : juste avant qu'il n'ouvre le feu, chaque soldat en vigilance à ciel ouvert lui tire dessus une fois. Vrai s'il est abattu : il ne
        /// mitraille pas la bande et ne reviendra plus.
        /// </summary>
        private bool FireAtGlider(Vector3 position)
        {
            int volley = 0;
            bool fired = false;
            foreach (Unit soldier in awareness.Soldiers)
            {
                if (IsShotDown || !CanFireAtGlider(soldier))
                {
                    continue;
                }
                int damageDone = shots.FireAtFlyer(soldier, position, GetHitChance(soldier));
                if (damageDone < 0)
                {
                    continue;
                }
                soldier.GetComponent<UnitOverwatch>().End(); // un seul tir de réaction par vigilance
                fired = true;
                volley += damageDone;
                hullDamage += damageDone;
                IsShotDown = Hull == 0;
            }
            if (fired)
            {
                Debug.Log(LogPrefix + $"Tirs sur le planeur : {volley} dégâts, coque {Hull}/{MaxHull}{(IsShotDown ? ", abattu" : string.Empty)}.", this);
                FiredUpon?.Invoke(volley, Hull);
            }
            return IsShotDown;
        }

        /// <summary>
        /// Vrai si ce soldat tirera sur le planeur à son passage (étape 99) : en vigilance, à ciel ouvert (un toit praticable en fait partie), avec une
        /// munition, à portée de la bande. Un zat'nik'tel ne peut rien contre une coque.
        /// </summary>
        internal bool CanFireAtGlider(Unit soldier)
        {
            TacticalGrid grid = awareness != null ? awareness.Grid : null;
            if (grid == null || shots == null || !TargetFinder.IsInPlay(soldier) || !UnitAmmo.HasAmmo(soldier)
                || !soldier.TryGetComponent(out UnitOverwatch overwatch) || !overwatch.IsActive
                || !soldier.TryGetComponent(out Combatant combatant) || combatant.Weapon == null || combatant.Weapon.StunsTarget)
            {
                return false;
            }
            GridPosition cell = soldier.GridPosition;
            bool isOutside = cell.Level > 0 ? !RoofSection.IsSheltered(cell) : !IsCovered(grid, cell.X, cell.Z); // étape 146 : l'étage d'une maison a un toit
            return isOutside && GliderRules.GetDistance(Strip, cell.X, cell.Z) <= combatant.ShotRangeInCells;
        }

        /// <summary>Chance de ce soldat de toucher le planeur : la Discipline du Soldat y sert comme pour tout tir de réaction.</summary>
        internal int GetHitChance(Unit soldier)
        {
            var combatant = soldier.GetComponent<Combatant>();
            return GliderRules.GetHitChance(combatant.Aim, combatant.Weapon.AimModifier,
                PassiveRules.GetReactionPenalty(soldier, OverwatchRules.ReactionShotPenalty), aimPenalty,
                UnitMorale.GetAimPenalty(soldier) + UnitFatigue.GetAimPenalty(soldier, out _));
        }

        private const float FallbackAltitude = 11f;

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
        internal static bool IsCovered(TacticalGrid grid, int x, int z)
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

        internal static Vector3 GetCenter(TacticalGrid grid, RectInt area)
        {
            var cell = new GridPosition(area.xMin + area.width / 2, area.yMin + area.height / 2);
            return grid.IsInside(cell) ? grid.GridToWorld(cell) : grid.GetFlatCellCenter(cell);
        }
    }
}
