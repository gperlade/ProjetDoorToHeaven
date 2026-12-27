using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>Résultat d'une explosion, transmis aux affichages (texte flottant, effet) et à l'alerte des gardes.</summary>
    public sealed class GrenadeExplosion
    {
        public GrenadeExplosion(Unit thrower, GridPosition center, Vector3 worldCenter, int damage, List<Unit> victims, int destroyedCovers,
            List<int> healthDamages = null, List<StunOutcome> stuns = null, int radius = 1, Predicate<GridPosition> isCellHit = null)
        {
            this.isCellHit = isCellHit;
            Radius = radius;
            Stuns = stuns;
            HealthDamages = healthDamages;
            Thrower = thrower;
            Center = center;
            WorldCenter = worldCenter;
            Damage = damage;
            Victims = victims;
            DestroyedCovers = destroyedCovers;
        }

        private readonly Predicate<GridPosition> isCellHit;

        /// <summary>Celui qui a lancé, tiré ou désigné ; null pour le planeur ennemi.</summary>
        public Unit Thrower { get; }
        public GridPosition Center { get; }
        public Vector3 WorldCenter { get; }

        /// <summary>Rayon en cases (1 : 3 × 3 cases).</summary>
        public int Radius { get; }

        /// <summary>Vrai si l'explosion atteint cette case. Un tir venu du ciel n'atteint pas ce qui est sous un toit.</summary>
        public bool Reaches(GridPosition cell)
        {
            return isCellHit != null ? GrenadeRules.IsInSquare(Center, Radius, cell) && isCellHit(cell) : GrenadeRules.IsInBlast(Center, Radius, cell);
        }

        /// <summary>Dégâts infligés à chaque victime.</summary>
        public int Damage { get; }

        /// <summary>Personnages touchés (soldats et gardes).</summary>
        public IReadOnlyList<Unit> Victims { get; }

        /// <summary>Nombre de rochers détruits.</summary>
        public int DestroyedCovers { get; }

        /// <summary>Dégâts reçus par les points de vie de chaque victime (même ordre que Victims), après l'armure.</summary>
        public IReadOnlyList<int> HealthDamages { get; }

        /// <summary>Grenade étourdissante (étape 47) : effet sur chaque victime (même ordre que Victims ; None : arrêté par un bouclier). Null sinon.</summary>
        public IReadOnlyList<StunOutcome> Stuns { get; }

        /// <summary>Vrai pour une grenade étourdissante.</summary>
        public bool IsStun => Stuns != null;

        /// <summary>Dégâts reçus par les points de vie de la victime n° index (Damage si le détail manque).</summary>
        public int GetHealthDamage(int index)
        {
            return HealthDamages != null && index >= 0 && index < HealthDamages.Count ? HealthDamages[index] : Damage;
        }
    }

    /// <summary>
    /// Exécute les lancers de grenade, placé sur "Squad" (GameDesign, section « Arsenal »).
    /// Utilisé par la visée du joueur (GrenadeController) et, plus tard, par les gardes.
    /// Déroulé : 1 point d'action et 1 grenade dépensés, vol de la grenade (ThrowStarted, pour l'affichage),
    /// puis explosion : rochers de la zone détruits (cases relues dans la grille), dégâts à chaque personnage
    /// de la zone, et Exploded prévient les affichages et l'alerte des gardes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GrenadeThrower : MonoBehaviour, ITurnEndBlocker
    {
        private const string LogPrefix = "[GrenadeThrower] ";

        /// <summary>Coût d'un lancer en points d'action (GameDesign).</summary>
        public const int ThrowActionCost = 1;

        [Tooltip("Grille de la scène. Si vide, elle est recherchée.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Gestionnaire des tours (la fin du tour attend l'explosion). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Durée du vol de la grenade, en secondes.")]
        [SerializeField, Min(0f)] private float flightDuration = 0.8f;
        [Tooltip("Pause après l'explosion, en secondes, avant de rendre la main.")]
        [SerializeField, Min(0f)] private float delayAfterExplosion = 0.6f;

        private readonly List<Unit> units = new List<Unit>();
        private readonly List<GridPosition> blastCells = new List<GridPosition>();
        private readonly List<Collider> obstacleColliders = new List<Collider>();
        private FieldDevices devices;

        /// <summary>Prévient qu'une grenade part (lanceur, point de départ, point d'impact, durée du vol).</summary>
        public event Action<Unit, Vector3, Vector3, float> ThrowStarted;

        /// <summary>Prévient qu'une grenade vient d'exploser (dégâts déjà appliqués, rochers déjà détruits).</summary>
        public event Action<GrenadeExplosion> Exploded;

        /// <summary>Étape 90 : l'objet lancé est arrivé et se met en marche, sans explosion (point d'arrivée).</summary>
        public event Action<Vector3> DeviceLanded;

        /// <summary>Vrai pendant le vol et l'explosion d'une grenade.</summary>
        public bool IsThrowing { get; private set; }

        public bool IsBlockingTurnEnd => IsThrowing;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GridManager grid, TurnManager turns)
        {
            gridManager = grid;
            turnManager = turns;
        }

        /// <summary>Remplit results (vidée d'abord) avec les personnages en jeu dans la zone d'explosion. isCellHit : voir GrenadeRules.GetBlastCells.</summary>
        public void CollectVictims(GridPosition center, int radius, List<Unit> results, Predicate<GridPosition> isCellHit = null)
        {
            results.Clear();
            for (int i = 0; i < units.Count; i++)
            {
                Unit unit = units[i];
                if (TargetFinder.IsExposed(unit) && (isCellHit != null ? GrenadeRules.IsInSquare(center, radius, unit.GridPosition) && isCellHit(unit.GridPosition)
                    : GrenadeRules.IsInBlast(center, radius, unit.GridPosition)))
                {
                    results.Add(unit);
                }
            }
        }

        /// <summary>
        /// Remplit results (vidée d'abord) avec les obstacles qu'une explosion de ces dégâts détruit : rochers et caisses dans les cases, murets
        /// sur leurs bords (étape 40b), murs, portes et fenêtres dont les deux côtés sont dans la zone (étape 121).
        /// </summary>
        public void CollectDestructibleCovers(GridPosition center, int radius, int damage, List<DestructibleCover> results, Predicate<GridPosition> isCellHit = null)
        {
            results.Clear();
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                return;
            }

            GrenadeRules.GetBlastCells(grid, center, radius, blastCells, isCellHit);
            for (int c = 0; c < blastCells.Count; c++)
            {
                GridCell cell = grid.GetCell(blastCells[c]);
                if (cell.HasObstacle)
                {
                    gridManager.CollectObstacles(blastCells[c], obstacleColliders);
                    AddDestructibles(obstacleColliders, results);
                }
                if (cell.HasAnyEdge)
                {
                    obstacleColliders.Clear();
                    gridManager.CollectEdgeBarriers(blastCells[c], obstacleColliders);
                    AddDestructibles(obstacleColliders, results);
                }
            }
            results.RemoveAll(cover => cover.IsBuildingPart && (cover.Resists(damage) || !IsCrossedByBlast(grid, cover, center, radius)));
        }

        /// <summary>
        /// Prévoit une explosion, réactions en chaîne comprises (étape 69), sans rien détruire. Les listes sont complétées sans doublon :
        /// cases touchées, personnages et couvertures.
        /// </summary>
        /// <param name="explosivesOnly">Grenade incendiaire (étape 124) : elle ne détruit que les fûts et conteneurs, qui sautent à leur tour.</param>
        public void PreviewChain(GridPosition center, int radius, int damage, List<GridPosition> cells, List<Unit> victims, List<DestructibleCover> covers,
            bool explosivesOnly = false)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                return;
            }
            var foundCells = new List<GridPosition>();
            var foundUnits = new List<Unit>();
            var foundCovers = new List<DestructibleCover>();
            var pending = new Queue<(GridPosition center, int radius, int damage)>();
            pending.Enqueue((center, radius, damage));
            while (pending.Count > 0)
            {
                (GridPosition blast, int size, int force) = pending.Dequeue();
                GrenadeRules.GetBlastCells(grid, blast, size, foundCells);
                AddNew(foundCells, cells);
                CollectVictims(blast, size, foundUnits);
                AddNew(foundUnits, victims);
                CollectDestructibleCovers(blast, size, force, foundCovers);
                if (explosivesOnly)
                {
                    explosivesOnly = false; // seulement pour la première explosion
                    foundCovers.RemoveAll(cover => !cover.TryGetComponent(out ExplosiveCover _));
                }
                foreach (DestructibleCover cover in foundCovers)
                {
                    if (covers.Contains(cover))
                    {
                        continue;
                    }
                    covers.Add(cover);
                    if (cover.TryGetComponent(out ExplosiveCover explosive))
                    {
                        pending.Enqueue((explosive.GetCell(grid), explosive.BlastRadius, explosive.Damage));
                    }
                }
            }
        }

        /// <summary>
        /// Étape 121 : un mur ne s'ouvre que si l'explosion le traverse, avec une case de chaque côté dans sa zone. Une grenade au milieu d'une
        /// pièce n'en rase donc pas les quatre murs : il faut viser au pied du mur.
        /// </summary>
        private static bool IsCrossedByBlast(TacticalGrid grid, DestructibleCover wall, GridPosition center, int radius)
        {
            Transform piece = wall.transform;
            Vector3 middle = piece.position + Vector3.up * GridManager.EdgeCheckHeight;
            Vector3 across = piece.forward * (grid.CellSize / 2f);
            return GrenadeRules.IsInSquare(center, radius, grid.WorldToGrid(middle + across))
                && GrenadeRules.IsInSquare(center, radius, grid.WorldToGrid(middle - across));
        }

        private static void AddNew<T>(List<T> found, List<T> results)
        {
            for (int i = 0; i < found.Count; i++)
            {
                if (!results.Contains(found[i]))
                {
                    results.Add(found[i]);
                }
            }
        }

        private static void AddDestructibles(List<Collider> colliders, List<DestructibleCover> results)
        {
            for (int i = 0; i < colliders.Count; i++)
            {
                DestructibleCover cover = colliders[i].GetComponentInParent<DestructibleCover>();
                if (cover != null && !results.Contains(cover))
                {
                    results.Add(cover);
                }
            }
        }

        /// <summary>
        /// Lance la grenade du personnage sur la case visée, en tâche de fond. Retourne false, sans rien dépenser,
        /// si c'est impossible (déjà une grenade en vol, plus de grenade ou de point d'action).
        /// </summary>
        public bool StartThrow(Unit thrower, GridPosition target)
        {
            if (!CanThrow(thrower))
            {
                return false;
            }

            StartCoroutine(Throw(thrower, target));
            return true;
        }

        /// <summary>Vrai si le personnage peut lancer maintenant : en jeu, une grenade, 1 point d'action, aucune grenade en vol.</summary>
        public bool CanThrow(Unit thrower)
        {
            return !IsThrowing && gridManager != null && gridManager.Grid != null && TargetFinder.IsInPlay(thrower)
                && thrower.TryGetComponent(out UnitGrenades grenades) && grenades.HasGrenade
                && thrower.TryGetComponent(out UnitActionPoints points) && points.CanSpend(ThrowActionCost);
        }

        /// <summary>
        /// Voile d'un Ashrak (étape 118) : le soldat l'allume sur lui-même, sans viser ni faire de bruit. 1 point d'action, une fois par mission.
        /// </summary>
        public bool TryRaiseVeil(Unit soldier)
        {
            if (!CanThrow(soldier) || UnitVeil.IsVeiled(soldier))
            {
                return false;
            }
            var grenades = soldier.GetComponent<UnitGrenades>();
            if (!grenades.Data.IsWorn || !soldier.GetComponent<UnitActionPoints>().TrySpend(ThrowActionCost) || !grenades.TrySpend())
            {
                return false;
            }
            UnitVeil.Raise(soldier, grenades.Data.DeviceTurns);
            return true;
        }

        /// <summary>Trousse de secours (étape 120) : qui soigne, qui est soigné, points de vie rendus.</summary>
        public event System.Action<Unit, Unit, int> Treated;

        /// <summary>Trousse de secours (étape 120) : soigne ce voisin, ou le soldat lui-même. 1 point d'action, une fois par mission, sans bruit.</summary>
        public bool TryTreat(Unit soldier, Unit patient)
        {
            if (patient == null || !CanThrow(soldier))
            {
                return false;
            }
            var grenades = soldier.GetComponent<UnitGrenades>();
            if (grenades.Data.Deploys != FieldDeviceKind.Medkit || !soldier.GetComponent<UnitActionPoints>().TrySpend(ThrowActionCost) || !grenades.TrySpend())
            {
                return false;
            }
            int healed = MedkitRules.Treat(soldier, patient, grenades.Data.DevicePower);
            Debug.Log(LogPrefix + $"{soldier.DisplayName} ouvre sa trousse de secours : {patient.DisplayName}, +{healed} point(s) de vie.", this);
            Treated?.Invoke(soldier, patient, healed);
            return true;
        }

        /// <summary>
        /// Lancer complet (à attendre avec yield return) : dépense, vol, explosion. Ne fait rien si c'est impossible.
        /// La case visée doit avoir été vérifiée avant (GrenadeRules.CheckTarget).
        /// </summary>
        public IEnumerator Throw(Unit thrower, GridPosition target)
        {
            if (!CanThrow(thrower))
            {
                yield break;
            }

            var grenades = thrower.GetComponent<UnitGrenades>();
            if (!thrower.GetComponent<UnitActionPoints>().TrySpend(ThrowActionCost) || !grenades.TrySpend())
            {
                yield break;
            }

            IsThrowing = true;
            TacticalGrid grid = gridManager.Grid;
            GrenadeData data = grenades.Data;
            Vector3 impact = grid.GridToWorld(target);
            Debug.Log(LogPrefix + $"{thrower.DisplayName} lance une grenade en {target}.", this);

            ThrowStarted?.Invoke(thrower, thrower.transform.position + Vector3.up * 1.4f, impact, flightDuration);
            if (flightDuration > 0f)
            {
                yield return new WaitForSeconds(flightDuration);
            }

            if (data.IsDevice)
            {
                devices.Deploy(thrower, target, data); // étape 90 : ni explosion, ni bruit
                DeviceLanded?.Invoke(impact);
            }
            else
            {
                Explode(thrower, target, impact, data.Damage, data.BlastRadius, data.StunsVictims, data.DestroysCovers);
                if (data.LeavesFire)
                {
                    SetOnFire(thrower, target, data);
                }
            }

            if (delayAfterExplosion > 0f)
            {
                yield return new WaitForSeconds(delayAfterExplosion);
            }
            IsThrowing = false;
        }

        /// <summary>Étape 124 : la zone s'embrase ; les fûts et conteneurs qui s'y trouvent explosent.</summary>
        private void SetOnFire(Unit thrower, GridPosition target, GrenadeData data)
        {
            devices.Deploy(thrower, target, data);
            var covers = new List<DestructibleCover>();
            CollectDestructibleCovers(target, data.BlastRadius, data.Damage, covers);
            foreach (DestructibleCover cover in covers)
            {
                if (cover != null && cover.TryGetComponent(out ExplosiveCover explosive))
                {
                    Trigger(thrower, explosive); // sans effet s'il a déjà sauté avec son voisin
                }
            }
        }

        /// <summary>
        /// Explosion sans lancer (charge de sabotage, étape 40d) : mêmes règles qu'une grenade, avec ses propres dégâts et son rayon.
        /// </summary>
        public void Detonate(Unit source, GridPosition center, int damage, int radius)
        {
            if (gridManager != null && gridManager.Grid != null)
            {
                Explode(source, center, gridManager.Grid.GridToWorld(center), damage, radius);
            }
        }

        /// <summary>Étape 69 : un fût ou un conteneur explose. source : qui l'a provoqué (ses victimes comptent pour lui).</summary>
        public void Trigger(Unit source, ExplosiveCover cover)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null || cover == null || !cover.TryTrigger())
            {
                return;
            }
            GridPosition cell = cover.GetCell(grid);
            Debug.Log(LogPrefix + $"{cover.DisplayName} : explosion en {cell}.", this);
            Explode(source, cell, grid.GridToWorld(cell), cover.Damage, cover.BlastRadius);
        }

        /// <summary>
        /// Grenade incapacitante (étape 56) : assomme les personnages de ce camp dans la zone, sans dégâts ni destruction.
        /// Même effet et mêmes protections qu'une grenade étourdissante (bouclier personnel, super-soldats).
        /// </summary>
        public void Shock(UnitTeam victimTeam, GridPosition center, int radius)
        {
            if (gridManager != null && gridManager.Grid != null)
            {
                Explode(null, center, gridManager.Grid.GridToWorld(center), 0, radius, true, false, victimTeam);
            }
        }

        /// <summary>
        /// Tir d'un planeur (étape 68) ou d'un F-302 (étape 140) : explosion au sol qui ne blesse que les personnages choisis par isHit, et détruit
        /// les couvertures. source : le soldat qui l'a demandé (ses victimes comptent pour lui).
        /// </summary>
        public void Strafe(GridPosition center, int damage, int radius, Predicate<GridPosition> isCellHit, UnitTeam? victimTeam = null, Unit source = null)
        {
            if (gridManager != null && gridManager.Grid != null && gridManager.Grid.IsInside(center))
            {
                Explode(source, center, gridManager.Grid.GridToWorld(center), damage, radius, victimTeam: victimTeam, isCellHit: isCellHit);
            }
        }

        private void Explode(Unit thrower, GridPosition target, Vector3 impact, int damage, int radius, bool stuns = false, bool destroysCovers = true,
            UnitTeam? victimTeam = null, Predicate<GridPosition> isCellHit = null)
        {
            // 1. Rochers, caisses et murets : retirés de la scène, puis leurs cases relues (couvertures et passages à jour).
            var covers = new List<DestructibleCover>();
            if (destroysCovers)
            {
                CollectDestructibleCovers(target, radius, damage, covers, isCellHit);
            }
            // Étape 69 : les fûts et conteneurs touchés sauteront à leur tour, une fois cette explosion terminée.
            List<ExplosiveCover> chain = null;
            for (int i = 0; i < covers.Count; i++)
            {
                if (covers[i].TryGetComponent(out ExplosiveCover explosive) && explosive.TryTrigger())
                {
                    (chain ??= new List<ExplosiveCover>()).Add(explosive);
                }
                covers[i].DestroyCover();
            }
            if (covers.Count > 0)
            {
                GrenadeRules.GetBlastCells(gridManager.Grid, target, radius, blastCells);
                for (int i = 0; i < blastCells.Count; i++)
                {
                    gridManager.RescanCell(blastCells[i]);
                }
            }

            // 2. Dégâts : tout personnage de la zone, soldats compris (tir ami), sans tenir compte de la couverture.
            var victims = new List<Unit>();
            CollectVictims(target, radius, victims, isCellHit);
            if (victimTeam.HasValue)
            {
                victims.RemoveAll(victim => victim.Team != victimTeam.Value);
            }
            // L'armure encaisse d'abord ; une grenade est destructrice d'armure (1 dégât absorbé = 1 point détruit).
            var healthDamages = new List<int>(victims.Count);
            List<StunOutcome> outcomes = stuns ? new List<StunOutcome>(victims.Count) : null;
            for (int i = 0; i < victims.Count; i++)
            {
                outcomes?.Add(Stun(victims[i])); // avant les dégâts : le bouclier encore levé arrête l'effet
                healthDamages.Add(DamageRules.ApplyDamage(victims[i], damage, true, false, thrower).HealthDamage);
            }

            Debug.Log(LogPrefix + $"Explosion en {target} : {victims.Count} personnage(s) touché(s) ({damage} dégâts), "
                + $"{covers.Count} rocher(s) détruit(s).", this);
            Exploded?.Invoke(new GrenadeExplosion(thrower, target, impact, damage, victims, covers.Count, healthDamages, outcomes, radius, isCellHit));

            for (int i = 0; chain != null && i < chain.Count; i++)
            {
                GridPosition cell = chain[i].GetCell(gridManager.Grid);
                Explode(thrower, cell, gridManager.Grid.GridToWorld(cell), chain[i].Damage, chain[i].BlastRadius);
            }
        }

        /// <summary>
        /// Grenade étourdissante : le personnage perd son prochain tour, comme touché par un zat (étape 38), mais n'est jamais
        /// neutralisé. Le bouclier personnel et les super-soldats y résistent.
        /// </summary>
        private static StunOutcome Stun(Unit victim)
        {
            StunOutcome outcome = StunRules.Resolve(true, true, UnitEnergyShield.IsUp(victim), false, UnitStun.IsImmune(victim));
            if (outcome == StunOutcome.Stunned && (!victim.TryGetComponent(out UnitStun stun) || !stun.TryStun()))
            {
                return StunOutcome.None;
            }
            return outcome;
        }

        private void Awake()
        {
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (!TryGetComponent(out devices))
            {
                devices = gameObject.AddComponent<FieldDevices>(); // étape 90
            }
        }

        private void OnEnable()
        {
            if (turnManager != null)
            {
                turnManager.RegisterBlocker(this);
            }
        }

        private void OnDisable()
        {
            if (turnManager != null)
            {
                turnManager.UnregisterBlocker(this);
            }
            IsThrowing = false;
        }

        private void Start()
        {
            units.AddRange(FindObjectsByType<Unit>());
        }
    }
}
