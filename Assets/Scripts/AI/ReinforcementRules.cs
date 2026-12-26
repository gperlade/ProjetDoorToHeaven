using System;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Renforts ennemis par anneaux de transport (étape 43) : combien de vagues, quels ennemis, où se posent les anneaux.
    /// Logique pure, testée. Le déroulé dans la mission est dans ReinforcementController.
    /// </summary>
    public static class ReinforcementRules
    {
        /// <summary>Niveau de menace à partir duquel une mission à objectif a des renforts.</summary>
        public const int ObjectiveMinLevel = 2;
        /// <summary>Niveau de menace à partir duquel une élimination a des renforts, et une mission à objectif une seconde vague.</summary>
        public const int HeavyMinLevel = 6;
        /// <summary>Distance recherchée entre les anneaux et le soldat le plus proche, en cases.</summary>
        public const float IdealDistance = 10f;
        /// <summary>Distance minimale entre les anneaux et le soldat le plus proche, en cases.</summary>
        public const float MinDistance = 6f;
        /// <summary>Distance minimale entre les anneaux et la zone d'arrivée, en cases : la retraite n'est jamais bouchée.</summary>
        public const float MinArrivalZoneDistance = 5f;

        private static readonly int[] offsets = { 0, -1, 1 };

        /// <summary>Nombre de vagues de la mission (0 à 2 ; 2 à 4 pour une défense).</summary>
        public static int GetWaveCount(MissionType type, int level)
        {
            int clamped = EnemyForceRules.ClampLevel(level);
            if (type == MissionType.Defense)
            {
                return DefenseRules.GetWaveCount(level); // étape 49 : tous les ennemis arrivent en vagues
            }
            if (type == MissionType.BaseDefense)
            {
                return BaseDefenseRules.GetWaveCount(level); // étape 56 : ils entrent par notre porte
            }
            if (type == MissionType.Ambush)
            {
                return AmbushRules.GetWaveCount(level); // étape 122 : ils arrivent derrière l'équipe
            }
            if (type == MissionType.Recapture)
            {
                return 0; // étape 123 : la porte est à nous, personne d'autre ne passera
            }
            if (type == MissionType.Elimination)
            {
                return clamped >= HeavyMinLevel ? 1 : 0;
            }
            return clamped >= HeavyMinLevel ? 2 : clamped >= ObjectiveMinLevel ? 1 : 0;
        }

        /// <summary>Jusqu'à ce niveau, une vague de renforts n'a pas plus de 2 ennemis (étape 57 : le niveau 3 était un mur).</summary>
        public const int SmallWaveMaxLevel = 5;

        /// <summary>
        /// Ennemis d'une vague au plus. Les défenses gardent leurs vagues entières : tous leurs ennemis arrivent ainsi.
        /// </summary>
        public static int GetMaxWaveSize(MissionType type, int level)
        {
            if (type == MissionType.Ambush && EnemyForceRules.ClampLevel(level) <= AmbushRules.SingleWaveMaxLevel)
            {
                return 1;
            }
            bool isDefense = type == MissionType.Defense || type == MissionType.BaseDefense;
            return !isDefense && EnemyForceRules.ClampLevel(level) <= SmallWaveMaxLevel ? 2 : int.MaxValue;
        }

        /// <summary>
        /// Ennemis d'une vague : un groupe dispersé possible à ce niveau, sans les groupes uniques.
        /// Une petite escouade (2 soldats ou moins) n'affronte que 2 ennemis par vague. maxSize : voir GetMaxWaveSize.
        /// </summary>
        public static string[] DrawWave(EnemyForceTable table, int level, int squadSize, MapRandom random, int maxSize = int.MaxValue)
        {
            var possible = new List<EnemyForceGroup>();
            int total = 0;
            foreach (EnemyForceGroup group in (table ?? EnemyForceTable.CreateDefault()).Groups)
            {
                if (group != null && !group.GuardsSite && !group.OncePerMission && group.IsAvailable(EnemyForceRules.ClampLevel(level)))
                {
                    possible.Add(group);
                    total += group.Weight;
                }
            }
            string[] members = { "jaffa", "jaffa" };
            int roll = total > 0 ? random.Next(0, total) : 0;
            foreach (EnemyForceGroup group in possible)
            {
                roll -= group.Weight;
                if (roll < 0)
                {
                    members = (string[])group.Members.Clone();
                    break;
                }
            }
            int most = squadSize <= 2 ? Math.Min(2, maxSize) : maxSize;
            if (members.Length > most)
            {
                Array.Resize(ref members, most);
            }
            return members;
        }

        /// <summary>
        /// Case centrale des anneaux : un carré libre de 3 × 3 cases, plat, à ciel ouvert, à environ IdealDistance du soldat le plus
        /// proche, plutôt du côté de la zone d'arrivée (les renforts coupent la retraite). Retourne false s'il n'y en a aucun.
        /// target (étape 49) : objectif attaqué ; les anneaux se posent alors à DefenseRules.RingDistance de lui, n'importe de quel côté.
        /// </summary>
        public static bool TryChooseSite(TacticalGrid grid, IReadOnlyList<GridPosition> soldiers, IReadOnlyList<Vector2Int> arrivalZone,
            MapRandom random, out GridPosition site, GridPosition? target = null)
        {
            site = default;
            float bestScore = float.MaxValue;
            for (int z = 1; z < grid.Depth - 1; z++)
            {
                for (int x = 1; x < grid.Width - 1; x++)
                {
                    if (!IsOpenSquare(grid, x, z))
                    {
                        continue;
                    }
                    float toSoldier = float.MaxValue;
                    for (int i = 0; i < soldiers.Count; i++)
                    {
                        toSoldier = Mathf.Min(toSoldier, Distance(x, z, soldiers[i].X, soldiers[i].Z));
                    }
                    float toArrival = 0f;
                    if (arrivalZone != null && arrivalZone.Count > 0)
                    {
                        toArrival = float.MaxValue;
                        for (int i = 0; i < arrivalZone.Count; i++)
                        {
                            toArrival = Mathf.Min(toArrival, Distance(x, z, arrivalZone[i].x, arrivalZone[i].y));
                        }
                        if (toArrival < MinArrivalZoneDistance)
                        {
                            continue;
                        }
                    }
                    if (toSoldier < MinDistance)
                    {
                        continue;
                    }
                    float score = target.HasValue
                        ? Mathf.Abs(Distance(x, z, target.Value.X, target.Value.Z) - DefenseRules.RingDistance) + 3f * random.NextFloat()
                        : Mathf.Abs(toSoldier - IdealDistance) + 0.2f * toArrival + 2f * random.NextFloat();
                    if (score < bestScore)
                    {
                        bestScore = score;
                        site = new GridPosition(x, z);
                    }
                }
            }
            return bestScore < float.MaxValue;
        }

        /// <summary>Cases d'arrivée autour du centre : le centre, puis les voisines, en sautant les cases prises. Peut être plus courte que count.</summary>
        public static List<GridPosition> GetArrivalCells(TacticalGrid grid, GridPosition site, int count)
        {
            var cells = new List<GridPosition>();
            for (int radius = 0; radius <= 3 && cells.Count < count; radius++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != radius || cells.Count >= count)
                        {
                            continue;
                        }
                        var cell = new GridPosition(site.X + dx, site.Z + dz);
                        if (grid.TryGetCell(cell, out GridCell gridCell) && gridCell.IsWalkable && !gridCell.IsOccupied
                            && Mathf.Abs(gridCell.SurfaceHeight - grid.GetCell(site).SurfaceHeight) < 0.6f)
                        {
                            cells.Add(cell);
                        }
                    }
                }
            }
            return cells;
        }

        private static bool IsOpenSquare(TacticalGrid grid, int centerX, int centerZ)
        {
            float height = grid.GetCell(new GridPosition(centerX, centerZ)).SurfaceHeight;
            foreach (int dz in offsets)
            {
                foreach (int dx in offsets)
                {
                    GridCell cell = grid.GetCell(new GridPosition(centerX + dx, centerZ + dz));
                    if (!cell.IsWalkable || cell.IsOccupied || cell.HasAnyEdge || grid.HasUpperLevel(centerX + dx, centerZ + dz)
                        || Mathf.Abs(cell.SurfaceHeight - height) > 0.05f)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static float Distance(int x, int z, int otherX, int otherZ)
        {
            float dx = x - otherX;
            float dz = z - otherZ;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>Ce que les renforts font au début d'une phase ennemie.</summary>
    public enum ReinforcementStep
    {
        /// <summary>Rien ce tour-ci.</summary>
        None,
        /// <summary>Les anneaux s'allument : la vague arrivera au prochain tour ennemi.</summary>
        Announce,
        /// <summary>La vague annoncée arrive.</summary>
        Arrive
    }

    /// <summary>
    /// Calendrier des vagues (logique pure) : la première est annoncée à la fin du tour où elle est déclenchée et arrive au tour ennemi
    /// suivant. Une vague suivante laisse un répit (un tour en général) après l'arrivée de la précédente, puis est annoncée de même.
    /// </summary>
    public sealed class ReinforcementSchedule
    {
        private readonly int restTurns;
        private int waveCount;
        private int restLeft;

        /// <summary>restTurnsBetweenWaves : phases ennemies sans rien entre l'arrivée d'une vague et l'annonce de la suivante.</summary>
        public ReinforcementSchedule(int waves, int restTurnsBetweenWaves = 1)
        {
            waveCount = Math.Max(0, waves);
            restTurns = Math.Max(0, restTurnsBetweenWaves);
        }

        /// <summary>Vagues pas encore arrivées, celle qui est annoncée comprise.</summary>
        public int WavesLeft => Math.Max(0, waveCount - NextWave);

        /// <summary>Plus aucune vague après celle qui est déjà annoncée.</summary>
        public void Stop()
        {
            waveCount = Math.Min(waveCount, NextWave + (IsIncoming ? 1 : 0));
        }

        /// <summary>Numéro de la prochaine vague (0 pour la première), annoncée ou non.</summary>
        public int NextWave { get; private set; }

        /// <summary>Vrai entre l'annonce et l'arrivée.</summary>
        public bool IsIncoming { get; private set; }

        /// <summary>Vagues prévues et phases de répit restantes, enregistrées avec la mission (étape 55).</summary>
        public int WaveCount => waveCount;
        public int RestLeft => restLeft;

        /// <summary>Remet le calendrier enregistré avec la mission.</summary>
        public void Restore(int waves, int nextWave, bool isIncoming, int rest)
        {
            waveCount = Math.Max(0, waves);
            NextWave = Math.Max(0, nextWave);
            IsIncoming = isIncoming;
            restLeft = Math.Max(0, rest);
        }

        /// <summary>À appeler une fois au début de chaque phase ennemie. isTriggered : l'escouade a déclenché les renforts.</summary>
        public ReinforcementStep Advance(bool isTriggered)
        {
            if (IsIncoming)
            {
                IsIncoming = false;
                NextWave++;
                restLeft = restTurns;
                return ReinforcementStep.Arrive;
            }
            if (!isTriggered || NextWave >= waveCount)
            {
                return ReinforcementStep.None;
            }
            if (restLeft > 0)
            {
                restLeft--;
                return ReinforcementStep.None;
            }
            IsIncoming = true;
            return ReinforcementStep.Announce;
        }

        /// <summary>
        /// La vague annoncée est arrêtée par l'iris (étape 72). La suivante garde son horaire : elle est annoncée au même moment que si
        /// celle-ci était arrivée.
        /// </summary>
        public bool Block()
        {
            if (!IsIncoming)
            {
                return false;
            }
            IsIncoming = false;
            NextWave++;
            restLeft = restTurns + 1; // la phase où elle serait arrivée, puis le répit normal
            return true;
        }

        /// <summary>L'annonce n'a pas eu lieu (planeur sans cible, étape 68) : on réessaie à la phase suivante.</summary>
        public void Postpone()
        {
            IsIncoming = false;
        }

        /// <summary>La vague annoncée ne peut pas arriver (aucune place pour les anneaux) : elle est annulée.</summary>
        public void Cancel()
        {
            if (IsIncoming)
            {
                IsIncoming = false;
                NextWave++;
            }
        }
    }
}
