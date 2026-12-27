using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Habitants cachés dans un village ou une mine tenus par l'ennemi (étape 149), créé par MissionMapBuilder. On les voit quand un soldat voit
    /// leur case ; un soldat voisin peut leur parler (touche 0, 1 point d'action). Leur aide est choisie par InhabitantHelpRules, et ils s'enfuient.
    /// Une explosion tue ceux que l'équipe a trouvés ; les autres sont bien cachés.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InhabitantController : MonoBehaviour, IMissionInteraction
    {
        private const string LogPrefix = "[InhabitantController] ";

        private readonly List<Villager> people = new List<Villager>();
        private readonly List<string> texts = new List<string>();
        private TurnManager turns;
        private GridManager gridManager;
        private SquadVision vision;
        private UnitSelectionController selection;
        private GrenadeThrower explosives;
        private GridPosition arrival;
        private InhabitantHelp given;
        private int naquadah;
        private int trinium;

        /// <summary>Habitants de la mission en cours ; null s'il n'y en a pas.</summary>
        public static InhabitantController Active { get; private set; }

        /// <summary>Un soldat vient de voir un habitant caché.</summary>
        public static event Action<Villager> Found;

        /// <summary>Un habitant vient d'aider l'équipe : celui qui lui a parlé, et ce qu'il a fait.</summary>
        public static event Action<Unit, string> Helped;

        /// <summary>Un habitant vient d'être tué par une explosion : sa position.</summary>
        public static event Action<Vector3> Killed;

        /// <summary>Un habitant a montré où sont les ennemis : une silhouette pour chacun (EnemyGhostView).</summary>
        public static event Action EnemiesShown;

        /// <summary>L'état a changé (l'interface se met à jour).</summary>
        public event Action Changed;

        public IReadOnlyList<Villager> People => people;
        /// <summary>Des mineurs captifs, et non des villageois.</summary>
        public bool AreMiners { get; private set; }

        /// <summary>Ils ont parlé à un soldat.</summary>
        public int Met => Count(VillagerState.Saved);
        /// <summary>Tués par nos explosions : le pays nous le reproche.</summary>
        public int Victims { get; private set; }
        /// <summary>Encore sur la carte, trouvés ou non.</summary>
        public int Remaining => Count(VillagerState.Waiting);
        /// <summary>Encore sur la carte et déjà vus : on peut aller leur parler.</summary>
        public int Waiting
        {
            get
            {
                int count = 0;
                foreach (Villager person in people)
                {
                    count += IsWaiting(person) ? 1 : 0;
                }
                return count;
            }
        }

        public string Label => AreMiners ? "PARLER AU MINEUR" : "PARLER À L'HABITANT";
        public int Priority => 13; // après l'objectif, le DHD et une cache, avant un blessé à porter

        /// <summary>Trouvé, et encore là.</summary>
        public static bool IsWaiting(Villager person) => person.State == VillagerState.Waiting && person.IsShown;

        public void Initialize(IEnumerable<Villager> inhabitants, bool miners, TurnManager turnManager, GridManager grid, SquadVision squadVision,
            UnitSelectionController squad, GrenadeThrower thrower, GridPosition arrivalCell)
        {
            people.AddRange(inhabitants);
            AreMiners = miners;
            turns = turnManager;
            gridManager = grid;
            vision = squadVision;
            selection = squad;
            explosives = thrower;
            arrival = arrivalCell;
            foreach (Villager person in people)
            {
                person.SetShown(false);
            }
        }

        // ───────────── Parler ─────────────

        public bool CanInteract(Unit unit) => unit != null && !unit.IsCaptive && unit.IsPlacedOnGrid && FindBeside(unit) != null;

        public void Interact(Unit unit)
        {
            Villager person = FindBeside(unit);
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (person == null || grid == null)
            {
                return;
            }
            texts.Clear();
            for (int i = InhabitantHelpRules.GetHelpCount(UnitClass.CanDecipher(unit)); i > 0; i--)
            {
                texts.Add(Help(unit, grid));
            }
            person.SetShown(true);
            person.Leave(grid, VillagerState.Saved, VillagerEscape.FindWayOut(grid, person.Cell, arrival));
            string text = string.Join("\n", texts);
            Debug.Log(LogPrefix + $"{unit.DisplayName} parle à un habitant en {person.Cell} : {string.Join(", ", texts)}.", this);
            Helped?.Invoke(unit, text);
            Changed?.Invoke();
        }

        private Villager FindBeside(Unit unit)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            foreach (Villager person in people)
            {
                if (person.State == VillagerState.Waiting && InteractionRules.CanReach(grid, unit.GridPosition, person.Cell))
                {
                    return person;
                }
            }
            return null;
        }

        /// <summary>Une aide : la plus utile maintenant.</summary>
        private string Help(Unit speaker, TacticalGrid grid)
        {
            int hidden = CountHiddenEnemies();
            InhabitantHelp help = InhabitantHelpRules.Choose(given, GetWorstWound(speaker, grid), hidden);
            given |= help;
            int count = 0;
            switch (help)
            {
                case InhabitantHelp.Herbs:
                    count = InhabitantHelpRules.HerbsHealing;
                    foreach (Unit soldier in selection.Units)
                    {
                        if (CanBeTreated(speaker, soldier, grid))
                        {
                            soldier.GetComponent<Health>().Heal(count);
                        }
                    }
                    break;
                case InhabitantHelp.Intel:
                    count = hidden;
                    EnemiesShown?.Invoke();
                    break;
                case InhabitantHelp.Gift:
                    AddGift();
                    break;
            }
            return InhabitantHelpRules.Format(help, count, AreMiners);
        }

        private void AddGift()
        {
            (int naquadah, int trinium) gift = InhabitantHelpRules.GetGift(AreMiners);
            naquadah += gift.naquadah;
            trinium += gift.trinium;
        }

        private int GetWorstWound(Unit speaker, TacticalGrid grid)
        {
            int worst = 0;
            for (int i = 0; selection != null && i < selection.Units.Count; i++)
            {
                if (CanBeTreated(speaker, selection.Units[i], grid))
                {
                    Health health = selection.Units[i].GetComponent<Health>();
                    worst = Mathf.Max(worst, health.Max - health.Current);
                }
            }
            return worst;
        }

        private static bool CanBeTreated(Unit speaker, Unit soldier, TacticalGrid grid)
        {
            return TargetFinder.IsInPlay(soldier) && !soldier.IsVehicle && !soldier.IsDowned && soldier.IsPlacedOnGrid && soldier.TryGetComponent(out Health _)
                && InteractionRules.CanReach(grid, speaker.GridPosition, soldier.GridPosition);
        }

        /// <summary>Ennemis sur la carte que l'équipe ne voit pas. L'Ashrak n'en fait pas partie : personne ne l'a vu passer.</summary>
        private int CountHiddenEnemies()
        {
            int count = 0;
            for (int i = 0; vision != null && i < vision.Enemies.Count; i++)
            {
                count += CanBeShown(vision.Enemies[i]) ? 1 : 0;
            }
            return count;
        }

        /// <summary>Vrai si un habitant peut dire où est cet ennemi.</summary>
        public static bool CanBeShown(UnitVisibility enemy)
        {
            return enemy != null && !enemy.IsVisible && TargetFinder.IsInPlay(enemy.Unit) && enemy.Unit.IsPlacedOnGrid && !UnitCloak.IsCloaked(enemy.Unit);
        }

        // ───────────── Les trouver, les perdre ─────────────

        // Start : la grille connaît le terrain.
        private void Start()
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            foreach (Villager person in people)
            {
                person.Occupy(grid);
            }
            if (vision != null)
            {
                vision.SeenCellsChanged += LookForPeople;
            }
            if (turns != null)
            {
                turns.PhaseChanged += OnPhaseChanged;
            }
            if (explosives != null)
            {
                explosives.Exploded += OnExploded;
            }
        }

        private void OnEnable() => Active = this;

        private void OnDisable()
        {
            if (Active == this)
            {
                Active = null;
            }
        }

        private void OnDestroy()
        {
            if (vision != null)
            {
                vision.SeenCellsChanged -= LookForPeople;
            }
            if (turns != null)
            {
                turns.PhaseChanged -= OnPhaseChanged;
            }
            if (explosives != null)
            {
                explosives.Exploded -= OnExploded;
            }
        }

        private void OnPhaseChanged(TurnPhase phase) => LookForPeople();

        /// <summary>Ceux dont un soldat voit la case se montrent, et restent visibles.</summary>
        private void LookForPeople()
        {
            if (turns != null && (turns.IsDeployment || turns.IsRestoring))
            {
                return;
            }
            bool changed = false;
            foreach (Villager person in people)
            {
                if (person.State == VillagerState.Waiting && !person.IsShown && vision.IsCellSeen(person.Cell))
                {
                    person.SetShown(true);
                    changed = true;
                    Debug.Log(LogPrefix + $"Un habitant est trouvé en {person.Cell}.", this);
                    Found?.Invoke(person);
                }
            }
            if (changed)
            {
                Changed?.Invoke();
            }
        }

        private void OnExploded(GrenadeExplosion explosion)
        {
            if (explosion.Damage <= 0)
            {
                return; // une grenade étourdissante ne tue personne
            }
            bool changed = false;
            foreach (Villager person in people)
            {
                if (!IsWaiting(person) || !explosion.Reaches(person.Cell))
                {
                    continue;
                }
                changed = true;
                bool isOurFault = explosion.Thrower != null && explosion.Thrower.Team == UnitTeam.Player; // sans auteur : le planeur ennemi
                Victims += isOurFault ? 1 : 0;
                Killed?.Invoke(person.transform.position);
                person.Leave(gridManager != null ? gridManager.Grid : null, VillagerState.Lost, null);
                Debug.Log(LogPrefix + $"Un habitant est tué par une explosion en {person.Cell}.", this);
            }
            if (changed)
            {
                Changed?.Invoke();
            }
        }

        /// <summary>Habitants qu'une explosion sur ces cases tuerait, parmi ceux que le joueur a vus.</summary>
        public int CountInBlast(IReadOnlyList<GridPosition> cells)
        {
            int count = 0;
            foreach (Villager person in people)
            {
                count += IsWaiting(person) && VillagerEscape.Contains(cells, person.Cell) ? 1 : 0;
            }
            return count;
        }

        /// <summary>Avertissement avant de lancer ou de tirer (vide : personne).</summary>
        public static string FormatBlastWarning(IReadOnlyList<GridPosition> cells)
        {
            return Active == null ? string.Empty : VillagerEscape.FormatBlastWarning(Active.CountInBlast(cells),
                Active.AreMiners ? "mineur" : "habitant", Active.AreMiners ? "mineurs" : "habitants");
        }

        // ───────────── Textes, bilan, sauvegarde ─────────────

        /// <summary>Ligne du panneau de l'objectif (vide : plus personne).</summary>
        public string FormatHud()
        {
            int waiting = Waiting, hidden = Remaining - waiting;
            if (waiting + hidden == 0)
            {
                return string.Empty;
            }
            string text = AreMiners ? "Mineurs captifs : " : "Habitants : ";
            return text + (waiting > 0 ? $"{waiting} à qui parler" : string.Empty) + (waiting > 0 && hidden > 0 ? ", " : string.Empty)
                + (hidden > 0 ? $"{hidden} à trouver" : string.Empty);
        }

        /// <summary>
        /// Bilan de la mission. anyoneHome : quelqu'un rentre, avec ce que les habitants ont donné. Zone sécurisée : ceux qui restent sortent de leur
        /// cachette et aident aussi, sans que personne ait à les chercher.
        /// </summary>
        public InhabitantReport CreateReport(bool zoneSecured, bool anyoneHome)
        {
            int late = zoneSecured ? Remaining : 0;
            bool address = (given & InhabitantHelp.Address) != 0;
            int gifts = late;
            if (late > 0 && !address)
            {
                address = true;
                gifts--;
            }
            (int naquadah, int trinium) gift = InhabitantHelpRules.GetGift(AreMiners);
            return new InhabitantReport
            {
                total = people.Count,
                helped = Met + late,
                victims = Victims,
                miners = AreMiners,
                freed = zoneSecured && Victims == 0,
                address = address && anyoneHome,
                naquadah = anyoneHome ? naquadah + gift.naquadah * gifts : 0,
                trinium = anyoneHome ? trinium + gift.trinium * gifts : 0
            };
        }

        internal InhabitantSnapshot Capture()
        {
            var saved = new InhabitantSnapshot { given = given, naquadah = naquadah, trinium = trinium, victims = Victims };
            foreach (Villager person in people)
            {
                saved.states.Add((int)person.State);
                saved.found.Add(person.IsShown);
            }
            return saved;
        }

        internal void RestoreState(InhabitantSnapshot saved)
        {
            if (saved == null || saved.states == null || saved.found == null)
            {
                return;
            }
            given = saved.given;
            naquadah = saved.naquadah;
            trinium = saved.trinium;
            Victims = saved.victims;
            for (int i = 0; i < people.Count && i < saved.states.Count && i < saved.found.Count; i++)
            {
                people[i].SetShown(saved.found[i]);
                if (saved.states[i] != (int)VillagerState.Waiting)
                {
                    people[i].Leave(gridManager != null ? gridManager.Grid : null, (VillagerState)saved.states[i], null);
                }
            }
            Changed?.Invoke();
        }

        private int Count(VillagerState state)
        {
            int count = 0;
            foreach (Villager person in people)
            {
                count += person.State == state ? 1 : 0;
            }
            return count;
        }
    }
}
