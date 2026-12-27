using System.Collections;
using System.Collections.Generic;
using System.IO;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Deployment;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Outils communs aux tests de mission en mode Play : lancement de la scène avec une mission et une graine choisies,
    /// placement direct des personnages, porte, fin de tour.
    /// </summary>
    public abstract class MissionPlayModeTestBase
    {
        protected const string MissionScene = "CombatTest";

        protected MissionMapBuilder builder;
        protected MissionController mission;
        protected ExtractionController extraction;
        protected InteractController interact;
        protected UnitSelectionController selection;
        protected TurnManager turns;
        protected TacticalGrid grid;

        /// <summary>Préférences de départ, sans lire ni écrire celles du joueur (sa vitesse de combat changerait les tests).</summary>
        [SetUp]
        public void SetUpOptions()
        {
            GameOptionsStore.UseForTests(new GameOptions { showTips = false, autoNextSoldier = false, actionCamera = 0 }); // chaque test choisit son soldat et garde sa vue
            // Un dossier de sauvegarde à part : un test ne touche jamais aux parties du joueur.
            CampaignSaveSystem.DefaultFolderForTests = Path.Combine(Application.temporaryCachePath, 
                "PlayModeTestSaves_" + System.Diagnostics.Process.GetCurrentProcess().Id);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            MissionMapBuilder.PlanOverrideForTests = null;
            CampaignSession.End();
            MissionRecorder.SnapshotOverrideForTests = null;
            if (Directory.Exists(CampaignSaveSystem.DefaultFolderForTests))
            {
                Directory.Delete(CampaignSaveSystem.DefaultFolderForTests, true);
            }
            CampaignSaveSystem.DefaultFolderForTests = null;
        }

        protected static Dictionary<int, List<Unit>> GetGroups()
        {
            var groups = new Dictionary<int, List<Unit>>();
            foreach (Unit enemy in Object.FindAnyObjectByType<EnemyAwareness>().Enemies)
            {
                int id = enemy.GetComponent<EnemyGroupMember>().GroupId;
                if (!groups.TryGetValue(id, out List<Unit> members))
                {
                    groups[id] = members = new List<Unit>();
                }
                members.Add(enemy);
            }
            Assert.AreEqual(3, groups.Count);
            return groups;
        }

        protected static void SetBehavior(List<Unit> group, EnemyGroupBehavior behavior)
        {
            foreach (Unit member in group)
            {
                EnemyGroupMember info = member.GetComponent<EnemyGroupMember>();
                info.Configure(info.GroupId, behavior, info.Home);
            }
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        protected static CampaignState BeginCampaign(MissionType type, int seed)
        {
            // Partie d'essai (numéro de campagne 0) : jamais écrite sur le disque.
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1 };
            state.soldiers.Add(new SoldierRecord { id = 1, name = "Essai Un", classId = "Class_Soldat" });
            state.soldiers.Add(new SoldierRecord { id = 2, name = "Essai Deux", classId = "Class_Archeologue" });
            state.nextSoldierId = 3;
            CampaignSession.Begin(state);
            CampaignSession.BeginMission(new[] { 1, 2 }, "G2R-604", MissionScene, MissionPlanner.CreatePlan(null, false, seed, type));
            return state;
        }

        /// <summary>Charge la base (partie d'essai si aucune n'est en cours) et lit les nouvelles, qui bloquent les autres fenêtres.</summary>
        protected static IEnumerator LoadBase(bool readNews = true)
        {
            yield return SceneManager.LoadSceneAsync("Base", LoadSceneMode.Single);
            yield return null;
            while (readNews && CampaignSession.Current.storyNews.Count > 0)
            {
                ContinueNews();
            }
        }

        /// <summary>CONTINUER de la fenêtre des nouvelles (bilan mensuel, histoire, fin de campagne).</summary>
        protected static void ContinueNews()
        {
            Assert.IsTrue(Object.FindAnyObjectByType<FundingReportHud>().IsOpen);
            // Une décision (étape 65) : le second choix est toujours gratuit dans les fichiers du projet.
            GameObject choice = GameObject.Find("DecisionButton_2");
            (choice != null ? choice : GameObject.Find("FundingReportContinueButton")).GetComponent<Button>().onClick.Invoke();
        }

        protected IEnumerator StartMission(MissionType type, int seed, int threatLevel = 1, System.Action<MissionPlan> configure = null)
        {
            MissionPlan plan = MissionPlanner.CreatePlan(null, false, seed, type);
            plan.timeOfDay = TimeOfDay.Day;
            plan.threatLevel = threatLevel;
            configure?.Invoke(plan);
            MissionMapBuilder.PlanOverrideForTests = plan;
            AsyncOperation loading = SceneManager.LoadSceneAsync(MissionScene, LoadSceneMode.Single);
            while (!loading.isDone)
            {
                yield return null;
            }
            yield return null;
            yield return null;
            builder = Object.FindAnyObjectByType<MissionMapBuilder>();
            mission = Object.FindAnyObjectByType<MissionController>();
            extraction = Object.FindAnyObjectByType<ExtractionController>();
            interact = Object.FindAnyObjectByType<InteractController>();
            selection = Object.FindAnyObjectByType<UnitSelectionController>();
            turns = Object.FindAnyObjectByType<TurnManager>();
            grid = Object.FindAnyObjectByType<GridManager>().Grid;
            Assert.AreEqual(type, mission.Type);
            Assert.IsTrue(Object.FindAnyObjectByType<DeploymentController>().StartMission());
            yield return null;
        }

        protected List<Unit> SquadUnits()
        {
            var squad = new List<Unit>();
            foreach (Unit unit in selection.Units)
            {
                if (!unit.IsCaptive)
                {
                    squad.Add(unit);
                }
            }
            return squad;
        }

        /// <summary>
        /// Laisse seulement les derniers ennemis de la carte (les autres sont retirés sans fin de mission). Ceux qui restent attendent
        /// sur place : une patrouille finirait par trouver l'escouade pendant un test de plusieurs tours.
        /// </summary>
        protected void RemoveEnemies(int kept)
        {
            var enemies = new List<Unit>();
            foreach (Unit unit in Object.FindObjectsByType<Unit>())
            {
                if (unit.Team == UnitTeam.Enemy && !unit.IsEliminated)
                {
                    enemies.Add(unit);
                }
            }
            // Les ennemis présents d'abord : une réserve gardée à leur place ne serait jamais sur la carte. Puis les plus loin de l'escouade : l'ordre
            // de FindObjectsByType change d'une fois à l'autre, et le même test garderait tantôt un ennemi du bout de la carte, tantôt un voisin.
            List<Unit> soldiers = SquadUnits();
            enemies.Sort((first, second) => CompareKept(first, second, soldiers));
            SetBehavior(enemies.GetRange(0, Mathf.Min(kept, enemies.Count)), EnemyGroupBehavior.Assault);
            for (int i = kept; i < enemies.Count; i++)
            {
                enemies[i].MarkEliminated();
            }
        }

        private static int CompareKept(Unit first, Unit second, List<Unit> soldiers)
        {
            int byPresence = TargetFinder.IsInPlay(second).CompareTo(TargetFinder.IsInPlay(first));
            int byDistance = byPresence != 0 ? byPresence : GetSquadDistance(second, soldiers).CompareTo(GetSquadDistance(first, soldiers));
            int byColumn = byDistance != 0 ? byDistance : first.GridPosition.X.CompareTo(second.GridPosition.X);
            return byColumn != 0 ? byColumn : first.GridPosition.Z.CompareTo(second.GridPosition.Z);
        }

        /// <summary>Cases entre cet ennemi et le soldat le plus proche.</summary>
        private static int GetSquadDistance(Unit enemy, List<Unit> soldiers)
        {
            int nearest = int.MaxValue;
            foreach (Unit soldier in soldiers)
            {
                nearest = Mathf.Min(nearest, Mathf.Max(Mathf.Abs(enemy.GridPosition.X - soldier.GridPosition.X),
                    Mathf.Abs(enemy.GridPosition.Z - soldier.GridPosition.Z)));
            }
            return nearest;
        }

        /// <summary>Ennemis encore en jeu.</summary>
        protected static List<Unit> Enemies()
        {
            var enemies = new List<Unit>();
            foreach (Unit enemy in Object.FindAnyObjectByType<EnemyAwareness>().Enemies)
            {
                if (TargetFinder.IsInPlay(enemy))
                {
                    enemies.Add(enemy);
                }
            }
            return enemies;
        }

        /// <summary>Met ce soldat à terre.</summary>
        protected static void Down(Unit unit)
        {
            Health health = unit.GetComponent<Health>();
            health.TakeDamage(health.Current);
        }

        protected static Unit LastEnemy()
        {
            List<Unit> enemies = Enemies();
            Assert.IsNotEmpty(enemies);
            return enemies[0];
        }

        protected void PlaceNextTo(Unit unit, GridPosition target)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var cell = new GridPosition(target.X + dx, target.Z + dz);
                    if (grid.TryGetCell(cell, out GridCell gridCell) && gridCell.IsWalkable && !gridCell.IsOccupied
                        && InteractionRules.CanReach(grid, cell, target))
                    {
                        Assert.IsTrue(unit.PlaceAt(cell));
                        return;
                    }
                }
            }
            Assert.Fail($"aucune case libre à côté de {target}");
        }

        /// <summary>Change le type d'un ennemi (« jaffa », « kull »…), comme au lancement d'une mission.</summary>
        protected static void SetType(Unit enemy, string key)
        {
            foreach (EnemyTypeData type in Resources.FindObjectsOfTypeAll<EnemyTypeData>())
            {
                if (type.Key == key)
                {
                    enemy.GetComponent<UnitEnemyType>().Configure(type);
                    return;
                }
            }
            Assert.Fail("type d'ennemi non chargé : " + key);
        }

        protected GridPosition FreeArrivalCell()
        {
            foreach (Vector2Int cell in builder.Layout.DeploymentCells)
            {
                var position = new GridPosition(cell.x, cell.y);
                bool inVortex = builder.Vortex != null && !extraction.IsGateOpen && System.Linq.Enumerable.Contains(builder.Vortex.Cells, cell); // étape 142
                if (!grid.IsOccupied(position) && !inVortex)
                {
                    return position;
                }
            }
            Assert.Fail("zone d'arrivée pleine");
            return default;
        }

        protected IEnumerator OpenGate(Unit dialer)
        {
            PlaceNextTo(dialer, new GridPosition(builder.Layout.DialDeviceCell.x, builder.Layout.DialDeviceCell.y));
            foreach (Unit soldier in SquadUnits())
            {
                if (builder.Vortex != null && builder.Vortex.Contains(soldier))
                {
                    Assert.IsTrue(soldier.PlaceAt(FreeArrivalCell())); // étape 142 : personne devant le vortex
                }
            }
            dialer.GetComponent<UnitActionPoints>().Refill();
            selection.Select(dialer);
            Assert.AreEqual("COMPOSER LA PORTE", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(extraction.IsGateOpen);
            Assert.IsTrue(Object.FindAnyObjectByType<StargateView>().IsOpen);
            yield return null;
        }

        protected IEnumerator LeaveThroughGate(Unit unit)
        {
            if (!extraction.IsInArrivalZone(unit))
            {
                Assert.IsTrue(unit.PlaceAt(FreeArrivalCell()));
            }
            unit.GetComponent<UnitActionPoints>().Refill();
            selection.Select(unit);
            Assert.AreSame(unit, selection.SelectedUnit);
            Assert.AreEqual("PASSER LA PORTE", interact.Available?.Label);
            Assert.IsTrue(interact.TryInteract());
            Assert.IsTrue(unit.IsEvacuated);
            yield return null;
        }

        /// <summary>Fin du tour du joueur, phase ennemie, puis tour suivant.</summary>
        protected IEnumerator EndTurn()
        {
            int next = turns.TurnNumber + 1;
            yield return WaitUntil(() => turns.CanEndTurn, "fin de tour impossible");
            Assert.IsTrue(turns.EndTurn());
            yield return WaitUntil(() => turns.TurnNumber == next && turns.IsPlayerTurn, $"le tour {next} n'a pas commencé");
        }

        protected static IEnumerator WaitUntil(System.Func<bool> condition, string message)
        {
            float limit = Time.realtimeSinceStartup + 20f;
            while (!condition())
            {
                Assert.Less(Time.realtimeSinceStartup, limit, message);
                yield return null;
            }
        }
        /// <summary>
        /// Une ligne droite de cases libres, au sol, à la même hauteur et sans rien entre elles (pour placer un tireur et une cible).
        /// </summary>
        protected List<GridPosition> FindOpenLane(int length)
        {
            for (int z = 1; z < grid.Depth - 1; z++)
            {
                var lane = new List<GridPosition>();
                for (int x = 1; x < grid.Width - 1; x++)
                {
                    var position = new GridPosition(x, z);
                    GridCell cell = grid.GetCell(position);
                    bool free = cell.IsWalkable && !cell.IsOccupied && cell.ObstacleCover == CoverLevel.None
                        && (lane.Count == 0 || (Mathf.Approximately(cell.SurfaceHeight, grid.GetCell(lane[0]).SurfaceHeight)
                            && !grid.TryGetClosedDoorBetween(lane[lane.Count - 1], position, out _)
                            && !IsWallBetween(lane[lane.Count - 1], position)));
                    if (!free)
                    {
                        lane.Clear();
                        continue;
                    }
                    lane.Add(position);
                    if (lane.Count == length)
                    {
                        return lane;
                    }
                }
            }
            Assert.Fail($"aucune ligne libre de {length} cases");
            return null;
        }

        private static bool IsWallBetween(GridPosition from, GridPosition to)
        {
            Vector3 start = new Vector3(from.X + 0.5f, 0f, from.Z + 0.5f);
            Vector3 end = new Vector3(to.X + 0.5f, 0f, to.Z + 0.5f);
            return Physics.Linecast(start + Vector3.up * 0.8f, end + Vector3.up * 0.8f, ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
