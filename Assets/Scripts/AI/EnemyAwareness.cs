using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Campaign;
using UnityEngine;
using DoorToHeaven.Units;
using DoorToHeaven.Objectives;
using DoorToHeaven.Grid;
using DoorToHeaven.Vision;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Alerte des gardes par groupe, placée sur l'objet "EnemyForces" (GameDesign, « Intelligence artificielle ennemie »).
    /// Au départ les gardes attendent. Un groupe passe en alerte, définitivement, dès que :
    /// - un de ses membres voit un soldat (vérifié après chaque déplacement de soldat et au début de la phase ennemie) ;
    /// - un de ses membres est pris pour cible (tir, tir de suppression, grenade qui le touche).
    /// Les autres groupes ne sont pas prévenus. Pas d'affichage dans le jeu : seulement un message dans la console.
    /// Chaque groupe alerté retient la dernière case où il a vu chaque soldat (EnemyGroupMemory).
    /// Étape 79 : tant qu'aucun groupe n'est en alerte, l'escouade est dissimulée (IsSquadConcealed) et les gardes ne la
    /// remarquent que de près, y compris au passage d'un soldat.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyAwareness : MonoBehaviour
    {
        private const string LogPrefix = "[EnemyAwareness] ";
        private const float DefaultVisionRangeInCells = 20f;

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Contrôleur des tirs (pour savoir quand un garde est pris pour cible). Si vide, il est recherché.")]
        [SerializeField] private ShotController shots;
        [Tooltip("Calques qui arrêtent la vue (relief et obstacles).")]
        [SerializeField] private LayerMask sightBlockingLayers;
        [Tooltip("Réglages des gardes (distance de repérage). Si vide, valeurs par défaut.")]
        [SerializeField] private EnemyBehaviorData behavior;
        [Tooltip("Lanceur de grenades (une grenade qui touche un garde alerte son groupe). Si vide, il est recherché.")]
        [SerializeField] private GrenadeThrower grenades;

        /// <summary>État d'un groupe : ses membres, son alerte et ce qu'il sait des soldats.</summary>
        private sealed class GroupState
        {
            public readonly int Id;
            public readonly List<Unit> Members = new List<Unit>();
            public readonly EnemyGroupMemory Memory = new EnemyGroupMemory();
            public bool IsAlerted;
            /// <summary>Vrai une fois l'alerte radio lancée (groupe « Sentinelle », étape 41).</summary>
            public bool HasCalled;
            /// <summary>Phases ennemies de suite où le groupe, en alerte, ne sait plus où est aucun soldat (étape 109).</summary>
            public int LostTurns;
            /// <summary>Le groupe a quitté son poste pour chercher l'escouade (étape 109).</summary>
            public bool IsSearching;

            /// <summary>Un Ashrak (étape 89) : il sait toujours où est l'équipe, mais attend que l'alerte soit donnée pour attaquer.</summary>
            public bool IsHunter => Members.Count > 0 && Members[0] != null && Members[0].TryGetComponent(out UnitCloak _);

            public GroupState(int id)
            {
                Id = id;
            }

            /// <summary>Comportement du groupe : celui de son premier membre.</summary>
            public EnemyGroupBehavior Behavior =>
                Members.Count > 0 && Members[0] != null && Members[0].TryGetComponent(out EnemyGroupMember member)
                    ? member.Behavior : EnemyGroupBehavior.Assault;
        }

        private InteractController interactions;
        private Skills.SkillController skills;
        private readonly List<Unit> enemies = new List<Unit>();
        private readonly List<Unit> soldiers = new List<Unit>();
        private readonly List<UnitMovement> soldierMovements = new List<UnitMovement>();
        private readonly List<GroupState> groups = new List<GroupState>();
        private readonly Dictionary<Unit, GroupState> groupOfEnemy = new Dictionary<Unit, GroupState>();

        /// <summary>Prévient qu'au moins un groupe vient de passer en alerte.</summary>
        public event Action Alerted;

        /// <summary>Prévient qu'un groupe vient de passer en alerte (paramètre : son numéro).</summary>
        public event Action<int> GroupAlerted;

        /// <summary>Vrai si au moins un groupe est en alerte.</summary>
        public bool IsAlerted { get; private set; }

        /// <summary>Raison de la dernière alerte (étape 79 : une attaque du joueur est une embuscade).</summary>
        public AlertCause LastAlertCause { get; private set; }

        private bool concealmentAllowed;

        /// <summary>Étape 79 : cette mission commence par une approche discrète (réglé par la carte ; jamais en défense).</summary>
        public void SetConcealmentAllowed(bool allowed)
        {
            concealmentAllowed = allowed;
        }

        private bool sharedMind;

        /// <summary>
        /// Étape 85 : les Réplicateurs pensent ensemble. Dès qu'un groupe est en alerte, tous les autres le sont à la phase ennemie suivante,
        /// et ce que voit l'un, les autres le savent. Réglé par la carte au lancement.
        /// </summary>
        public void SetSharedMind(bool shared)
        {
            sharedMind = shared;
        }

        /// <summary>
        /// Vrai tant que l'escouade est dissimulée (étape 79) : aucun groupe n'est en alerte. Rien à sauvegarder de plus que l'alerte.
        /// </summary>
        public bool IsSquadConcealed => concealmentAllowed && !IsAlerted && ConcealmentRules.IsEnabled(behavior);

        /// <summary>Gardes de la scène (lus au démarrage, y compris ceux éliminés depuis).</summary>
        public IReadOnlyList<Unit> Enemies => enemies;

        /// <summary>Soldats de la scène (lus au démarrage, y compris ceux éliminés depuis).</summary>
        public IReadOnlyList<Unit> Soldiers => soldiers;

        /// <summary>Distance de repérage, en cases (fichier de réglages, ou 20 par défaut), réduite la nuit (étape 40c).</summary>
        public float VisionRangeInCells => (behavior != null ? behavior.VisionRangeInCells : DefaultVisionRangeInCells) * visionFactor;

        private float visionFactor = 1f;

        private float noticeFactor = 1f;

        /// <summary>Multiplie la distance à laquelle un groupe au repos remarque une escouade dissimulée (étape 93 : 0,7 sous la pluie).</summary>
        public void SetNoticeFactor(float factor)
        {
            noticeFactor = Mathf.Clamp(factor, 0.1f, 1f);
        }

        /// <summary>Transmissions coupées (étape 93, éruption solaire) : une sentinelle ne peut plus prévenir les autres groupes.</summary>
        public bool IsRadioSilent { get; set; }

        /// <summary>Multiplie la distance de repérage des gardes (étape 40c : 0,7 la nuit). Réglé par la carte au lancement.</summary>
        public void SetVisionFactor(float factor)
        {
            visionFactor = Mathf.Clamp(factor, 0.1f, 1f);
            ShareSightRange();
        }

        /// <summary>Donne sa distance de vue à chaque garde : la nuit, ses tirs ne vont pas plus loin que sa vue (étape 40c).</summary>
        private void ShareSightRange()
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null && enemies[i].TryGetComponent(out Combatant combatant))
                {
                    combatant.SetSightRange(VisionRangeInCells);
                }
            }
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, ShotController shotController, LayerMask sightBlockers, EnemyBehaviorData behaviorData)
        {
            gridManager = grid;
            shots = shotController;
            sightBlockingLayers = sightBlockers;
            behavior = behaviorData;
        }

        /// <summary>Vrai si le groupe de ce garde est en alerte (seuls les gardes alertés jouent).</summary>
        public bool IsEnemyAlerted(Unit enemy)
        {
            return enemy != null && groupOfEnemy.TryGetValue(enemy, out GroupState group) && group.IsAlerted;
        }

        /// <summary>Numéro du groupe de ce garde (-1 s'il est inconnu).</summary>
        public int GetGroupId(Unit enemy)
        {
            return enemy != null && groupOfEnemy.TryGetValue(enemy, out GroupState group) ? group.Id : -1;
        }

        /// <summary>
        /// Vérifie si un garde d'un groupe au repos voit un soldat ; si oui, son groupe passe en alerte.
        /// Retourne true si au moins un groupe est en alerte (déjà, ou à la suite de cette vérification).
        /// </summary>
        public bool CheckForVisibleSoldiers()
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                return IsAlerted;
            }

            // Lu avant la boucle : le premier groupe qui donne l'alerte ne rend pas aussitôt la vue entière à tous les autres.
            bool concealed = IsSquadConcealed;
            for (int g = 0; g < groups.Count; g++)
            {
                GroupState group = groups[g];
                if (group.IsAlerted || group.IsHunter)
                {
                    continue;
                }
                if (TryFindSpottedSoldier(grid, group, concealed, out Unit spotter, out Unit soldier))
                {
                    AlertGroup(group, $"{spotter.DisplayName} a repéré {soldier.DisplayName}", AlertCause.Spotted);
                }
            }
            return IsAlerted;
        }

        /// <summary>Distance de repérage d'un groupe au repos : réduite tant que l'escouade est dissimulée (étape 79).</summary>
        private float GetRestingRange(GroupState group, bool concealed)
        {
            return VisionRangeInCells * (concealed ? ConcealmentRules.GetVisionFactor(behavior, group.Behavior) * noticeFactor : 1f);
        }

        /// <summary>
        /// Remplit results (vidé d'abord) avec les cases de cette liste où un soldat serait remarqué par un ennemi au repos que le
        /// joueur voit (étape 79). Vide si l'escouade n'est plus dissimulée. walker : le soldat qui se déplacerait (un voile change tout, étape 118).
        /// </summary>
        public void CollectNoticedCells(IReadOnlyList<GridPosition> cells, HashSet<GridPosition> results, Unit walker = null)
        {
            results.Clear();
            TacticalGrid grid = Grid;
            if (grid == null || cells == null || !IsSquadConcealed)
            {
                return;
            }
            foreach (GroupState group in groups)
            {
                if (group.IsHunter)
                {
                    continue;
                }
                float range = ConcealmentRules.GetNoticeRange(GetRestingRange(group, true), walker);
                foreach (Unit member in group.Members)
                {
                    if (!TargetFinder.IsInPlay(member) || UnitStun.IsStunned(member) || !UnitVisibility.IsVisibleToPlayer(member))
                    {
                        continue;
                    }
                    for (int i = 0; i < cells.Count; i++)
                    {
                        if (!results.Contains(cells[i]) && !UnitVeil.Hides(walker, cells[i], member.GridPosition)
                            && TargetFinder.CanSeeFrom(grid, member.GridPosition, cells[i], range, sightBlockingLayers))
                        {
                            results.Add(cells[i]);
                        }
                    }
                }
            }
        }

        /// <summary>Étape 79 : un soldat dissimulé qui traverse une case surveillée est aperçu au passage, même s'il va plus loin.</summary>
        private void OnSoldierCellReached(UnitMovement movement, GridPosition cell)
        {
            TacticalGrid grid = Grid;
            if (grid == null || !IsSquadConcealed || !TargetFinder.IsInPlay(movement.Unit))
            {
                return;
            }
            foreach (GroupState group in groups)
            {
                if (group.IsHunter)
                {
                    continue; // il a vu l'équipe depuis longtemps
                }
                float range = ConcealmentRules.GetNoticeRange(GetRestingRange(group, true), movement);
                foreach (Unit member in group.Members)
                {
                    if (!TargetFinder.IsInPlay(member) || UnitStun.IsStunned(member) || UnitVeil.Hides(movement, cell, member.GridPosition)
                        || !TargetFinder.CanSeeFrom(grid, member.GridPosition, cell, range, sightBlockingLayers))
                    {
                        continue;
                    }
                    AlertGroup(group, $"{member.DisplayName} a aperçu {movement.Unit.DisplayName}", AlertCause.Spotted);
                    if (!group.Memory.TryGetLastKnownCell(movement.Unit, out _))
                    {
                        group.Memory.Remember(movement.Unit, cell); // il l'a perdu de vue ensuite : il cherchera là
                    }
                    return;
                }
            }
        }

        /// <summary>
        /// Met à jour ce que chaque groupe alerté sait des soldats : un soldat vu par un membre est retenu sur sa case ;
        /// une case retenue qu'un membre revoit sans le soldat est oubliée ; un soldat éliminé est oublié.
        /// </summary>
        public void UpdateKnowledge()
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                return;
            }

            for (int g = 0; g < groups.Count; g++)
            {
                GroupState group = groups[g];
                if (!group.IsAlerted)
                {
                    continue;
                }
                for (int s = 0; s < soldiers.Count; s++)
                {
                    Unit soldier = soldiers[s];
                    if (!TargetFinder.IsInPlay(soldier))
                    {
                        group.Memory.Forget(soldier);
                    }
                    else if (IsSeenByGroup(grid, group, soldier))
                    {
                        group.Memory.Remember(soldier, soldier.GridPosition);
                    }
                    else if (group.Memory.TryGetLastKnownCell(soldier, out GridPosition lastCell) && IsCellSeenByGroup(grid, group, lastCell))
                    {
                        group.Memory.Forget(soldier); // la case est revue et le soldat n'y est plus
                    }
                }
            }
        }

        /// <summary>Remplit results (vidée d'abord) avec les dernières cases connues des soldats, pour le groupe de ce garde.</summary>
        public void GetKnownSoldierCells(Unit enemy, List<GridPosition> results)
        {
            results.Clear();
            if (enemy != null && groupOfEnemy.TryGetValue(enemy, out GroupState group))
            {
                group.Memory.CopyKnownCells(results);
            }
        }

        /// <summary>Grille de la scène (null avant son scan).</summary>
        public TacticalGrid Grid => gridManager != null ? gridManager.Grid : null;

        /// <summary>Vrai si ce groupe est un Ashrak (étape 89).</summary>
        public bool IsHunterGroup(int groupId)
        {
            GroupState group = groups.Find(existing => existing.Id == groupId);
            return group != null && group.IsHunter;
        }

        /// <summary>Comportement de ce groupe (étape 41).</summary>
        public EnemyGroupBehavior GetBehavior(int groupId)
        {
            GroupState group = groups.Find(existing => existing.Id == groupId);
            return group != null ? group.Behavior : EnemyGroupBehavior.Assault;
        }

        /// <summary>Met ce groupe en alerte (tests en mode Play). knowsSquad : il connaît la position de chaque soldat.</summary>
        internal void AlertForTests(int groupId, bool knowsSquad = false)
        {
            GroupState group = groups.Find(existing => existing.Id == groupId);
            AlertGroup(group, "Test", AlertCause.Called);
            if (knowsSquad)
            {
                RememberSquad(group);
            }
        }

        /// <summary>Remplit results avec les numéros des groupes pas encore en alerte qui ont ce comportement.</summary>
        public void GetRestingGroups(EnemyGroupBehavior behavior, List<int> results)
        {
            results.Clear();
            for (int g = 0; g < groups.Count; g++)
            {
                if (!groups[g].IsAlerted && groups[g].Behavior == behavior)
                {
                    results.Add(groups[g].Id);
                }
            }
        }

        /// <summary>Alerte et connaissances de chaque groupe, pour la sauvegarde en mission (étape 55).</summary>
        internal void Capture(List<GroupSnapshot> results)
        {
            foreach (GroupState group in groups)
            {
                var saved = new GroupSnapshot { id = group.Id, alerted = group.IsAlerted, called = group.HasCalled, lostTurns = group.LostTurns, searching = group.IsSearching };
                foreach (Unit soldier in soldiers)
                {
                    if (group.Memory.TryGetLastKnownCell(soldier, out GridPosition cell))
                    {
                        saved.known.Add(new KnownSoldierSnapshot { soldier = soldier.name, cell = new SavedCell(cell) });
                    }
                }
                saved.known.Sort((a, b) => string.CompareOrdinal(a.soldier, b.soldier));
                results.Add(saved);
            }
        }

        /// <summary>Remet l'alerte des groupes, sans prévenir personne : rien ne vient de se passer.</summary>
        internal void RestoreState(List<GroupSnapshot> saved, Func<string, Unit> findUnit)
        {
            foreach (GroupSnapshot entry in saved)
            {
                GroupState group = groups.Find(existing => existing.Id == entry.id);
                if (group == null)
                {
                    continue;
                }
                group.IsAlerted = entry.alerted;
                group.HasCalled = entry.called;
                group.LostTurns = entry.lostTurns;
                group.IsSearching = entry.searching;
                IsAlerted |= entry.alerted;
                foreach (KnownSoldierSnapshot known in entry.known)
                {
                    group.Memory.Remember(findUnit(known.soldier), known.cell.ToPosition());
                }
            }
        }

        /// <summary>
        /// Vrai si ce garde tient encore son poste (groupe « Poste » au complet) ; home : la case dont il ne s'éloigne pas.
        /// La perte d'un membre libère les autres : ils attaquent. Partir à la recherche de l'escouade aussi (étape 109).
        /// </summary>
        public bool TryGetPost(Unit enemy, out GridPosition home)
        {
            home = default;
            if (enemy == null || !groupOfEnemy.TryGetValue(enemy, out GroupState group) || group.Behavior != EnemyGroupBehavior.Post
                || group.IsSearching || !enemy.TryGetComponent(out EnemyGroupMember member))
            {
                return false;
            }
            for (int m = 0; m < group.Members.Count; m++)
            {
                if (!TargetFinder.IsInPlay(group.Members[m]))
                {
                    return false;
                }
            }
            home = member.Home;
            return true;
        }

        /// <summary>
        /// Appels du début de la phase ennemie (étape 41) :
        /// - une sentinelle en alerte, encore en jeu et pas assommée, prévient tous les groupes (une seule fois) ;
        /// - les renforts se mettent en route si un autre groupe était déjà en alerte ;
        /// - les derniers ennemis, si plus aucun n'est en alerte ou s'ils ont perdu l'escouade (étape 109), la cherchent ;
        /// - chez les Réplicateurs (SetSharedMind), tous les groupes sont prévenus dès le premier repérage.
        /// Un groupe prévenu connaît les mêmes positions de soldats que celui qui l'appelle.
        /// </summary>
        public EnemyCalls ProcessCalls()
        {
            var calls = EnemyCalls.None;
            var alertedBefore = groups.FindAll(group => group.IsAlerted);
            foreach (GroupState group in groups)
            {
                if (alertedBefore.Count > 0 && group.IsHunter && !group.IsAlerted && group.Members.Exists(TargetFinder.IsInPlay))
                {
                    AlertGroup(group, "L'Ashrak entre en chasse", AlertCause.Called); // étape 89
                    calls |= EnemyCalls.Hunter;
                }
            }
            foreach (GroupState caller in alertedBefore)
            {
                if (IsRadioSilent || caller.Behavior != EnemyGroupBehavior.Sentinel || caller.HasCalled || !caller.Members.Exists(CanCall))
                {
                    continue;
                }
                caller.HasCalled = true;
                foreach (GroupState group in groups)
                {
                    if (!group.IsAlerted && group.Members.Exists(TargetFinder.IsInPlay))
                    {
                        AlertGroup(group, $"Alerte radio du groupe {caller.Id}", AlertCause.Called);
                        ShareMemory(caller, group);
                        calls |= EnemyCalls.Radio;
                    }
                }
            }
            // Un groupe entièrement détruit avant la fin du tour n'a pas eu le temps de prévenir les autres.
            List<GroupState> thinking = sharedMind ? alertedBefore.FindAll(group => group.Members.Exists(CanCall)) : null;
            if (thinking != null && thinking.Count > 0)
            {
                foreach (GroupState group in groups)
                {
                    bool isCalled = !group.IsAlerted && group.Members.Exists(TargetFinder.IsInPlay);
                    if (isCalled)
                    {
                        AlertGroup(group, "Pensée commune de l'essaim", AlertCause.Called);
                        calls |= EnemyCalls.Swarm;
                    }
                    if (group.IsAlerted)
                    {
                        foreach (GroupState source in thinking)
                        {
                            ShareMemory(source, group);
                        }
                    }
                }
            }
            if (alertedBefore.Count > 0)
            {
                foreach (GroupState group in groups)
                {
                    if (!group.IsAlerted && group.Behavior == EnemyGroupBehavior.Reinforcement && group.Members.Exists(TargetFinder.IsInPlay))
                    {
                        AlertGroup(group, "Renforts en route", AlertCause.Called);
                        foreach (GroupState source in alertedBefore)
                        {
                            ShareMemory(source, group);
                        }
                        calls |= EnemyCalls.Reinforcements;
                    }
                }
            }

            int inPlay = 0, alertedInPlay = 0;
            foreach (GroupState group in groups)
            {
                int living = group.IsHunter ? 0 : group.Members.FindAll(TargetFinder.IsInPlay).Count; // l'Ashrak ne cherche pas pour les autres
                inPlay += living;
                alertedInPlay += group.IsAlerted ? living : 0;
            }
            if (IsAlerted && EnemyGroupRules.ShouldHunt(inPlay, alertedInPlay))
            {
                foreach (GroupState group in groups)
                {
                    if (!group.IsAlerted && group.Members.Exists(TargetFinder.IsInPlay))
                    {
                        AlertGroup(group, "Derniers ennemis : ils cherchent l'escouade", AlertCause.Called);
                        RememberSquad(group);
                        calls |= EnemyCalls.Hunt;
                    }
                }
            }
            return calls | SearchLostSquad(inPlay);
        }

        /// <summary>
        /// Étape 109 : un des derniers groupes, en alerte, qui ne sait plus où est l'escouade depuis LostTurns phases la cherche à nouveau. Sans
        /// cela, il attendrait dans son coin et le joueur devrait fouiller toute la carte.
        /// </summary>
        private EnemyCalls SearchLostSquad(int enemiesInPlay)
        {
            var calls = EnemyCalls.None;
            foreach (GroupState group in groups)
            {
                bool isLost = group.IsAlerted && !group.IsHunter && group.Memory.Count == 0 && group.Members.Exists(TargetFinder.IsInPlay);
                group.LostTurns = isLost ? group.LostTurns + 1 : 0;
                if (group.LostTurns >= EnemyGroupRules.LostTurns && enemiesInPlay <= EnemyGroupRules.HuntMaxEnemies)
                {
                    group.LostTurns = 0;
                    group.IsSearching = true;
                    RememberSquad(group);
                    calls |= EnemyCalls.Hunt;
                }
            }
            return calls;
        }

        /// <summary>Un groupe est appelé (renforts par les anneaux, étape 43) : il est en alerte et connaît la position de l'escouade.</summary>
        public void CallGroup(int groupId, string reason)
        {
            GroupState group = groups.Find(existing => existing.Id == groupId);
            if (group == null)
            {
                return;
            }
            AlertGroup(group, reason, AlertCause.Called);
            RememberSquad(group);
        }

        private void RememberSquad(GroupState group)
        {
            for (int i = 0; i < soldiers.Count; i++)
            {
                if (TargetFinder.IsInPlay(soldiers[i]))
                {
                    group.Memory.Remember(soldiers[i], soldiers[i].GridPosition);
                }
            }
        }

        private static bool CanCall(Unit member) => TargetFinder.IsInPlay(member) && !UnitStun.IsStunned(member);

        private void ShareMemory(GroupState from, GroupState to)
        {
            foreach (Unit soldier in soldiers)
            {
                if (from.Memory.TryGetLastKnownCell(soldier, out GridPosition cell))
                {
                    to.Memory.Remember(soldier, cell);
                }
            }
        }

        /// <summary>Gardes du groupe donné (éliminés compris), dans l'ordre des noms.</summary>
        public void GetGroupMembers(int groupId, List<Unit> results)
        {
            results.Clear();
            GroupState group = groups.Find(existing => existing.Id == groupId);
            if (group != null)
            {
                results.AddRange(group.Members);
            }
        }

        private bool TryFindSpottedSoldier(TacticalGrid grid, GroupState group, bool concealed, out Unit spotter, out Unit spotted)
        {
            float range = GetRestingRange(group, concealed);
            for (int m = 0; m < group.Members.Count; m++)
            {
                Unit member = group.Members[m];
                if (!TargetFinder.IsInPlay(member))
                {
                    continue;
                }
                for (int s = 0; s < soldiers.Count; s++)
                {
                    if (TargetFinder.IsInPlay(soldiers[s]) && TargetFinder.CanSee(grid, member, soldiers[s],
                        concealed ? ConcealmentRules.GetNoticeRange(range, soldiers[s]) : range, sightBlockingLayers))
                    {
                        spotter = member;
                        spotted = soldiers[s];
                        return true;
                    }
                }
            }
            spotter = null;
            spotted = null;
            return false;
        }

        private bool IsSeenByGroup(TacticalGrid grid, GroupState group, Unit soldier)
        {
            return IsCellSeenByGroup(grid, group, soldier.GridPosition, soldier);
        }

        /// <summary>soldier : le soldat qui s'y trouve, s'il s'agit de le voir lui (un voile le cache, étape 118).</summary>
        private bool IsCellSeenByGroup(TacticalGrid grid, GroupState group, GridPosition cell, Unit soldier = null)
        {
            for (int m = 0; m < group.Members.Count; m++)
            {
                Unit member = group.Members[m];
                if (TargetFinder.IsInPlay(member) && !UnitVeil.Hides(soldier, member.GridPosition)
                    && TargetFinder.CanSeeFrom(grid, member.GridPosition, cell, VisionRangeInCells, sightBlockingLayers))
                {
                    return true;
                }
            }
            return false;
        }

        private void Awake()
        {
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (shots == null)
            {
                shots = FindAnyObjectByType<ShotController>();
            }
            if (grenades == null)
            {
                grenades = FindAnyObjectByType<GrenadeThrower>();
            }
        }

        private void Start()
        {
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Enemy)
                {
                    enemies.Add(unit);
                    AddToGroup(unit);
                    if (unit.TryGetComponent(out UnitSuppression suppression))
                    {
                        suppression.Changed += OnEnemySuppressed;
                    }
                }
                else
                {
                    soldiers.Add(unit);
                    if (unit.TryGetComponent(out UnitMovement movement))
                    {
                        soldierMovements.Add(movement);
                        movement.MovementFinished += OnSoldierMovementFinished;
                        movement.CellReached += OnSoldierCellReached;
                    }
                }
            }
            // Ordre stable (par nom) : les messages et le déroulé ne dépendent pas de l'ordre des objets dans la scène.
            enemies.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            groups.Sort((a, b) => a.Id.CompareTo(b.Id));
            ShareSightRange();

            if (shots != null)
            {
                shots.ShotResolved += OnShotResolved;
            }
            else
            {
                Debug.LogWarning(LogPrefix + "Aucun ShotController : un tir sur un garde ne déclenchera pas l'alerte.", this);
            }
            if (grenades != null)
            {
                grenades.Exploded += OnGrenadeExploded;
            }
            skills = FindAnyObjectByType<Skills.SkillController>();
            if (skills != null)
            {
                skills.SkillUsed += OnSkillUsed;
            }
            interactions = FindAnyObjectByType<InteractController>();
            if (interactions != null)
            {
                interactions.Interacted += OnSoldierInteracted;
            }
        }

        /// <summary>Range le garde dans son groupe (EnemyGroupMember) ; sans ce composant, il forme un groupe à lui seul.</summary>
        private void AddToGroup(Unit enemy)
        {
            int id = enemy.TryGetComponent(out EnemyGroupMember member) ? member.GroupId : -1 - enemies.Count;
            GroupState group = groups.Find(existing => existing.Id == id);
            if (group == null)
            {
                group = new GroupState(id);
                groups.Add(group);
            }
            group.Members.Add(enemy);
            groupOfEnemy[enemy] = group;
        }

        private void OnDestroy()
        {
            foreach (Unit enemy in enemies)
            {
                if (enemy != null && enemy.TryGetComponent(out UnitSuppression suppression))
                {
                    suppression.Changed -= OnEnemySuppressed;
                }
            }
            foreach (UnitMovement movement in soldierMovements)
            {
                if (movement != null)
                {
                    movement.MovementFinished -= OnSoldierMovementFinished;
                    movement.CellReached -= OnSoldierCellReached;
                }
            }
            if (shots != null)
            {
                shots.ShotResolved -= OnShotResolved;
            }
            if (grenades != null)
            {
                grenades.Exploded -= OnGrenadeExploded;
            }
            if (skills != null)
            {
                skills.SkillUsed -= OnSkillUsed;
            }
            if (interactions != null)
            {
                interactions.Interacted -= OnSoldierInteracted;
            }
        }

        /// <summary>Une porte ouverte sans la franchir (étape 50) peut montrer un soldat à un ennemi, comme un déplacement.</summary>
        private void OnSoldierInteracted(Unit soldier, string action)
        {
            CheckForVisibleSoldiers();
        }

        private void OnSoldierMovementFinished(UnitMovement movement)
        {
            CheckForVisibleSoldiers();
        }

        private void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            if (target != null && target.Team == UnitTeam.Enemy)
            {
                AlertGroupOf(target, $"{target.DisplayName} est pris pour cible par {shooter.DisplayName}");
            }
        }

        // L'Onde de force (étape 91) est une attaque, comme un tir.
        private void OnSkillUsed(Unit user, Unit target, Skills.SkillData skill, int effect)
        {
            if (skill.Kind == Skills.SkillKind.AncientWave && target != null && target.Team == UnitTeam.Enemy)
            {
                AlertGroupOf(target, $"{target.DisplayName} est frappé par l'Onde de force de {user.DisplayName}");
            }
        }

        // Un garde mis sous suppression (Tir de suppression du Jaffa) est pris pour cible : son groupe est alerté.
        private void OnEnemySuppressed(UnitSuppression suppression)
        {
            if (suppression.IsActive)
            {
                AlertGroupOf(suppression.Unit, $"{suppression.Unit.DisplayName} est mis sous suppression");
            }
        }

        // Une grenade alerte le groupe de chaque garde touché (2026-12-22 : plus d'alerte générale au bruit).
        private void OnGrenadeExploded(GrenadeExplosion explosion)
        {
            for (int i = 0; i < explosion.Victims.Count; i++)
            {
                Unit victim = explosion.Victims[i];
                if (victim != null && victim.Team == UnitTeam.Enemy)
                {
                    AlertGroupOf(victim, $"{victim.DisplayName} est touché par une explosion");
                }
            }
        }

        internal void AlertGroupOf(Unit enemy, string reason)
        {
            if (enemy != null && groupOfEnemy.TryGetValue(enemy, out GroupState group))
            {
                AlertGroup(group, reason, AlertCause.Attacked);
            }
        }

        private void AlertGroup(GroupState group, string reason, AlertCause cause)
        {
            if (group.IsAlerted)
            {
                return;
            }

            group.IsAlerted = true;
            IsAlerted = true;
            LastAlertCause = cause;
            var names = new System.Text.StringBuilder();
            for (int i = 0; i < group.Members.Count; i++)
            {
                names.Append(i > 0 ? ", " : string.Empty).Append(group.Members[i].DisplayName);
            }
            Debug.Log(LogPrefix + reason + $" : le groupe {group.Id} ({names}) est en alerte.", this);
            UpdateKnowledge(); // ce que le groupe voit au moment de l'alerte
            GroupAlerted?.Invoke(group.Id);
            Alerted?.Invoke();
        }
    }
}
