using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Lit l'état du combat au moment d'écrire une sauvegarde (étape 55). Inscrit par la scène de mission.</summary>
    public interface IMissionRecorder
    {
        /// <summary>Vrai si le combat peut être enregistré maintenant : tour du joueur, aucune action en cours.</summary>
        bool CanRecord { get; }

        MissionSnapshot Record();
    }

    /// <summary>
    /// Sauvegarde en plein combat (étape 55, comme dans XCOM 2), placée sur l'objet "Campaign" de la scène de mission.
    /// - Record : lit tout ce qui a changé depuis le départ de la mission (MissionSnapshot). La carte et les personnages, eux, sont
    ///   recréés à l'identique d'après la graine de la mission.
    /// - Au chargement d'une sauvegarde faite en combat : la scène se construit comme d'habitude, sans déploiement, puis chaque système
    ///   reprend son état avant la première image.
    /// - Sauvegardes automatiques : au début de chaque tour du joueur, et en Ironman après chaque action.
    /// Si la carte ne correspond plus (jeu modifié depuis la sauvegarde), la mission reprend depuis son départ.
    /// </summary>
    [DefaultExecutionOrder(-1900)] // juste après MissionMapBuilder (la carte existe), avant tous les autres systèmes
    [DisallowMultipleComponent]
    public sealed class MissionRecorder : MonoBehaviour, IMissionRecorder
    {
        private const string LogPrefix = "[MissionRecorder] ";

        [SerializeField] private CampaignSettings settings;

        /// <summary>Tests en mode Play : état à reprendre hors campagne (null : celui de la partie en cours).</summary>
        internal static MissionSnapshot SnapshotOverrideForTests;

        private MissionMapBuilder map;
        private GridManager gridManager;
        private TurnManager turns;
        private MissionController mission;
        private ExtractionController extraction;
        private EnemyAwareness awareness;
        private EnemyPatrolController patrols;
        private ReinforcementController reinforcements;
        private GliderController glider;
        private EnemyTurnController enemyTurn;
        private ShotController shots;
        private MeleeController melee;
        private ReactionFireController reactionFire;
        private UnitSelectionController selection;
        private TacticalModeState modeState;
        private EnemyGhostView ghosts;

        /// <summary>Personnages de la mission, dans l'ordre des noms (les noms d'objets sont uniques).</summary>
        private readonly List<Unit> units = new List<Unit>();
        private readonly List<UnitActionPoints> squadPoints = new List<UnitActionPoints>();

        /// <summary>Éléments destructibles et portes de la carte, avec leur position : un élément détruit n'existe plus.</summary>
        private readonly List<KeyValuePair<Vector3Int, DestructibleCover>> covers = new List<KeyValuePair<Vector3Int, DestructibleCover>>();
        private readonly List<KeyValuePair<Vector3Int, GridDoor>> doors = new List<KeyValuePair<Vector3Int, GridDoor>>();

        private MissionSnapshot pending;
        private bool sceneRead;

        // Sauvegarde automatique demandée, faite dès que plus rien ne bouge.
        private bool turnSavePending;
        private bool actionSavePending;
        private int requestFrame;

        /// <summary>Vrai si cette mission a repris une sauvegarde faite en combat.</summary>
        public bool HasResumed { get; private set; }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings)
        {
            settings = campaignSettings;
        }

        public bool CanRecord
        {
            get
            {
                if (!sceneRead || turns == null || mission == null || mission.Outcome != MissionOutcome.InProgress)
                {
                    return false;
                }
                if (turns.IsDeployment)
                {
                    return true; // rien ne s'est encore passé : la mission reprendra au déploiement
                }
                return turns.CanEndTurn && !turns.IsChangingPhase
                    && (reactionFire == null || !reactionFire.IsResolving)
                    && (modeState == null || modeState.Current == TacticalMode.Move);
            }
        }

        private void Awake()
        {
            map = FindAnyObjectByType<MissionMapBuilder>();
            gridManager = FindAnyObjectByType<GridManager>();
            turns = FindAnyObjectByType<TurnManager>();
            mission = FindAnyObjectByType<MissionController>();
            extraction = FindAnyObjectByType<ExtractionController>();
            awareness = FindAnyObjectByType<EnemyAwareness>();
            patrols = FindAnyObjectByType<EnemyPatrolController>();
            reinforcements = FindAnyObjectByType<ReinforcementController>();
            glider = FindAnyObjectByType<GliderController>();
            enemyTurn = FindAnyObjectByType<EnemyTurnController>();
            shots = FindAnyObjectByType<ShotController>();
            melee = FindAnyObjectByType<MeleeController>();
            reactionFire = FindAnyObjectByType<ReactionFireController>();
            selection = FindAnyObjectByType<UnitSelectionController>();
            modeState = selection != null ? selection.GetComponent<TacticalModeState>() : null;
            ghosts = FindAnyObjectByType<EnemyGhostView>();

            MissionSnapshot saved = SnapshotOverrideForTests
                ?? (CampaignSession.IsMissionInProgress ? CampaignSession.Current.missionSnapshot : null);
            if (MissionSnapshot.HasCombat(saved) && turns != null)
            {
                pending = saved;
                turns.BeginRestore(saved.turn); // avant le démarrage des autres systèmes : pas de déploiement
            }
        }

        private void OnEnable()
        {
            CampaignSession.MissionRecorder = this;
            if (turns != null)
            {
                turns.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (ReferenceEquals(CampaignSession.MissionRecorder, this))
            {
                CampaignSession.MissionRecorder = null;
            }
            if (turns != null)
            {
                turns.PhaseChanged -= OnPhaseChanged;
            }
            foreach (UnitActionPoints points in squadPoints)
            {
                if (points != null)
                {
                    points.Changed -= OnSquadPointsChanged;
                }
            }
        }

        // Première image : tous les Start sont passés (personnages placés, listes prêtes), et le brouillard de guerre, calculé en
        // LateUpdate, ne l'est pas encore. C'est le moment de reprendre l'état sauvegardé.
        private void Update()
        {
            if (!sceneRead)
            {
                ReadScene();
                sceneRead = true;
                if (pending != null)
                {
                    Resume();
                }
            }
        }

        private void LateUpdate()
        {
            if ((!turnSavePending && !actionSavePending) || Time.frameCount <= requestFrame || !CanRecord)
            {
                return;
            }
            SaveTrigger trigger = turnSavePending ? SaveTrigger.TurnStart : SaveTrigger.Change;
            turnSavePending = false;
            actionSavePending = false;
            if (!CampaignSession.Checkpoint(trigger, settings, "Tour " + turns.TurnNumber))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique du combat a échoué.", this);
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase != TurnPhase.Player)
            {
                return;
            }
            turnSavePending = CampaignSession.IsMissionInProgress && CampaignSession.IsPersistent;
            requestFrame = Time.frameCount; // l'image suivante : points d'action, régénération et états sont alors à jour
        }

        /// <summary>Ironman : la partie est écrite après chaque action, comme à la base.</summary>
        private void OnSquadPointsChanged(UnitActionPoints points)
        {
            if (turns.IsPlayerTurn && !turns.IsRestoring && CampaignSession.IsMissionInProgress && CampaignSession.IsPersistent
                && CampaignSession.IsIronman)
            {
                actionSavePending = true;
                requestFrame = Time.frameCount;
            }
        }

        /// <summary>Relève les personnages, le décor destructible et les portes, avant que quoi que ce soit ait pu changer.</summary>
        private void ReadScene()
        {
            units.AddRange(FindObjectsByType<Unit>());
            units.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (Unit unit in units)
            {
                if (unit.Team != UnitTeam.Enemy && unit.TryGetComponent(out UnitActionPoints points))
                {
                    squadPoints.Add(points);
                    points.Changed += OnSquadPointsChanged;
                }
            }
            foreach (DestructibleCover cover in FindObjectsByType<DestructibleCover>())
            {
                covers.Add(new KeyValuePair<Vector3Int, DestructibleCover>(MissionSnapshot.GetKey(cover.transform.position), cover));
            }
            foreach (GridDoor door in FindObjectsByType<GridDoor>())
            {
                doors.Add(new KeyValuePair<Vector3Int, GridDoor>(MissionSnapshot.GetKey(door.transform.position), door));
            }
            covers.Sort((a, b) => Compare(a.Key, b.Key));
            doors.Sort((a, b) => Compare(a.Key, b.Key));
        }

        private static int Compare(Vector3Int a, Vector3Int b)
        {
            int byX = a.x.CompareTo(b.x);
            int byZ = a.z.CompareTo(b.z);
            return byX != 0 ? byX : byZ != 0 ? byZ : a.y.CompareTo(b.y);
        }

        // ------------------------------------------------------------------
        // Écriture
        // ------------------------------------------------------------------

        public MissionSnapshot Record()
        {
            var saved = new MissionSnapshot { version = MissionSnapshot.CurrentVersion };
            if (!sceneRead || turns == null || turns.IsDeployment)
            {
                return saved; // tour 0 : la mission reprendra au déploiement
            }

            saved.turn = turns.TurnNumber;
            FillMapSignature(saved);
            saved.selected = selection != null && selection.SelectedUnit != null ? selection.SelectedUnit.name : string.Empty;
            saved.objectiveDone = mission.IsObjectiveDone;
            saved.objectiveFailed = mission.IsObjectiveFailed;
            saved.gateOpen = extraction != null && extraction.IsGateOpen;
            saved.shotRandom = shots != null ? shots.RandomState : 0u;
            saved.meleeRandom = melee != null ? melee.RandomState : 0u;
            saved.enemyRandom = enemyTurn != null ? enemyTurn.RandomState : 0u;
            foreach (Unit unit in units)
            {
                if (unit == null)
                {
                    continue;
                }
                UnitSnapshot entry = UnitSnapshots.Capture(unit);
                if (ghosts != null && unit.Team == UnitTeam.Enemy && !unit.IsEliminated)
                {
                    ghosts.Capture(unit, entry);
                }
                saved.units.Add(entry);
            }
            awareness?.Capture(saved.groups);
            patrols?.Capture(saved.patrols);
            map?.Objective?.Capture(saved.objective);
            if (map != null && map.Caches != null)
            {
                map.Caches.Capture(saved.caches);
            }
            if (map != null && map.Loot != null)
            {
                map.Loot.Capture(saved.loot); // étape 167
            }
            if (reinforcements != null)
            {
                saved.reinforcements = reinforcements.Capture();
            }
            if (glider != null)
            {
                saved.glider = glider.Capture();
            }
            if (map != null && map.AirSupport != null)
            {
                saved.airSupport = map.AirSupport.Capture(); // étape 140
            }
            FieldDevices.Active?.Capture(saved.devices);
            saved.feats = TacticalFeats.Active != null ? TacticalFeats.Active.Done : TacticalFeat.None; // étape 114
            if (map != null && map.Rings != null)
            {
                saved.rings = map.Rings.Capture(); // étape 97
            }
            if (map != null && map.Inhabitants != null)
            {
                saved.inhabitants = map.Inhabitants.Capture(); // étape 149
            }
            foreach (KeyValuePair<Vector3Int, DestructibleCover> cover in covers)
            {
                if (cover.Value == null)
                {
                    saved.destroyedCovers.Add(cover.Key);
                }
            }
            foreach (KeyValuePair<Vector3Int, GridDoor> door in doors)
            {
                if (door.Value != null && door.Value.IsOpen)
                {
                    saved.openDoors.Add(door.Key);
                }
            }
            return saved;
        }

        private void FillMapSignature(MissionSnapshot saved)
        {
            saved.mapSeed = map != null ? map.Seed : 0;
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            saved.mapWidth = grid != null ? grid.Width : 0;
            saved.mapDepth = grid != null ? grid.Depth : 0;
        }

        // ------------------------------------------------------------------
        // Reprise
        // ------------------------------------------------------------------

        private void Resume()
        {
            MissionSnapshot saved = pending;
            pending = null;
            bool done = false;
            try
            {
                done = IsSameMission(saved) && Restore(saved);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
            turns.EndRestore();
            if (done)
            {
                HasResumed = true;
                SelectSaved(saved);
                return;
            }
            Debug.LogWarning(LogPrefix + "Le combat sauvegardé ne correspond plus à cette carte (jeu modifié depuis ?) : "
                + "la mission reprend depuis son départ.", this);
            SnapshotOverrideForTests = null;
            CampaignSession.DiscardMissionSnapshot();
            SceneManager.LoadScene(gameObject.scene.name);
        }

        /// <summary>Même carte et mêmes personnages que lors de la sauvegarde.</summary>
        private bool IsSameMission(MissionSnapshot saved)
        {
            var current = new MissionSnapshot();
            FillMapSignature(current);
            if (current.mapSeed != saved.mapSeed || current.mapWidth != saved.mapWidth || current.mapDepth != saved.mapDepth
                || units.Count != saved.units.Count)
            {
                return false;
            }
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].name != saved.units[i].name)
                {
                    return false;
                }
            }
            return true;
        }

        private bool Restore(MissionSnapshot saved)
        {
            RestoreScenery(saved);
            mission.RestoreObjective(saved.objectiveDone, saved.objectiveFailed);
            awareness?.RestoreState(saved.groups, FindUnit);
            patrols?.RestoreState(saved.patrols);
            map?.Objective?.RestoreState(saved.objective, FindUnit);
            if (map != null && map.Caches != null)
            {
                map.Caches.RestoreState(saved.caches);
            }
            if (map != null && map.Loot != null)
            {
                map.Loot.RestoreState(saved.loot); // étape 167
            }
            if (map != null && map.Inhabitants != null)
            {
                map.Inhabitants.RestoreState(saved.inhabitants);
            }
            if (saved.gateOpen && extraction != null)
            {
                extraction.RestoreOpenGate();
            }
            reinforcements?.RestoreState(saved.reinforcements);
            glider?.RestoreState(saved.glider);
            if (map != null && map.AirSupport != null)
            {
                map.AirSupport.RestoreState(saved.airSupport, FindUnit);
            }

            // Toutes les cases de départ sont libérées d'abord : un soldat peut se trouver sur l'ancienne case d'un autre.
            foreach (Unit unit in units)
            {
                unit.LeaveStartingCell();
            }
            for (int i = 0; i < units.Count; i++)
            {
                if (!UnitSnapshots.RestoreBody(units[i], saved.units[i], FindUnit))
                {
                    Debug.LogWarning(LogPrefix + $"{units[i].name} ne peut pas reprendre sa case {saved.units[i].cell.ToPosition()}.", this);
                    return false;
                }
            }
            for (int i = 0; i < units.Count; i++)
            {
                UnitSnapshots.RestoreStatuses(units[i], saved.units[i], FindUnit);
                if (ghosts != null && units[i].Team == UnitTeam.Enemy && !saved.units[i].eliminated)
                {
                    ghosts.RestoreState(units[i], saved.units[i]);
                }
            }
            map?.Rings?.RestoreState(saved.rings); // étape 97
            TacticalFeats.Active?.RestoreState(saved.feats); // étape 114
            FieldDevices.Active?.RestoreState(saved.devices); // les personnages sont en place : le leurre ressemble à son soldat
            if (shots != null)
            {
                shots.RandomState = saved.shotRandom;
            }
            if (melee != null)
            {
                melee.RandomState = saved.meleeRandom;
            }
            if (enemyTurn != null)
            {
                enemyTurn.RandomState = saved.enemyRandom;
            }
            return true;
        }

        /// <summary>Décor détruit et portes ouvertes ; la grille est relue autour.</summary>
        private void RestoreScenery(MissionSnapshot saved)
        {
            if (gridManager == null || gridManager.Grid == null)
            {
                return;
            }
            var changedColumns = new HashSet<Vector2Int>();
            foreach (KeyValuePair<Vector3Int, DestructibleCover> cover in covers)
            {
                if (saved.destroyedCovers.Contains(cover.Key))
                {
                    AddColumns(cover.Value, changedColumns);
                    cover.Value.DestroyCover();
                }
            }
            foreach (Vector2Int column in changedColumns)
            {
                gridManager.RescanCell(new GridPosition(column.x, column.y));
            }
            foreach (KeyValuePair<Vector3Int, GridDoor> door in doors)
            {
                if (saved.openDoors.Contains(door.Key))
                {
                    door.Value.OpenAtOnce();
                }
            }
        }

        /// <summary>Colonnes de la grille touchées par un élément du décor (un rocher peut en couvrir plusieurs).</summary>
        private void AddColumns(DestructibleCover cover, HashSet<Vector2Int> columns)
        {
            foreach (Collider part in cover.GetComponentsInChildren<Collider>())
            {
                GridPosition from = gridManager.Grid.WorldToGrid(part.bounds.min);
                GridPosition to = gridManager.Grid.WorldToGrid(part.bounds.max);
                for (int z = from.Z; z <= to.Z; z++)
                {
                    for (int x = from.X; x <= to.X; x++)
                    {
                        columns.Add(new Vector2Int(x, z)); // hors de la grille : ignoré par RescanCell
                    }
                }
            }
        }

        private void SelectSaved(MissionSnapshot saved)
        {
            if (selection == null)
            {
                return;
            }
            Unit selected = FindUnit(saved.selected);
            if (selected != null)
            {
                selection.Select(selected);
            }
            if (selection.SelectedUnit != selected)
            {
                selection.SelectNext();
            }
        }

        private Unit FindUnit(string unitName)
        {
            return string.IsNullOrEmpty(unitName) ? null : units.Find(unit => unit != null && unit.name == unitName);
        }
    }
}
