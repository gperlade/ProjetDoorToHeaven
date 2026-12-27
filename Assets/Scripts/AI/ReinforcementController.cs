using System;
using System.Collections;
using DoorToHeaven.CameraSystem;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Campaign;
using UnityEngine;
using DoorToHeaven.Vision;
using DoorToHeaven.Units;
using DoorToHeaven.Maps;
using DoorToHeaven.Grid;
using DoorToHeaven.Core;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Renforts ennemis par anneaux de transport (étape 43), placé sur "EnemyForces". Leurs personnages sont créés dès le début par
    /// MissionMapBuilder, « en réserve » : hors de la grille et hors du combat, donc connus de tous les systèmes.
    /// - Déclenchement : l'escouade tient son objectif (artefact pris, prisonnier libéré, charge posée), ou, pour une élimination,
    ///   l'alerte est donnée.
    /// - Au début de la phase ennemie suivante, les anneaux s'allument au sol : le joueur a un tour pour réagir.
    /// - À la phase ennemie d'après, la vague arrive, court se mettre à couvert (les soldats en vigilance peuvent tirer) et joue
    ///   normalement à partir du tour suivant.
    /// Défense de la base (étape 56) : les vagues entrent par la porte des étoiles (SetGate). Les chevrons s'allument un tour avant ;
    /// à l'ouverture, une grenade incapacitante assomme les soldats postés devant l'anneau.
    /// Monde envahi par les Réplicateurs (étape 85) : c'est la Mère qui les fabrique, à côté d'elle (SetSpawner). Détruite, elle n'en
    /// fabrique plus, même pas ceux qu'elle avait commencés.
    /// Le calendrier est dans ReinforcementSchedule, les choix dans ReinforcementRules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ReinforcementController : MonoBehaviour
    {
        private const string LogPrefix = "[ReinforcementController] ";

        [Tooltip("Effet des anneaux au sol et de l'arrivée. Sans lui, la vague apparaît directement.")]
        [SerializeField] private TransportRingsView rings;

        private readonly List<List<Unit>> waves = new List<List<Unit>>();
        private ReinforcementSchedule schedule = new ReinforcementSchedule(0);
        private readonly HashSet<Unit> justArrived = new HashSet<Unit>();
        private IReadOnlyList<Vector2Int> arrivalZone;
        private GridPosition? attackedCell;
        private Func<bool> triggerCondition;
        private bool isTriggered;
        private MapRandom random = new MapRandom(1);
        private EnemyAwareness awareness;
        private CameraController cameraController;
        private SquadVision vision;
        private TurnManager turnManager;
        private ReactionFireController reactionFire;

        // Étape 56 : arrivée par la porte au lieu des anneaux.
        private StargateView gate;
        private GrenadeThrower shockGrenade;
        private GridPosition gateSite;
        private int shockRadius;
        private Objectives.GateVortex vortex; // étape 142

        /// <summary>Vrai si les vagues entrent par la porte des étoiles (défense de la base).</summary>
        public bool UsesGate => gate != null;

        // Étape 85 : ennemi qui fabrique les vagues à côté de lui.
        private Unit spawner;

        /// <summary>Vrai si les vagues sont fabriquées par un ennemi (la Mère des Réplicateurs).</summary>
        public bool UsesSpawner => spawner != null;

        /// <summary>La Mère est détruite alors qu'elle pouvait encore fabriquer des Réplicateurs.</summary>
        public event Action SpawnerLost;

        /// <summary>Prévient que les anneaux viennent de s'allumer (vrai) ou qu'une vague arrive (faux), pour l'annonce.</summary>
        public event Action<bool> Announced;

        /// <summary>Vrai entre l'allumage des anneaux et l'arrivée de la vague.</summary>
        public bool IsIncoming => schedule.IsIncoming;

        /// <summary>Centre des anneaux de la vague annoncée (valable si IsIncoming).</summary>
        public GridPosition Site { get; private set; }

        /// <summary>Vagues prévues dans cette mission.</summary>
        public int WaveCount => waves.Count;

        /// <summary>Vagues pas encore arrivées.</summary>
        public int WavesLeft => schedule.WavesLeft;

        /// <summary>Vrai si cet ennemi est arrivé pendant cette phase ennemie : il ne joue qu'à partir de la suivante.</summary>
        public bool HasJustArrived(Unit enemy) => justArrived.Contains(enemy);

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TransportRingsView ringsView)
        {
            rings = ringsView;
        }

        /// <summary>
        /// Vagues de la mission, données au lancement par MissionMapBuilder (personnages en réserve).
        /// triggered : vrai dès que l'escouade a déclenché les renforts.
        /// restTurns et target (étape 49) : répit entre deux vagues, et case de l'objectif attaqué près duquel les anneaux se posent.
        /// </summary>
        public void SetWaves(List<List<Unit>> reserveWaves, IReadOnlyList<Vector2Int> arrivalCells, int seed, Func<bool> triggered,
            int restTurns = 1, GridPosition? target = null)
        {
            waves.Clear();
            waves.AddRange(reserveWaves);
            schedule = new ReinforcementSchedule(waves.Count, restTurns);
            arrivalZone = arrivalCells;
            attackedCell = target;
            random = new MapRandom(seed);
            triggerCondition = triggered;
            isTriggered = false;
            foreach (List<Unit> wave in waves)
            {
                foreach (Unit unit in wave)
                {
                    // Jamais vus avant leur arrivée : pas de silhouette « dernière position connue ».
                    if (unit.TryGetComponent(out UnitVisibility visibility))
                    {
                        visibility.SetVisible(false);
                    }
                }
            }
        }

        /// <summary>
        /// Défense de la base (étape 56) : les vagues passent la porte et arrivent autour de site. thrower : système d'explosion de la
        /// scène, pour la grenade incapacitante (radius : distance en cases autour de site).
        /// </summary>
        public void SetGate(StargateView gateView, GridPosition site, GrenadeThrower thrower, int radius)
        {
            gate = gateView;
            gateSite = site;
            shockGrenade = thrower;
            shockRadius = radius;
        }

        /// <summary>Vortex de la porte (étape 142) : il emporte ceux qui restent devant quand elle s'ouvre.</summary>
        internal void SetVortex(Objectives.GateVortex gateVortex)
        {
            vortex = gateVortex;
        }

        /// <summary>Réplicateurs (étape 85) : les vagues sont fabriquées par cet ennemi, là où il se trouve.</summary>
        public void SetSpawner(Unit mother)
        {
            spawner = mother;
            spawner.Eliminated += OnSpawnerEliminated;
        }

        private void OnSpawnerEliminated(Unit mother)
        {
            mother.Eliminated -= OnSpawnerEliminated;
            bool wasActive = schedule.WavesLeft > 0;
            for (int i = schedule.NextWave; i < waves.Count; i++)
            {
                CancelWave(waves[i]);
            }
            schedule.Cancel();
            schedule.Stop();
            if (wasActive)
            {
                Debug.Log(LogPrefix + $"{mother.DisplayName} est détruite : plus aucun Réplicateur ne sera fabriqué.", this);
                SpawnerLost?.Invoke();
            }
        }

        private void OnDestroy()
        {
            if (spawner != null)
            {
                spawner.Eliminated -= OnSpawnerEliminated;
            }
        }

        /// <summary>L'ennemi n'envoie plus personne : seule une vague déjà annoncée arrive encore (étape 49, générateur détruit).</summary>
        public void StopWaves()
        {
            for (int i = schedule.NextWave + (schedule.IsIncoming ? 1 : 0); i < waves.Count; i++)
            {
                CancelWave(waves[i]);
            }
            schedule.Stop();
        }

        /// <summary>La commande de l'iris a déjà servi (étape 72).</summary>
        public bool IsIrisUsed { get; private set; }

        /// <summary>Vrai si l'iris peut être fermé sur la vague annoncée.</summary>
        public bool CanCloseIris => UsesGate && !IsIrisUsed && schedule.IsIncoming;

        /// <summary>Ferme l'iris (étape 72) : la vague annoncée s'écrase dessus et ne compte plus. Une fois par mission.</summary>
        public bool CloseIris()
        {
            if (!CanCloseIris)
            {
                return false;
            }
            List<Unit> blocked = waves[schedule.NextWave];
            schedule.Block();
            CancelWave(blocked);
            IsIrisUsed = true;
            gate.CloseIris();
            Debug.Log(LogPrefix + $"L'iris se ferme : {blocked.Count} ennemi(s) arrêté(s).", this);
            return true;
        }

        /// <summary>Calendrier des vagues, pour la sauvegarde en mission (étape 55). Les ennemis en réserve s'enregistrent eux-mêmes.</summary>
        internal ReinforcementSnapshot Capture()
        {
            return new ReinforcementSnapshot
            {
                triggered = isTriggered,
                waveCount = schedule.WaveCount,
                nextWave = schedule.NextWave,
                incoming = schedule.IsIncoming,
                restLeft = schedule.RestLeft,
                site = new SavedCell(Site),
                irisUsed = IsIrisUsed,
                random = random.State
            };
        }

        /// <summary>Remet le calendrier ; les anneaux déjà annoncés se rallument au sol.</summary>
        internal void RestoreState(ReinforcementSnapshot saved)
        {
            isTriggered = saved.triggered;
            IsIrisUsed = saved.irisUsed;
            schedule.Restore(saved.waveCount, saved.nextWave, saved.incoming, saved.restLeft);
            Site = saved.site.ToPosition();
            random.State = saved.random;
            if (saved.incoming && UsesGate)
            {
                gate.ShowDialing();
                return;
            }
            TacticalGrid grid = awareness != null ? awareness.Grid : null;
            if (saved.incoming && rings != null && !UsesSpawner && grid != null)
            {
                rings.ShowMarker(grid.GridToWorld(Site));
            }
        }

        private static void CancelWave(List<Unit> units)
        {
            foreach (Unit unit in units)
            {
                unit.StayInReserve();
            }
        }

        private void Awake()
        {
            awareness = GetComponent<EnemyAwareness>();
            cameraController = FindAnyObjectByType<CameraController>();
            vision = FindAnyObjectByType<SquadVision>();
            turnManager = FindAnyObjectByType<TurnManager>();
            reactionFire = FindAnyObjectByType<ReactionFireController>();
        }

        /// <summary>
        /// Début de la phase ennemie : allumage des anneaux ou arrivée d'une vague. À utiliser avec « yield return ».
        /// enemyTurn : fait courir les arrivants vers une couverture.
        /// </summary>
        public IEnumerator PlayPhaseStart(EnemyTurnController enemyTurn)
        {
            justArrived.Clear();
            TacticalGrid grid = awareness != null ? awareness.Grid : null;
            if (grid == null || waves.Count == 0)
            {
                yield break;
            }
            // Une fois déclenchés, ils viennent même si le porteur lâche l'artefact.
            isTriggered |= triggerCondition != null && triggerCondition();
            int wave = schedule.NextWave;
            switch (schedule.Advance(isTriggered))
            {
                case ReinforcementStep.Announce:
                    yield return Announce(grid, waves[wave], enemyTurn.Behavior);
                    break;
                case ReinforcementStep.Arrive:
                    yield return Arrive(grid, waves[wave], enemyTurn);
                    break;
            }
        }

        private IEnumerator Announce(TacticalGrid grid, List<Unit> units, EnemyBehaviorData behavior)
        {
            GridPosition site = UsesSpawner ? spawner.GridPosition : gateSite;
            if (!UsesGate && !UsesSpawner && !TryChooseRingSite(grid, out site))
            {
                Debug.LogWarning(LogPrefix + "Aucune place libre pour les anneaux : la vague est annulée.", this);
                schedule.Cancel();
                CancelWave(units);
                yield break;
            }

            Site = site;
            foreach (Unit unit in units)
            {
                unit.SetIncoming(); // annoncés, ils comptent parmi les ennemis encore à vaincre
            }
            Vector3 center = grid.GridToWorld(site);
            Debug.Log(LogPrefix + (UsesGate ? "La porte compose" : UsesSpawner ? spawner.DisplayName + " assemble des blocs" : $"Les anneaux s'allument en {site}")
                + $" : {units.Count} ennemi(s) au prochain tour ennemi.", this);
            if (UsesGate)
            {
                gate.ShowDialing();
            }
            else if (rings != null && !UsesSpawner)
            {
                rings.ShowMarker(center);
            }
            bool isShown = !UsesSpawner || UnitVisibility.IsVisibleToPlayer(spawner); // brouillard de guerre : on ne montre pas où est la Mère
            if (cameraController != null && isShown)
            {
                cameraController.FocusOn(center);
            }
            Announced?.Invoke(true);
            yield return new WaitForSeconds(behavior.DelayAfterFocus);
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
        }

        private bool TryChooseRingSite(TacticalGrid grid, out GridPosition site)
        {
            var soldiers = new List<GridPosition>();
            foreach (Unit soldier in awareness.Soldiers)
            {
                if (TargetFinder.IsInPlay(soldier))
                {
                    soldiers.Add(soldier.GridPosition);
                }
            }
            return ReinforcementRules.TryChooseSite(grid, soldiers, arrivalZone, random, out site, attackedCell);
        }

        /// <summary>Étape 56 : le vortex s'ouvre (et emporte ceux qui sont devant, étape 142), puis la grenade incapacitante passe d'abord.</summary>
        private IEnumerator OpenGate(EnemyBehaviorData behavior)
        {
            gate.SetOpen(true);
            if (vortex != null)
            {
                vortex.Burst(null, false);
            }
            yield return new WaitForSeconds(behavior.DelayAfterMove);
            if (shockGrenade != null)
            {
                shockGrenade.Shock(UnitTeam.Player, gateSite, shockRadius);
                yield return new WaitForSeconds(behavior.DelayAfterShot);
            }
        }

        private IEnumerator Arrive(TacticalGrid grid, List<Unit> units, EnemyTurnController enemyTurn)
        {
            if (UsesSpawner)
            {
                Site = spawner.GridPosition; // elle a pu bouger depuis l'annonce
            }
            Vector3 center = grid.GridToWorld(Site);
            bool isShown = !UsesSpawner || UnitVisibility.IsVisibleToPlayer(spawner);
            if (cameraController != null && isShown)
            {
                cameraController.FocusOn(center);
            }
            Announced?.Invoke(false);
            if (isShown)
            {
                yield return new WaitForSeconds(enemyTurn.Behavior.DelayAfterFocus);
            }
            if (UsesGate)
            {
                yield return OpenGate(enemyTurn.Behavior);
            }
            else if (rings != null && !UsesSpawner)
            {
                yield return rings.PlayArrival(center); // jusqu'à l'éclair : les arrivants apparaissent dedans
            }

            List<GridPosition> cells = ReinforcementRules.GetArrivalCells(grid, Site, units.Count);
            var arrived = new List<Unit>();
            for (int i = 0; i < units.Count; i++)
            {
                if (i < cells.Count && units[i].ArriveFromReserve(cells[i]))
                {
                    arrived.Add(units[i]);
                    justArrived.Add(units[i]);
                    if (units[i].TryGetComponent(out UnitVisibility visibility))
                    {
                        visibility.Reapply(); // sa barre de vie, créée après sa mise en réserve, suit le brouillard de guerre
                    }
                }
                else
                {
                    Debug.LogWarning(LogPrefix + $"Pas de place pour {units[i].DisplayName} : il ne vient pas.", this);
                    units[i].StayInReserve();
                }
            }
            if (vision != null)
            {
                vision.Refresh();
            }
            Debug.Log(LogPrefix + $"{arrived.Count} ennemi(s) arrivé(s) par {(UsesGate ? "la porte" : UsesSpawner ? "la Mère" : "les anneaux")} en {Site}.", this);
            if (arrived.Count > 0)
            {
                awareness.CallGroup(awareness.GetGroupId(arrived[0]), UsesGate ? "Attaque par la porte" : UsesSpawner ? "Nouveaux Réplicateurs" : "Renforts par les anneaux de transport");
                yield return new WaitForSeconds(enemyTurn.Behavior.DelayAfterMove);
                yield return RunToCover(arrived, enemyTurn);
            }
            if (UsesGate)
            {
                gate.SetOpen(false);
            }
        }

        /// <summary>Les arrivants courent se mettre à couvert ; les soldats en vigilance peuvent tirer.</summary>
        private IEnumerator RunToCover(List<Unit> arrived, EnemyTurnController enemyTurn)
        {
            foreach (Unit unit in arrived)
            {
                if (turnManager != null && turnManager.Phase != TurnPhase.Enemy)
                {
                    yield break; // mission terminée pendant l'arrivée
                }
                yield return enemyTurn.PlayAlertMove(unit);
                while (reactionFire != null && reactionFire.IsResolving)
                {
                    yield return null; // tirs des soldats en vigilance sur les arrivants
                }
            }
        }
    }
}
