using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.CameraSystem;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Déroule le tour ennemi, placé sur l'objet "EnemyForces" à côté d'EnemyAwareness.
    /// Le TurnManager lui donne la main au début de la phase ennemie (IEnemyPhaseRunner) :
    /// - groupe pas encore en alerte : les gardes attendent, la phase dure behavior.IdlePhaseDuration secondes ;
    /// - en alerte : chaque garde en jeu joue à son tour, action par action, tant qu'il a des points.
    ///   Avant chaque action, sa situation est évaluée et EnemyDecisionMaker choisit : se mettre à couvert,
    ///   tirer, utiliser une compétence, avancer vers les soldats, se mettre en vigilance ou finir son tour (règles dans GameDesign.md).
    /// Ce script fait les calculs qui dépendent de la scène (lignes de vue, chemins) et exécute les actions ;
    /// les choix eux-mêmes sont dans EnemyDecisionMaker (logique pure, testée).
    /// Quand tous ont joué, la main revient au joueur (TurnManager.CompleteEnemyPhase).
    /// Si la mission se termine pendant le tour (dernier soldat éliminé), le déroulé s'arrête aussitôt.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyAwareness))]
    public sealed partial class EnemyTurnController : MonoBehaviour, IEnemyPhaseRunner
    {
        private const string LogPrefix = "[EnemyTurnController] ";

        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Contrôleur des tirs (le même que pour les soldats). Si vide, il est recherché.")]
        [SerializeField] private ShotController shots;
        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Caméra à recentrer sur le garde qui joue. Si vide, elle est recherchée.")]
        [SerializeField] private CameraController cameraController;
        [Tooltip("Calques qui arrêtent la vue (relief et obstacles).")]
        [SerializeField] private LayerMask sightBlockingLayers;
        [Tooltip("Réglages d'équilibrage des gardes (Assets/Data/Enemies/). Si vide, valeurs par défaut.")]
        [SerializeField] private EnemyBehaviorData behavior;
        [Tooltip("Tirs de réaction des soldats en vigilance, résolus avant chaque tir de garde. Si vide, il est recherché.")]
        [SerializeField] private ReactionFireController reactionFire;
        [Tooltip("Lanceur de grenades (partagé avec les soldats). Si vide, il est recherché ; sans lui, les gardes ne lancent pas de grenade.")]
        [SerializeField] private GrenadeThrower grenadeThrower;
        [Tooltip("Corps à corps (étape 38, partagé avec les soldats). Si vide, il est recherché ; sans lui, personne ne frappe au contact.")]
        [SerializeField] private MeleeController melee;
        [Tooltip("Écrit dans la console la durée de chaque recherche de case (couverture, avancée).")]
        [SerializeField] private bool logSearchTimings = true;

        /// <summary>
        /// Prévient qu'un garde va tirer (tireur, cible, chance de toucher), juste avant le tir :
        /// l'interface affiche l'annonce pendant behavior.DelayAfterAnnouncement secondes.
        /// </summary>
        public event System.Action<Unit, Unit, int> ShotAnnounced;

        /// <summary>Prévient qu'un garde recharge son arme (annonce « Garde A recharge »).</summary>
        public event System.Action<Unit> ReloadAnnounced;

        /// <summary>Prévient qu'un garde va lancer sa grenade (lanceur, nombre de soldats dans la zone), juste avant le lancer.</summary>
        public event System.Action<Unit, int> GrenadeAnnounced;

        /// <summary>Prévient qu'une sentinelle vient d'alerter tous les groupes (étape 41).</summary>
        public event System.Action RadioAlertAnnounced;

        /// <summary>Les derniers ennemis partent à la recherche de l'escouade (étape 109).</summary>
        public event System.Action HuntAnnounced;

        /// <summary>Tout l'essaim de Réplicateurs vient d'être prévenu (étape 85).</summary>
        public event System.Action SwarmAlertAnnounced;

        /// <summary>Prévient qu'un ennemi va frapper au corps à corps (attaquant, cible, nom de l'attaque), juste avant le coup.</summary>
        public event System.Action<Unit, Unit, string> MeleeAnnounced;

        /// <summary>Prévient qu'un ennemi visible se met en vigilance ou à l'abri (étape 42).</summary>
        public event System.Action<Unit, EnemyActionKind> StanceAnnounced;

        private EnemyAwareness awareness;
        private EnemySkillController enemySkills;
        private ReinforcementController reinforcements;
        private GliderController glider;
        private AirSupportController airSupport;
        // Ordre de jeu : les officiers d'abord, pour que leur désignation profite aux autres.
        private readonly List<Unit> turnOrder = new List<Unit>();
        private int alliesStillToPlay;
        private Coroutine phaseRoutine;
        private readonly GridPathfinder pathfinder = new GridPathfinder();
        private readonly ReachableArea reachableArea = new ReachableArea();
        private readonly ApproachField approachField = new ApproachField();
        // Vrai tant que les distances de marche calculées valent pour l'ennemi en train de choisir où avancer.
        private bool usesApproachField;
        private readonly IRandomSource random = new CombatRandomSource();

        /// <summary>État des dés, enregistré avec la mission (étape 55).</summary>
        internal uint RandomState
        {
            get => CombatRandomSource.GetState(random);
            set => CombatRandomSource.SetState(random, value);
        }

        private readonly System.Diagnostics.Stopwatch searchTimer = new System.Diagnostics.Stopwatch();

        // Listes réutilisées d'une action à l'autre (pas d'allocation pendant le tour).
        private readonly List<Unit> visibleSoldiers = new List<Unit>();
        // Dernières cases connues des soldats pour le groupe du garde qui joue (GameDesign : un groupe ne sait pas tout).
        private readonly List<GridPosition> knownSoldierCells = new List<GridPosition>();
        private readonly List<ShotPrediction> predictions = new List<ShotPrediction>();
        private readonly List<TargetOption> targetOptions = new List<TargetOption>();
        private readonly List<CellOption> cellOptions = new List<CellOption>();
        private readonly List<GridPosition> path = new List<GridPosition>();
        private readonly List<GrenadeOption> grenadeOptions = new List<GrenadeOption>();
        private readonly List<int> soldierRifleChances = new List<int>();
        private readonly ShotPrediction grenadePrediction = new ShotPrediction();
        // Approche au corps à corps (Unas, étape 38).
        private readonly List<GridPosition> meleeCells = new List<GridPosition>();
        private readonly List<int> meleeCosts = new List<int>();
        private readonly List<bool> meleeAdjacent = new List<bool>();

        private bool lastMoveSucceeded;
        private bool lastStrikeSucceeded;
        private SquadVision vision;
        private EnemyPatrolController patrols;
        // Poste du garde qui joue (étape 41) : il ne s'éloigne pas de cette case de plus de EnemyGroupRules.PostRadius.
        private bool holdsPost;
        private GridPosition postCell;

        private bool IsEnemyPhase => turnManager != null && turnManager.Phase == TurnPhase.Enemy;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns, ShotController shotController, GridManager grid, CameraController cameraToFocus,
            LayerMask sightBlockers, EnemyBehaviorData behaviorData, ReactionFireController reactionFireController = null,
            GrenadeThrower grenades = null)
        {
            grenadeThrower = grenades;
            reactionFire = reactionFireController;
            turnManager = turns;
            shots = shotController;
            gridManager = grid;
            cameraController = cameraToFocus;
            sightBlockingLayers = sightBlockers;
            behavior = behaviorData;
        }

        /// <summary>Appelé par le TurnManager au début de la phase ennemie.</summary>
        public void BeginEnemyPhase()
        {
            if (phaseRoutine != null)
            {
                StopCoroutine(phaseRoutine);
            }
            phaseRoutine = StartCoroutine(RunEnemyPhase());
        }

        private void Awake()
        {
            awareness = GetComponent<EnemyAwareness>();
            patrols = GetComponent<EnemyPatrolController>(); // facultatif : sans lui, personne ne patrouille
            glider = GetComponent<GliderController>(); // étape 68 (facultatif)
            reinforcements = GetComponent<ReinforcementController>(); // facultatif : sans lui, pas de renforts par les anneaux
            enemySkills = GetComponent<EnemySkillController>(); // facultatif : sans lui, pas de compétence
            if (enemySkills != null)
            {
                enemySkills.SetRandomSource(random);
            }
            if (behavior == null)
            {
                Debug.LogWarning(LogPrefix + "Aucun fichier de réglages (EnemyBehaviorData) : valeurs par défaut.", this);
                behavior = ScriptableObject.CreateInstance<EnemyBehaviorData>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (shots == null)
            {
                shots = FindAnyObjectByType<ShotController>();
            }
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (cameraController == null)
            {
                cameraController = FindAnyObjectByType<CameraController>();
            }
            if (reactionFire == null)
            {
                reactionFire = FindAnyObjectByType<ReactionFireController>(); // facultatif : sans lui, pas de tir de réaction
            }
            if (grenadeThrower == null)
            {
                grenadeThrower = FindAnyObjectByType<GrenadeThrower>(); // facultatif : sans lui, pas de grenade
            }
            vision = FindAnyObjectByType<SquadVision>(); // facultatif : sans lui, pas de brouillard de guerre
            if (melee == null)
            {
                melee = FindAnyObjectByType<MeleeController>(); // facultatif : sans lui, pas de corps à corps
            }
        }

        private void OnEnable()
        {
            if (turnManager == null)
            {
                Debug.LogError(LogPrefix + "Aucun TurnManager : les gardes ne joueront pas.", this);
                return;
            }
            turnManager.SetEnemyPhaseRunner(this);
        }

        private void OnDisable()
        {
            if (turnManager != null)
            {
                turnManager.ClearEnemyPhaseRunner(this);
            }
            // Une coroutine s'arrête quand son objet est désactivé : sans IA inscrite, le TurnManager
            // reprend la phase vide minutée, ce qui évite qu'une phase ennemie interrompue bloque la partie.
            phaseRoutine = null;
        }

        /// <summary>Un ennemi vient de récupérer des points de vie grâce à son symbiote (étape 112).</summary>
        public static event System.Action<Unit, int> Regenerated;

        private void Regenerate()
        {
            foreach (Unit enemy in awareness.Enemies)
            {
                EnemyTypeData type = UnitEnemyType.GetData(enemy);
                if (type == null || type.Regeneration <= 0 || !TargetFinder.IsInPlay(enemy) || !enemy.TryGetComponent(out Health health))
                {
                    continue;
                }
                int healed = health.Heal(type.Regeneration);
                if (healed > 0)
                {
                    Regenerated?.Invoke(enemy, healed);
                }
            }
        }

        private IEnumerator RunEnemyPhase()
        {
            if (airSupport == null)
            {
                airSupport = FindAnyObjectByType<AirSupportController>(); // créé avec la carte, après ce script
            }
            if (airSupport != null)
            {
                yield return airSupport.PlayPhaseStart(behavior); // étape 140 : le F-302 passe avant que l'ennemi ne joue
                if (!IsEnemyPhase)
                {
                    yield break;
                }
            }
            yield return PlayHackedCannons(); // étape 94 : avant tout le monde
            if (!IsEnemyPhase)
            {
                yield break;
            }
            yield return PlayControlledSoldiers(); // étape 119 : soldats sous l'emprise du Nish'ta
            if (!IsEnemyPhase)
            {
                yield break;
            }
            Regenerate();
            awareness.CheckForVisibleSoldiers();
            // Étape 41 : alerte radio, renforts, puis patrouilles au repos.
            EnemyCalls calls = awareness.ProcessCalls();
            if ((calls & (EnemyCalls.Radio | EnemyCalls.Swarm)) != 0)
            {
                ((calls & EnemyCalls.Radio) != 0 ? RadioAlertAnnounced : SwarmAlertAnnounced)?.Invoke();
                yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            }
            if ((calls & EnemyCalls.Hunt) != 0)
            {
                HuntAnnounced?.Invoke(); // étape 109
                yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            }
            if ((calls & EnemyCalls.Hunter) != 0)
            {
                foreach (Unit enemy in awareness.Enemies)
                {
                    if (enemy != null && enemy.TryGetComponent(out UnitCloak _))
                    {
                        HunterAnnounced?.Invoke(enemy); // étape 89
                    }
                }
                yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            }
            // Étape 43 : anneaux de transport (avertissement ou arrivée d'une vague).
            if (reinforcements != null)
            {
                yield return reinforcements.PlayPhaseStart(this);
                if (!IsEnemyPhase)
                {
                    yield break;
                }
            }
            // Étape 68 : planeur de la mort (bande marquée, ou passage).
            if (glider != null)
            {
                yield return glider.PlayPhaseStart(behavior);
                if (!IsEnemyPhase)
                {
                    yield break;
                }
            }
            if (raidObjective != null)
            {
                yield return PlayRaid(); // étape 105 : l'ennemi emmène les habitants du village
                if (!IsEnemyPhase)
                {
                    yield break;
                }
            }
            if (patrols != null)
            {
                yield return patrols.PlayPatrols();
                if (!IsEnemyPhase)
                {
                    yield break;
                }
            }
            if (!awareness.IsAlerted)
            {
                yield return new WaitForSeconds(behavior.IdlePhaseDuration);
                FinishPhase();
                yield break;
            }

            BuildTurnOrder();
            explosiveShotUsed = false; // étape 102
            for (int i = 0; i < turnOrder.Count; i++)
            {
                if (!IsEnemyPhase)
                {
                    yield break; // mission terminée pendant le tour
                }
                if (CanPlay(turnOrder[i])) // un groupe au repos ne joue pas
                {
                    alliesStillToPlay = CountShootersAfter(i);
                    yield return PlayEnemy(turnOrder[i]);
                }
            }

            if (IsEnemyPhase)
            {
                yield return new WaitForSeconds(behavior.DelayBeforeEnd);
            }
            FinishPhase();
        }

        private bool CanPlay(Unit enemy)
        {
            return TargetFinder.IsInPlay(enemy) && awareness.IsEnemyAlerted(enemy)
                && (reinforcements == null || !reinforcements.HasJustArrived(enemy)); // étape 43 : arrivé à l'instant, il joue au tour suivant
        }

        /// <summary>Ordre de jeu des ennemis : ceux qui savent désigner une cible, puis les autres dans l'ordre de la carte.</summary>
        private void BuildTurnOrder()
        {
            turnOrder.Clear();
            IReadOnlyList<Unit> enemies = awareness.Enemies;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    bool canMark = EnemySkills.Find(enemies[i], Skills.SkillKind.Mark) != null;
                    if (canMark == (pass == 0))
                    {
                        turnOrder.Add(enemies[i]);
                    }
                }
            }
        }

        /// <summary>Ennemis en alerte, armés et non assommés qui joueront après celui-ci.</summary>
        private int CountShootersAfter(int index)
        {
            int count = 0;
            for (int i = index + 1; i < turnOrder.Count; i++)
            {
                if (CanPlay(turnOrder[i]) && !UnitStun.IsStunned(turnOrder[i])
                    && turnOrder[i].TryGetComponent(out Combatant combatant) && combatant.Weapon != null)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Tour d'un garde : une action à la fois, choisie d'après sa situation, tant qu'il a des points.</summary>
        private IEnumerator PlayEnemy(Unit enemy)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            EnemyTypeData type = UnitEnemyType.GetData(enemy);
            enemy.TryGetComponent(out UnitMovement movement); // sans déplacement, le garde ne fait que tirer
            bool isCannon = type != null && type.IsStationary; // étape 94
            if (isCannon)
            {
                movement = null;
            }
            if (grid != null && !isCannon && !UnitStun.IsStunned(enemy) && InteractionRules.TryFindClosedDoor(grid, enemy.GridPosition, out IGridDoor door, UnitTeam.Player))
            {
                // Étape 50 : un soldat bloque l'autre côté d'une porte fermée ; il l'ouvre sans la franchir, puis joue normalement.
                Debug.Log(LogPrefix + $"{enemy.DisplayName} ouvre la porte à côté de lui.", enemy);
                door.Open();
                yield return null;
            }
            if (grid != null && IsInFire(grid, enemy))
            {
                yield return LeaveFire(grid, enemy, movement); // étape 124
                if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy))
                {
                    yield break;
                }
            }
            if (grid != null && IsAssaulting(enemy) && enemy.TryGetComponent(out UnitActionPoints assaultPoints))
            {
                // Défense (étape 49) : il court vers l'objectif de l'escouade ; s'il ne peut pas l'approcher, il se bat normalement.
                yield return PlayAssault(grid, enemy, assaultPoints, movement);
                if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy) || assaultPoints.Current <= 0)
                {
                    yield break;
                }
            }
            if (grid != null && enemy.TryGetComponent(out UnitCloak cloak) && enemy.TryGetComponent(out UnitActionPoints hunterPoints))
            {
                yield return PlayHunter(grid, enemy, cloak, hunterPoints, movement); // Ashrak (étape 89)
                yield break;
            }
            if (grid != null && type != null && type.IsMeleeOnly && type.HasMelee && enemy.TryGetComponent(out UnitActionPoints meleePoints))
            {
                // Sans arme à distance (Unas, étape 38) : il fonce au contact et frappe.
                yield return PlayMeleeEnemy(grid, enemy, meleePoints, movement);
                yield break;
            }
            if (grid == null || !enemy.TryGetComponent(out Combatant combatant) || combatant.Weapon == null
                || !enemy.TryGetComponent(out UnitActionPoints points))
            {
                Debug.LogWarning(LogPrefix + $"{enemy.DisplayName} n'a pas d'arme ou de points d'action : il ne joue pas.", enemy);
                yield break;
            }

            // Sans type d'ennemi (ancienne scène), la précision du fichier de réglages fait foi (modifiable pendant le jeu).
            // Avec un type (étape 38), c'est celle du type.
            if (type == null && combatant.Aim != behavior.Aim)
            {
                combatant.Configure(combatant.Weapon, behavior.Aim);
            }

            bool takesAim = type != null && type.TakesAim; // tireur d'élite (étape 137)
            if (takesAim)
            {
                yield return FirePreparedShot(grid, enemy, combatant, points);
                if (hasFiredPreparedShot || !IsEnemyPhase || !TargetFinder.IsInPlay(enemy))
                {
                    yield break;
                }
            }

            holdsPost = awareness.TryGetPost(enemy, out postCell);
            bool hasActed = false;
            bool hasMoved = false;
            bool hasShot = false;
            bool cameraOnEnemy = false;
            bool coverAlreadySought = false;
            // Garde-fou : un tour compte au plus quelques actions (2 points). Évite toute boucle sans fin.
            for (int step = 0; step < 4; step++)
            {
                if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy))
                {
                    yield break;
                }

                // Ce que le groupe sait des soldats, à jour avant chaque décision.
                awareness.UpdateKnowledge();
                awareness.GetKnownSoldierCells(enemy, knownSoldierCells);

                // Leurre holographique (étape 90) : il passe avant les vrais soldats.
                FieldDevice decoy = FindDecoy(grid, enemy, combatant, points.Current);
                if (decoy != null)
                {
                    hasActed = true;
                    yield return ShootDecoy(enemy, decoy, !cameraOnEnemy);
                    cameraOnEnemy = true;
                    if (!lastDecoyShotSucceeded)
                    {
                        break;
                    }
                    continue;
                }

                CellOption here = EvaluateCell(grid, combatant, enemy.GridPosition, 0);
                int visibleCount = CountVisibleTargets(grid, enemy, combatant);
                EnemyActionKind action = EnemyDecisionMaker.DecideNextAction(points.Current, visibleCount, here.UncoveredThreats, coverAlreadySought);

                // Sous suppression, il ne peut pas se déplacer : il reste sur place (GameDesign, « Classes et compétences »).
                bool suppressed = UnitSuppression.GetPenalty(enemy) > 0;
                EnemyActionKind wanted = action;
                action = EnemyDecisionMaker.PreventMoveIfSuppressed(action, suppressed);
                if (action != wanted)
                {
                    Debug.Log(LogPrefix + $"{enemy.DisplayName} est sous suppression : il ne peut pas se déplacer.", enemy);
                }

                // Super-soldat (étape 38) : il ne cherche pas de couverture, il tire depuis sa case.
                if (action == EnemyActionKind.SeekCover && type != null && !type.SeeksCover)
                {
                    action = EnemyActionKind.Shoot;
                }

                // Sans composant de déplacement, se couvrir ou avancer est impossible : il tire s'il le peut.
                if (movement == null && (action == EnemyActionKind.SeekCover || action == EnemyActionKind.Advance))
                {
                    action = action == EnemyActionKind.SeekCover ? EnemyActionKind.Shoot : EnemyActionKind.EndTurn;
                }

                GridPosition destination = default;
                if (action == EnemyActionKind.SeekCover)
                {
                    coverAlreadySought = true;
                    int choice = SearchCoverCell(grid, enemy, combatant, movement, points.Current, here.UncoveredThreats);
                    if (choice >= 0)
                    {
                        destination = cellOptions[choice].Cell;
                    }
                    else
                    {
                        action = EnemyActionKind.Shoot; // aucune couverture atteignable : il reste et tire
                    }
                }
                else if (action == EnemyActionKind.Advance && EnemySkillRules.ShouldWatchAfterAdvance(hasMoved, points.Current,
                    here.CoveredTowardNearestSoldier, CanWatch(grid, enemy, suppressed), random.Range(0, 100), behavior.OverwatchChance))
                {
                    action = EnemyActionKind.Overwatch; // déjà avancé et protégé : il attend les soldats, arme pointée
                }
                else if (action == EnemyActionKind.Advance)
                {
                    searchTimer.Restart();
                    pathfinder.ComputeReachableArea(grid, enemy.GridPosition, movement.MovementRange, 1, reachableArea);
                    cellOptions.Clear();
                    // Étape 56 : distance de marche, pas à vol d'oiseau : il contourne les murs au lieu de rester derrière.
                    usesApproachField = PrepareApproachField(grid, enemy);
                    float currentDistance = usesApproachField ? approachField.GetDistance(enemy.GridPosition) : here.DistanceToNearestSoldier;
                    AddCellOptions(grid, combatant, 1);
                    usesApproachField = false;
                    int choice = EnemyDecisionMaker.ChooseAdvanceCell(cellOptions, currentDistance, random, behavior.DecisionSettings);
                    LogSearchTime(enemy, "avancée", "zone bleue");
                    if (choice >= 0)
                    {
                        destination = cellOptions[choice].Cell;
                    }
                    else
                    {
                        action = EnemyActionKind.EndTurn; // il ne peut pas se rapprocher : il attend
                    }
                }

                // Corps à corps (étape 38) : un soldat au contact, et le coup vaut mieux que le tir.
                Unit meleeTarget = null;
                if (!isCannon && (action == EnemyActionKind.Shoot || action == EnemyActionKind.SeekCover) && TryChooseMelee(grid, enemy, combatant, type, out meleeTarget))
                {
                    action = EnemyActionKind.Melee;
                }

                // Grenade (GameDesign, « Arsenal ») : au lieu de tirer, s'il touche assez de soldats et aucun garde.
                GridPosition grenadeTarget = default;
                int grenadeSoldiers = 0;
                if (action == EnemyActionKind.Shoot && TryChooseGrenadeTarget(grid, enemy, combatant, out grenadeTarget, out grenadeSoldiers))
                {
                    action = EnemyActionKind.ThrowGrenade;
                }

                // Fût ou conteneur explosif (étape 102) : à la place du tir, dans les mêmes conditions qu'une grenade.
                if (action == EnemyActionKind.Shoot && !isCannon && !takesAim && TryChooseExplosive(grid, enemy, combatant, out ExplosiveCover explosive, out int explosiveSoldiers))
                {
                    hasActed = true;
                    yield return ShootExplosive(enemy, explosive, explosiveSoldiers, !cameraOnEnemy);
                    cameraOnEnemy = false; // la caméra est restée sur l'explosion
                    if (!lastExplosiveShotSucceeded)
                    {
                        break;
                    }
                    continue;
                }

                // Compétence de son type (étape 42) : au lieu de tirer ; l'onde de choc sur plusieurs soldats passe même avant
                // un coup au contact ou la recherche d'une couverture.
                Skills.SkillData skill = null;
                Unit skillTarget = null;
                ShotPrediction bestShot = null;
                if (action == EnemyActionKind.Shoot || action == EnemyActionKind.Melee || action == EnemyActionKind.SeekCover)
                {
                    bestShot = UnitAmmo.HasAmmo(enemy) ? ChooseShot(grid, enemy, combatant) : null;
                    if (enemySkills != null && enemySkills.TryChoose(grid, enemy, points.Current, alliesStillToPlay, bestShot,
                        action != EnemyActionKind.Shoot, behavior, out skill, out skillTarget))
                    {
                        if (action == EnemyActionKind.SeekCover)
                        {
                            coverAlreadySought = false; // il se couvrira avec son point suivant
                        }
                        action = EnemyActionKind.UseSkill;
                    }
                }

                // Abri (étape 42) : blessé, bien couvert et sans bon tir, il se protège avec son dernier point.
                if (action == EnemyActionKind.Shoot && (type == null || type.SeeksCover) && ShouldHunker(enemy, points.Current, here, bestShot))
                {
                    action = EnemyActionKind.Hunker;
                }

                // Vigilance (étape 42) : plutôt que d'attendre sans rien faire, il surveille le dernier soldat repéré.
                if (action == EnemyActionKind.EndTurn && EnemySkillRules.ShouldWatchInsteadOfWaiting(points.Current, visibleCount,
                    knownSoldierCells.Count > 0, CanWatch(grid, enemy, suppressed)))
                {
                    action = EnemyActionKind.Overwatch;
                }

                // Canon de défense (étape 94) : un seul tir par tour, puis il surveille.
                if (isCannon && hasShot && action == EnemyActionKind.Shoot)
                {
                    action = CanWatch(grid, enemy, suppressed) ? EnemyActionKind.Overwatch : EnemyActionKind.EndTurn;
                }

                // Tireur d'élite (étape 137) : de loin, il vise un tour entier avant de tirer. De près, un tir ordinaire, s'il a assez de points.
                if (takesAim && action == EnemyActionKind.Shoot && bestShot != null)
                {
                    if (CanTakeAim(grid, enemy, bestShot.Target, suppressed))
                    {
                        yield return TakeAim(enemy, points, bestShot.Target);
                        yield break;
                    }
                    if (points.Current < combatant.ShotCost)
                    {
                        action = EnemyActionKind.EndTurn;
                    }
                }

                // Chargeur vide : il recharge au lieu de tirer (GameDesign, « Arsenal »).
                action = EnemyDecisionMaker.ReloadIfMagazineEmpty(action, UnitAmmo.HasAmmo(enemy));

                if (action == EnemyActionKind.EndTurn)
                {
                    break;
                }

                hasActed = true;

                // Brouillard de guerre : un garde qui tire ou lance une grenade se trahit.
                if (vision != null && (action == EnemyActionKind.Shoot || action == EnemyActionKind.ThrowGrenade || action == EnemyActionKind.Melee
                    || action == EnemyActionKind.UseSkill))
                {
                    vision.Reveal(enemy);
                }

                // La caméra ne se centre que sur un garde que le joueur voit (un garde caché agit sans être montré).
                if (!cameraOnEnemy && UnitVisibility.IsVisibleToPlayer(enemy))
                {
                    cameraOnEnemy = true;
                    if (cameraController != null)
                    {
                        cameraController.FocusOn(enemy.transform.position);
                    }
                    yield return new WaitForSeconds(behavior.DelayAfterFocus);
                    if (!IsEnemyPhase)
                    {
                        yield break;
                    }
                }

                if (action == EnemyActionKind.Overwatch || action == EnemyActionKind.Hunker)
                {
                    yield return TakeStance(grid, enemy, points, action);
                    break; // une posture termine son tour
                }
                if (action == EnemyActionKind.UseSkill)
                {
                    // Comme pour un tir : les soldats en vigilance réagissent d'abord.
                    if (reactionFire != null)
                    {
                        yield return reactionFire.ReactBeforeShot(enemy);
                        if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy))
                        {
                            yield break;
                        }
                    }
                    yield return enemySkills.Play(grid, enemy, points, skill, skillTarget, behavior, () => IsEnemyPhase);
                }
                else if (action == EnemyActionKind.Melee)
                {
                    yield return StrikeInMelee(enemy, points, meleeTarget);
                    if (!lastStrikeSucceeded)
                    {
                        break;
                    }
                }
                else if (action == EnemyActionKind.ThrowGrenade)
                {
                    // Comme pour un tir : les soldats en vigilance réagissent d'abord.
                    if (reactionFire != null)
                    {
                        yield return reactionFire.ReactBeforeShot(enemy);
                        if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy))
                        {
                            yield break;
                        }
                    }

                    // Annonce (« Garde A lance une grenade »), caméra sur le point d'impact, puis le lancer.
                    GrenadeAnnounced?.Invoke(enemy, grenadeSoldiers);
                    if (cameraController != null)
                    {
                        cameraController.FocusOn(grid.GridToWorld(grenadeTarget));
                    }
                    yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
                    if (!IsEnemyPhase || grenadeThrower == null || !grenadeThrower.CanThrow(enemy))
                    {
                        break;
                    }
                    yield return grenadeThrower.Throw(enemy, grenadeTarget);
                    yield return new WaitForSeconds(behavior.DelayAfterShot);
                }
                else if (action == EnemyActionKind.Reload)
                {
                    if (!enemy.TryGetComponent(out UnitAmmo ammo) || !points.TrySpend(ReloadController.ReloadActionCost))
                    {
                        break;
                    }
                    ammo.Reload();
                    Debug.Log(LogPrefix + $"{enemy.DisplayName} recharge ({ammo.Current}/{ammo.Max}).", enemy);
                    if (UnitVisibility.IsVisibleToPlayer(enemy))
                    {
                        ReloadAnnounced?.Invoke(enemy);
                        yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
                    }
                }
                else if (action == EnemyActionKind.Shoot)
                {
                    ShotPrediction shot = ChooseShot(grid, enemy, combatant);
                    if (shot == null || shots == null)
                    {
                        break;
                    }

                    // Vigilance (GameDesign) : un garde qui tire dans une zone surveillée subit d'abord les tirs de réaction.
                    // S'il est éliminé, il ne tire pas.
                    if (reactionFire != null)
                    {
                        yield return reactionFire.ReactBeforeShot(enemy);
                        if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy))
                        {
                            yield break;
                        }
                    }

                    // Annonce (« Garde A tire sur Bravo (55 %) »), le temps de la lire, puis le tir.
                    ShotAnnounced?.Invoke(shot.Shooter, shot.Target, shot.HitChance);
                    yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
                    if (!IsEnemyPhase || !TargetFinder.IsInPlay(shot.Target) || !shots.Fire(shot))
                    {
                        break;
                    }
                    hasShot = true;
                    yield return new WaitForSeconds(behavior.DelayAfterShot);
                }
                else
                {
                    Debug.Log(LogPrefix + (action == EnemyActionKind.SeekCover
                        ? $"{enemy.DisplayName} se met à couvert en {destination}."
                        : $"{enemy.DisplayName} avance vers les soldats, en {destination}."), enemy);
                    yield return MoveEnemy(enemy, movement, points, destination);
                    if (!lastMoveSucceeded)
                    {
                        break;
                    }
                    hasMoved = true;
                    if (UnitVisibility.IsVisibleToPlayer(enemy))
                    {
                        yield return new WaitForSeconds(behavior.DelayAfterMove);
                    }
                }
            }

            if (!hasActed)
            {
                Debug.Log(LogPrefix + $"{enemy.DisplayName} ne voit aucun soldat et ne peut pas se rapprocher : il attend.", enemy);
            }
        }

        // ------------------------------------------------------------------
        // Postures (étape 42) : vigilance et abri
        // ------------------------------------------------------------------

        /// <summary>Vrai si l'ennemi peut se mettre en vigilance : composant présent, pas sous suppression, direction connue.</summary>
        private bool CanWatch(TacticalGrid grid, Unit enemy, bool suppressed)
        {
            EnemyTypeData type = UnitEnemyType.GetData(enemy);
            return !suppressed && !(type != null && type.TakesAim) // un tireur d'élite vise, il ne surveille pas (étape 137)
                && enemy.TryGetComponent(out UnitOverwatch _) && TryGetWatchDirection(grid, enemy, out _);
        }

        /// <summary>Direction surveillée : vers la dernière position connue du soldat le plus proche.</summary>
        private bool TryGetWatchDirection(TacticalGrid grid, Unit enemy, out Vector3 direction)
        {
            direction = Vector3.zero;
            Vector3 feet = grid.GridToWorld(enemy.GridPosition);
            float nearest = float.MaxValue;
            for (int k = 0; k < knownSoldierCells.Count; k++)
            {
                Vector3 offset = grid.GridToWorld(knownSoldierCells[k]) - feet;
                offset.y = 0f;
                float distance = offset.sqrMagnitude;
                if (distance > 0.01f && distance < nearest)
                {
                    nearest = distance;
                    direction = offset.normalized;
                }
            }
            return nearest < float.MaxValue;
        }

        private bool ShouldHunker(Unit enemy, int actionPoints, CellOption here, ShotPrediction bestShot)
        {
            return enemy.TryGetComponent(out UnitHunker _) && enemy.TryGetComponent(out Health health)
                && EnemySkillRules.ShouldHunker(health.Current, health.Max, behavior.HunkerHealthPercent, actionPoints,
                    here.ThreatCount, here.UncoveredThreats, bestShot != null ? bestShot.HitChance : 0, behavior.HunkerMaxHitChance);
        }

        /// <summary>Vigilance ou abri : tous les points restants sont dépensés ; l'annonce n'apparaît que si le joueur voit l'ennemi.</summary>
        private IEnumerator TakeStance(TacticalGrid grid, Unit enemy, UnitActionPoints points, EnemyActionKind stance)
        {
            if (stance == EnemyActionKind.Overwatch)
            {
                if (!enemy.TryGetComponent(out UnitOverwatch overwatch) || !TryGetWatchDirection(grid, enemy, out Vector3 direction))
                {
                    yield break;
                }
                points.SpendAll();
                overwatch.Activate(direction);
                Debug.Log(LogPrefix + $"{enemy.DisplayName} se met en vigilance.", enemy);
            }
            else
            {
                if (!enemy.TryGetComponent(out UnitHunker hunker))
                {
                    yield break;
                }
                points.SpendAll();
                hunker.Activate();
                Debug.Log(LogPrefix + $"{enemy.DisplayName} se met à l'abri.", enemy);
            }

            if (UnitVisibility.IsVisibleToPlayer(enemy))
            {
                StanceAnnounced?.Invoke(enemy, stance);
                yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            }
        }

        /// <summary>
        /// Déplacement gratuit d'un garde dont le groupe vient de passer en alerte pendant le tour du joueur
        /// (GameDesign, « Réaction à l'alerte ») : il va vers la case la mieux protégée à au plus behavior.AlertMoveCells
        /// cases, sans dépenser de point d'action. Il reste sur place s'il est déjà le mieux protégé possible ou sous suppression.
        /// Appelé par EnemyAlertReaction (jamais pendant le tour ennemi : les listes de travail sont partagées).
        /// </summary>
        public IEnumerator PlayAlertMove(Unit enemy)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null || !TargetFinder.IsInPlay(enemy) || !enemy.TryGetComponent(out Combatant combatant) || combatant.Weapon == null
                || !enemy.TryGetComponent(out UnitMovement movement) || movement.IsFixed || behavior.AlertMoveCells <= 0)
            {
                yield break;
            }
            if (UnitSuppression.GetPenalty(enemy) > 0)
            {
                Debug.Log(LogPrefix + $"{enemy.DisplayName} est sous suppression : pas de déplacement d'alerte.", enemy);
                yield break;
            }
            if (UnitStun.IsStunned(enemy))
            {
                Debug.Log(LogPrefix + $"{enemy.DisplayName} est assommé : pas de déplacement d'alerte.", enemy);
                yield break;
            }

            awareness.UpdateKnowledge();
            awareness.GetKnownSoldierCells(enemy, knownSoldierCells);
            holdsPost = awareness.TryGetPost(enemy, out postCell);
            CellOption here = EvaluateCell(grid, combatant, enemy.GridPosition, 0);

            searchTimer.Restart();
            pathfinder.ComputeReachableArea(grid, enemy.GridPosition, Mathf.Min(behavior.AlertMoveCells, movement.MovementRange), 1, reachableArea);
            cellOptions.Clear();
            AddCellOptions(grid, combatant, 1);
            int choice = IsInFire(grid, enemy) ? EnemyDecisionMaker.ChooseBestProtectedCell(cellOptions) : EnemyDecisionMaker.ChooseAlertCoverCell(cellOptions, here);
            LogSearchTime(enemy, "couverture d'alerte", behavior.AlertMoveCells + " cases");
            if (choice < 0)
            {
                Debug.Log(LogPrefix + $"{enemy.DisplayName} est déjà aussi protégé que possible : il reste en place.", enemy);
                yield break;
            }

            GridPosition destination = cellOptions[choice].Cell;
            if (!reachableArea.TryGetPath(destination, path) || !movement.StartMove(path, true))
            {
                Debug.LogWarning(LogPrefix + $"{enemy.DisplayName} ne peut pas aller en {destination}.", enemy);
                yield break;
            }

            Debug.Log(LogPrefix + $"Alerte : {enemy.DisplayName} court se mettre à couvert en {destination} (déplacement gratuit).", enemy);
            if (cameraController != null && UnitVisibility.IsVisibleToPlayer(enemy))
            {
                cameraController.FocusOn(grid.GridToWorld(destination));
            }
            yield return EnemyPatrolController.WaitForArrival(movement);
            if (UnitVisibility.IsVisibleToPlayer(enemy))
            {
                yield return new WaitForSeconds(behavior.DelayAfterMove);
            }
        }

        /// <summary>Délais du tour ennemi, partagés avec la réaction à l'alerte (caméra, annonce).</summary>
        public EnemyBehaviorData Behavior => behavior;

        /// <summary>Déplace le garde jusqu'à la case choisie (zone calculée juste avant) et attend son arrivée.</summary>
        private IEnumerator MoveEnemy(Unit enemy, UnitMovement movement, UnitActionPoints points, GridPosition destination)
        {
            lastMoveSucceeded = false;
            int cost = reachableArea.GetActionCost(destination);
            if (cost <= 0 || !points.CanSpend(cost) || !reachableArea.TryGetPath(destination, path) || !movement.StartMove(path, cost >= 2))
            {
                Debug.LogWarning(LogPrefix + $"{enemy.DisplayName} ne peut pas aller en {destination}.", enemy);
                yield break;
            }

            points.TrySpend(cost);
            lastMoveSucceeded = true;
            if (cameraController != null && UnitVisibility.IsVisibleToPlayer(enemy))
            {
                cameraController.FocusOn(enemy.Grid != null ? enemy.Grid.GridToWorld(destination) : enemy.transform.position);
            }

            yield return EnemyPatrolController.WaitForArrival(movement);
        }

        /// <summary>
        /// Recherche de couverture (règles de EnemyDecisionMaker.ChooseCoverCell), en limitant les calculs :
        /// les cases de la zone jaune ne sont évaluées (lignes de vue) que si la zone bleue n'offre aucune
        /// case couverte et qu'il reste 2 points. Retourne l'indice de la case choisie dans cellOptions, ou -1.
        /// </summary>
        private int SearchCoverCell(TacticalGrid grid, Unit enemy, Combatant combatant, UnitMovement movement,
            int actionPoints, int currentUncoveredThreats)
        {
            searchTimer.Restart();
            int actions = Mathf.Clamp(actionPoints, 1, 2);
            pathfinder.ComputeReachableArea(grid, enemy.GridPosition, movement.MovementRange, actions, reachableArea);
            cellOptions.Clear();

            // 1. Zone bleue.
            AddCellOptions(grid, combatant, 1);
            string zones = "zone bleue";
            int choice = EnemyDecisionMaker.ChooseCoveredCell(cellOptions, 1, random, behavior.DecisionSettings);

            // 2. Zone jaune, seulement si besoin.
            if (choice < 0 && actions >= 2)
            {
                AddCellOptions(grid, combatant, 2);
                zones = "zones bleue et jaune";
                choice = EnemyDecisionMaker.ChooseCoveredCell(cellOptions, 2, random, behavior.DecisionSettings);
            }

            // 3. Case de la zone bleue moins exposée que la case actuelle.
            if (choice < 0)
            {
                choice = EnemyDecisionMaker.ChooseBetterProtectedCell(cellOptions, currentUncoveredThreats, random, behavior.DecisionSettings);
            }

            LogSearchTime(enemy, "couverture", zones);
            return choice;
        }

        /// <summary>Ajoute à cellOptions l'évaluation des cases de la zone calculée qui coûtent exactement actionCost points.</summary>
        private void AddCellOptions(TacticalGrid grid, Combatant combatant, int actionCost)
        {
            IReadOnlyList<GridPosition> cells = reachableArea.ReachableCells;
            for (int i = 0; i < cells.Count; i++)
            {
                if (reachableArea.GetActionCost(cells[i]) == actionCost && IsAllowedByPost(cells[i]) && !grid.IsBurning(cells[i]))
                {
                    cellOptions.Add(EvaluateCell(grid, combatant, cells[i], actionCost));
                }
            }
        }

        /// <summary>Un garde à son poste (étape 41) ne considère que les cases proches de sa position de départ.</summary>
        private bool IsAllowedByPost(GridPosition cell)
        {
            return !holdsPost || PatrolPlanner.FlatDistance(cell, postCell) <= EnemyGroupRules.PostRadius;
        }

        /// <summary>Écrit dans la console la durée de la recherche qui vient de se terminer (si logSearchTimings).</summary>
        private void LogSearchTime(Unit enemy, string searchName, string zones)
        {
            searchTimer.Stop();
            if (logSearchTimings)
            {
                Debug.Log(LogPrefix + $"{enemy.DisplayName} : recherche ({searchName}), {cellOptions.Count} cases évaluées ({zones}), "
                    + $"{searchTimer.Elapsed.TotalMilliseconds:0.0} ms.", enemy);
            }
        }

        /// <summary>
        /// Évalue une case pour un garde : soldats qui le verraient (et couverture face à chacun),
        /// meilleure chance de toucher depuis cette case, distance au soldat le plus proche.
        /// </summary>
        private CellOption EvaluateCell(TacticalGrid grid, Combatant combatant, GridPosition cell, int actionCost)
        {
            Vector3 cellFeet = grid.GridToWorld(cell);
            // La nuit (étape 40c), les soldats ne voient pas plus loin que le garde, et il ne tire pas au-delà de sa vue.
            float threatRange = Mathf.Min(behavior.ThreatRangeInCells, combatant.SightRangeInCells) * grid.CellSize;
            float weaponRange = combatant.ShotRangeInCells * grid.CellSize;
            float cellHeight = grid.GetCell(cell).SurfaceHeight;

            int threats = 0;
            int uncovered = 0;
            bool fullAgainstAll = true;
            int bestHitChance = -1;
            // Soldat « le plus proche » : parmi les dernières cases connues du groupe (et non la vraie position des soldats).
            float nearestDistance = float.MaxValue;
            bool hasNearest = false;
            GridPosition nearestSoldier = default;
            for (int k = 0; k < knownSoldierCells.Count; k++)
            {
                Vector3 knownOffset = grid.GridToWorld(knownSoldierCells[k]) - cellFeet;
                knownOffset.y = 0f;
                float knownDistance = knownOffset.magnitude;
                if (knownDistance < nearestDistance)
                {
                    nearestDistance = knownDistance;
                    nearestSoldier = knownSoldierCells[k];
                    hasNearest = true;
                }
            }

            IReadOnlyList<Unit> soldiers = awareness.Soldiers;
            for (int i = 0; i < soldiers.Count; i++)
            {
                Unit soldier = soldiers[i];
                if (!TargetFinder.IsInPlay(soldier) || UnitVeil.Hides(soldier, cell)) // étape 118 : il ne sait pas que ce soldat est là
                {
                    continue;
                }

                Vector3 soldierFeet = grid.GridToWorld(soldier.GridPosition);
                Vector3 flatOffset = soldierFeet - cellFeet;
                flatOffset.y = 0f;
                float distance = flatOffset.magnitude;

                // Le soldat verrait-il le garde sur cette case ? Si oui, la case est-elle couverte face à lui ?
                if (distance <= threatRange && LineOfSight.HasLineOfSight(soldierFeet, cellFeet, sightBlockingLayers))
                {
                    threats++;
                    CoverLevel cover = CoverEvaluator.GetCover(grid, cell, soldier.GridPosition);
                    if (cover == CoverLevel.None)
                    {
                        uncovered++;
                    }
                    if (cover != CoverLevel.Full)
                    {
                        fullAgainstAll = false;
                    }
                }

                // Le garde pourrait-il tirer sur ce soldat depuis cette case ?
                if (distance <= weaponRange && LineOfSight.HasLineOfSight(cellFeet, soldierFeet, sightBlockingLayers))
                {
                    CoverLevel soldierCover = soldier.IsVehicle ? CoverLevel.None : CoverEvaluator.GetCover(grid, soldier.GridPosition, cell);
                    float heightAboveTarget = cellHeight - grid.GetCell(soldier.GridPosition).SurfaceHeight;
                    int hitChance = HitChanceCalculator.Calculate(combatant.Aim, soldierCover, heightAboveTarget);
                    if (hitChance > bestHitChance)
                    {
                        bestHitChance = hitChance;
                    }
                }
            }

            if (usesApproachField)
            {
                int steps = approachField.GetDistance(cell);
                nearestDistance = steps != ApproachField.Unreachable ? steps : float.MaxValue;
            }

            bool coveredTowardNearest = hasNearest && CoverEvaluator.GetCover(grid, cell, nearestSoldier) != CoverLevel.None;
            return new CellOption(cell, actionCost, threats, uncovered, threats > 0 && fullAgainstAll,
                bestHitChance, hasNearest ? nearestDistance : 0f, coveredTowardNearest);
        }

        /// <summary>
        /// Distances de marche jusqu'aux soldats connus. Retourne false si l'ennemi ne peut en rejoindre aucun à pied (soldat sur un toit
        /// sans échelle, de l'autre côté de l'eau) : il s'approche alors à vol d'oiseau.
        /// </summary>
        private bool PrepareApproachField(TacticalGrid grid, Unit enemy)
        {
            return approachField.Compute(grid, knownSoldierCells) && approachField.GetDistance(enemy.GridPosition) != ApproachField.Unreachable;
        }

        private int CountVisibleTargets(TacticalGrid grid, Unit enemy, Combatant combatant)
        {
            TargetFinder.FindVisibleTargets(grid, enemy, awareness.Soldiers, combatant.ShotRangeInCells, sightBlockingLayers, visibleSoldiers);
            return visibleSoldiers.Count;
        }

        /// <summary>
        /// Cherche la case où ce garde a intérêt à lancer sa grenade (EnemyDecisionMaker.ChooseGrenadeTarget).
        /// Cases essayées : toutes celles dont la zone d'explosion contient un soldat, si le garde les voit et qu'elles sont à portée.
        /// Retourne false s'il n'a pas de grenade, plus de point, ou si tirer vaut mieux.
        /// </summary>
        private bool TryChooseGrenadeTarget(TacticalGrid grid, Unit enemy, Combatant combatant, out GridPosition target, out int soldiersHit)
        {
            target = default;
            soldiersHit = 0;
            if (grenadeThrower == null || !grenadeThrower.CanThrow(enemy) || !enemy.TryGetComponent(out UnitGrenades grenades))
            {
                return false;
            }

            GrenadeData data = grenades.Data;
            int radius = data.BlastRadius;
            IReadOnlyList<Unit> soldiers = awareness.Soldiers;
            IReadOnlyList<Unit> guards = awareness.Enemies;

            // Chance de toucher chaque soldat au fusil depuis la case actuelle (0 si le garde ne le voit pas).
            soldierRifleChances.Clear();
            for (int s = 0; s < soldiers.Count; s++)
            {
                Unit soldier = soldiers[s];
                int chance = 0;
                if (TargetFinder.IsInPlay(soldier) && TargetFinder.CanSee(grid, enemy, soldier, combatant.ShotRangeInCells, sightBlockingLayers))
                {
                    grenadePrediction.Compute(grid, enemy, combatant, soldier);
                    chance = grenadePrediction.HitChance;
                }
                soldierRifleChances.Add(chance);
            }

            grenadeOptions.Clear();
            for (int s = 0; s < soldiers.Count; s++)
            {
                if (!TargetFinder.IsInPlay(soldiers[s]) || UnitVeil.Hides(soldiers[s], enemy.GridPosition))
                {
                    continue;
                }

                GridPosition soldierCell = soldiers[s].GridPosition;
                for (int dz = -radius; dz <= radius; dz++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        // Même étage que le soldat (un toit) si la case existe, sinon le sol.
                        var cell = new GridPosition(soldierCell.X + dx, soldierCell.Z + dz, soldierCell.Level);
                        if (!grid.IsInside(cell))
                        {
                            cell = cell.WithLevel(0);
                        }
                        if (ContainsOption(cell)
                            || GrenadeRules.CheckTarget(grid, enemy.GridPosition, cell, data.ThrowRange, sightBlockingLayers) != GrenadeTargetStatus.Valid)
                        {
                            continue;
                        }

                        int soldierCount = 0;
                        int bestRifleChance = 0;
                        for (int i = 0; i < soldiers.Count; i++)
                        {
                            if (TargetFinder.IsInPlay(soldiers[i]) && !UnitVeil.Hides(soldiers[i], enemy.GridPosition)
                                && GrenadeRules.IsInBlast(cell, radius, soldiers[i].GridPosition))
                            {
                                soldierCount++;
                                bestRifleChance = Mathf.Max(bestRifleChance, soldierRifleChances[i]);
                            }
                        }

                        int guardCount = 0;
                        for (int i = 0; i < guards.Count; i++)
                        {
                            if (TargetFinder.IsInPlay(guards[i]) && GrenadeRules.IsInBlast(cell, radius, guards[i].GridPosition))
                            {
                                guardCount++; // le lanceur compte aussi : il ne se lance pas la grenade dessus
                            }
                        }

                        grenadeOptions.Add(new GrenadeOption(cell, soldierCount, guardCount, bestRifleChance));
                    }
                }
            }

            int choice = EnemyDecisionMaker.ChooseGrenadeTarget(grenadeOptions, behavior.GrenadeMinSoldiers, behavior.GrenadeLowHitChance);
            if (choice < 0)
            {
                return false;
            }

            target = grenadeOptions[choice].Cell;
            soldiersHit = grenadeOptions[choice].SoldiersHit;
            Debug.Log(LogPrefix + $"{enemy.DisplayName} choisit la grenade en {target} ({soldiersHit} soldat(s) dans la zone, "
                + $"meilleure chance au fusil {grenadeOptions[choice].BestRifleHitChance} %).", enemy);
            return true;
        }

        private bool ContainsOption(GridPosition cell)
        {
            for (int i = 0; i < grenadeOptions.Count; i++)
            {
                if (grenadeOptions[i].Cell == cell)
                {
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Corps à corps (étape 38)
        // ------------------------------------------------------------------

        /// <summary>
        /// Un ennemi armé qui a sa propre attaque au contact (lance, appareil à main) frappe un soldat au contact
        /// si le coup vaut mieux que son meilleur tir (EnemyDecisionMaker.PreferMelee).
        /// </summary>
        private bool TryChooseMelee(TacticalGrid grid, Unit enemy, Combatant combatant, EnemyTypeData type, out Unit target)
        {
            target = null;
            if (melee == null || type == null || !type.HasMelee)
            {
                return false;
            }
            target = melee.FindTargetAmong(enemy, awareness.Soldiers);
            if (target == null)
            {
                return false;
            }
            MeleeAttack attack = MeleeRules.GetAttack(enemy);
            ShotPrediction shot = UnitAmmo.HasAmmo(enemy) ? ChooseShot(grid, enemy, combatant) : null;
            WeaponData weapon = combatant.Weapon;
            float shotAverage = weapon != null ? (weapon.MinDamage + weapon.MaxDamage) * 0.5f : 0f;
            return EnemyDecisionMaker.PreferMelee(attack.AverageDamage, shot != null ? shot.HitChance : 0, shotAverage);
        }

        /// <summary>
        /// Coup au corps à corps d'un ennemi : les soldats en vigilance réagissent d'abord (comme pour un tir),
        /// annonce, puis le coup (1 point). lastStrikeSucceeded dit si le coup a été porté.
        /// </summary>
        private IEnumerator StrikeInMelee(Unit enemy, UnitActionPoints points, Unit target)
        {
            lastStrikeSucceeded = false;
            if (melee == null || target == null)
            {
                yield break;
            }
            if (reactionFire != null)
            {
                yield return reactionFire.ReactBeforeShot(enemy);
                if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy))
                {
                    yield break;
                }
            }
            MeleeAnnounced?.Invoke(enemy, target, MeleeRules.GetAttack(enemy).Name);
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            if (!IsEnemyPhase || !TargetFinder.IsInPlay(target) || !TargetFinder.IsInPlay(enemy) || !points.TrySpend(MeleeRules.ActionCost))
            {
                yield break;
            }
            melee.Strike(enemy, target);
            lastStrikeSucceeded = true;
            yield return new WaitForSeconds(behavior.DelayAfterShot);
        }

        /// <summary>Les ennemis d'un essaim sont nombreux : la caméra s'attarde moins sur chacun.</summary>
        private const float SwarmDelayFactor = 0.35f;

        /// <summary>
        /// Tour d'un ennemi sans arme à distance (Unas) : il frappe un soldat au contact ; sinon il fonce vers une case au
        /// contact d'un soldat connu (déplacement de 1 point pour frapper ensuite, sinon sprint) ; sinon il se rapproche
        /// du soldat connu le plus proche. Sous suppression, il ne se déplace pas.
        /// </summary>
        private IEnumerator PlayMeleeEnemy(TacticalGrid grid, Unit enemy, UnitActionPoints points, UnitMovement movement)
        {
            holdsPost = awareness.TryGetPost(enemy, out postCell);
            bool cameraOnEnemy = false;
            bool swarm = UnitEnemyType.IsSwarm(enemy); // Réplicateurs (étape 85) : un seul coup par tour, et des gestes plus rapides
            for (int step = 0; step < 4; step++)
            {
                if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy) || points.Current <= 0)
                {
                    yield break;
                }
                awareness.UpdateKnowledge();
                awareness.GetKnownSoldierCells(enemy, knownSoldierCells);

                if (!cameraOnEnemy && UnitVisibility.IsVisibleToPlayer(enemy))
                {
                    cameraOnEnemy = true;
                    cameraController?.FocusOn(enemy.transform.position);
                    yield return new WaitForSeconds(behavior.DelayAfterFocus * (swarm ? SwarmDelayFactor : 1f));
                    if (!IsEnemyPhase)
                    {
                        yield break;
                    }
                }

                Unit target = melee != null ? melee.FindTargetAmong(enemy, awareness.Soldiers) : null;
                if (target != null)
                {
                    vision?.Reveal(enemy);
                    yield return StrikeInMelee(enemy, points, target);
                    if (!lastStrikeSucceeded || swarm)
                    {
                        points.SpendAll();
                        yield break;
                    }
                    continue;
                }

                if (movement == null || knownSoldierCells.Count == 0)
                {
                    yield break;
                }
                if (UnitSuppression.GetPenalty(enemy) > 0)
                {
                    Debug.Log(LogPrefix + $"{enemy.DisplayName} est sous suppression : il ne peut pas se déplacer.", enemy);
                    yield break;
                }

                int actions = Mathf.Clamp(points.Current, 1, 2);
                pathfinder.ComputeReachableArea(grid, enemy.GridPosition, movement.MovementRange, actions, reachableArea);
                if (!TryChooseMeleeDestination(grid, enemy, points.Current, out GridPosition destination))
                {
                    Debug.Log(LogPrefix + $"{enemy.DisplayName} ne peut pas se rapprocher des soldats : il attend.", enemy);
                    yield break;
                }

                Debug.Log(LogPrefix + $"{enemy.DisplayName} fonce vers les soldats, en {destination}.", enemy);
                yield return MoveEnemy(enemy, movement, points, destination);
                if (!lastMoveSucceeded)
                {
                    yield break;
                }
                if (UnitVisibility.IsVisibleToPlayer(enemy))
                {
                    yield return new WaitForSeconds(behavior.DelayAfterMove);
                }
            }
        }

        /// <summary>
        /// Case où l'ennemi de corps à corps se rend (zone déjà calculée) : au contact d'un soldat connu si possible
        /// (EnemyDecisionMaker.ChooseMeleeApproach), sinon la case qui le rapproche le plus du soldat connu le plus proche
        /// (d'au moins MinAdvanceProgress). Retourne false s'il ne peut pas se rapprocher.
        /// </summary>
        private bool TryChooseMeleeDestination(TacticalGrid grid, Unit enemy, int actionPoints, out GridPosition destination)
        {
            destination = default;
            meleeCells.Clear();
            meleeCosts.Clear();
            meleeAdjacent.Clear();
            IReadOnlyList<GridPosition> cells = reachableArea.ReachableCells;
            for (int i = 0; i < cells.Count; i++)
            {
                if (!IsAllowedByPost(cells[i]))
                {
                    continue;
                }
                bool adjacent = false;
                for (int k = 0; k < knownSoldierCells.Count && !adjacent; k++)
                {
                    adjacent = MeleeRules.CanReach(grid, cells[i], knownSoldierCells[k]);
                }
                meleeCells.Add(cells[i]);
                meleeCosts.Add(reachableArea.GetActionCost(cells[i]));
                meleeAdjacent.Add(adjacent);
            }

            int choice = EnemyDecisionMaker.ChooseMeleeApproach(meleeCosts, meleeAdjacent, actionPoints);
            if (choice >= 0)
            {
                destination = meleeCells[choice];
                return true;
            }

            // Aucune case au contact : la case la plus proche du soldat connu le plus proche (en marchant, s'il y a un chemin).
            usesApproachField = PrepareApproachField(grid, enemy);
            float currentDistance = DistanceToNearestKnownSoldier(grid, enemy.GridPosition);
            float bestDistance = float.MaxValue;
            for (int i = 0; i < meleeCells.Count; i++)
            {
                if (meleeCosts[i] <= 0 || meleeCosts[i] > actionPoints)
                {
                    continue;
                }
                float distance = DistanceToNearestKnownSoldier(grid, meleeCells[i]);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    destination = meleeCells[i];
                }
            }
            usesApproachField = false;
            return bestDistance < float.MaxValue && currentDistance - bestDistance >= behavior.DecisionSettings.MinAdvanceProgress;
        }

        private float DistanceToNearestKnownSoldier(TacticalGrid grid, GridPosition cell)
        {
            if (usesApproachField)
            {
                int steps = approachField.GetDistance(cell);
                return steps != ApproachField.Unreachable ? steps : float.MaxValue;
            }
            Vector3 feet = grid.GridToWorld(cell);
            float nearest = float.MaxValue;
            for (int k = 0; k < knownSoldierCells.Count; k++)
            {
                Vector3 offset = grid.GridToWorld(knownSoldierCells[k]) - feet;
                offset.y = 0f;
                nearest = Mathf.Min(nearest, offset.magnitude);
            }
            return nearest;
        }

        /// <summary>Prévision du meilleur tir possible pour ce garde, ou null s'il ne voit aucun soldat.</summary>
        private ShotPrediction ChooseShot(TacticalGrid grid, Unit enemy, Combatant combatant)
        {
            TargetFinder.FindVisibleTargets(grid, enemy, awareness.Soldiers, combatant.ShotRangeInCells, sightBlockingLayers, visibleSoldiers);
            targetOptions.Clear();
            for (int i = 0; i < visibleSoldiers.Count; i++)
            {
                if (predictions.Count <= i)
                {
                    predictions.Add(new ShotPrediction());
                }
                Unit soldier = visibleSoldiers[i];
                predictions[i].Compute(grid, enemy, combatant, soldier);
                int health = soldier.TryGetComponent(out Health soldierHealth) ? soldierHealth.Current : 0;
                // Zat'nik'tel (étape 38) : un soldat assommé est achevé en priorité (un tir réussi le met à terre).
                bool finishable = combatant.Weapon.StunsTarget && UnitStun.IsStunned(soldier);
                targetOptions.Add(new TargetOption(predictions[i].HitChance, health, UnitArmor.GetCurrent(soldier), finishable, soldier.IsWantedAlive));
            }

            int choice = EnemyDecisionMaker.ChooseTarget(targetOptions);
            return choice >= 0 ? predictions[choice] : null;
        }

        private void FinishPhase()
        {
            phaseRoutine = null;
            if (IsEnemyPhase)
            {
                turnManager.CompleteEnemyPhase();
            }
        }
    }
}
