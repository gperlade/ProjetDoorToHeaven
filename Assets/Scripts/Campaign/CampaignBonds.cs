using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>Un niveau de lien entre deux soldats (étape 64), réglable dans CampaignSettings.</summary>
    [Serializable]
    public sealed class BondLevel
    {
        [Tooltip("Nom du niveau, au pluriel (« Coéquipiers »).")]
        public string name = string.Empty;
        [Tooltip("Points de cohésion à atteindre.")]
        [Min(1)] public int points = 1;
        [Tooltip("Visée en plus quand les deux soldats sont proches.")]
        [Range(0, 30)] public int aim;
        [Tooltip("Malus des tirs ennemis contre eux quand ils sont proches.")]
        [Range(0, 30)] public int defense;

        public BondLevel()
        {
        }

        public BondLevel(string name, int points, int aim, int defense)
        {
            this.name = name;
            this.points = points;
            this.aim = aim;
            this.defense = defense;
        }
    }

    /// <summary>Réglages des binômes (étape 64), créés par CampaignSettings.StoryRules.</summary>
    public sealed class BondRules
    {
        /// <summary>Distance pour que le lien agisse, en cases (diagonales comprises).</summary>
        public int Radius = 6;
        /// <summary>Points gagnés ensemble : par mission, en plus si elle est gagnée, par expédition.</summary>
        public int MissionPoints = 1;
        public int VictoryPoints = 1;
        public int ExpeditionPoints = 2;
        /// <summary>Quand l'un tombe, l'autre vise mieux pendant quelques tours.</summary>
        public int FallenAim = 10;
        public int FallenTurns = 2;
        public IReadOnlyList<BondLevel> Levels = CreateDefaultLevels();

        public static BondLevel[] CreateDefaultLevels() => new[]
        {
            new BondLevel("Coéquipiers", 4, 5, 0),
            new BondLevel("Compagnons d'armes", 12, 5, 5),
            new BondLevel("Inséparables", 24, 10, 10)
        };

        /// <summary>Niveau atteint : 0 (aucun) à Levels.Count.</summary>
        public int GetLevel(int points)
        {
            int level = 0;
            while (level < Levels.Count && points >= Levels[level].points)
            {
                level++;
            }
            return level;
        }

        /// <summary>Niveau 1, 2, 3… ; null s'il n'existe pas.</summary>
        public BondLevel Find(int level) => level > 0 && level <= Levels.Count ? Levels[level - 1] : null;
    }

    /// <summary>Ce que deux soldats ont vécu ensemble.</summary>
    [Serializable]
    public sealed class SoldierBond
    {
        public int first;
        public int second;
        public int points;
        /// <summary>Vrai une fois qu'ils forment un binôme : un soldat n'en a qu'un.</summary>
        public bool paired;

        public bool Has(int soldierId) => first == soldierId || second == soldierId;
        public int GetOther(int soldierId) => first == soldierId ? second : first;
    }

    /// <summary>Binôme formé ou renforcé, à annoncer dans un rapport.</summary>
    [Serializable]
    public sealed class BondNews
    {
        public int first;
        public int second;
        public int level;
        /// <summary>Vrai si le binôme vient de se former ; faux s'il gagne un niveau.</summary>
        public bool isNew;
    }

    /// <summary>
    /// Binômes (étape 64), logique pure et testable. Comme les liens de XCOM 2 et les équipes SG : deux soldats qui partent souvent
    /// ensemble apprennent à se connaître. Leur cohésion monte à chaque mission et expédition ; assez haute, ils forment un binôme et
    /// combattent mieux quand ils sont proches (UnitBond). Un soldat n'a qu'un binôme, jusqu'à la mort ou au départ de l'un des deux.
    /// </summary>
    public static class CampaignBonds
    {
        /// <summary>
        /// Ces soldats reviennent ensemble : leur cohésion monte, des binômes se forment ou se renforcent. Les morts et les prisonniers
        /// sont ignorés. Retourne ce qu'il faut annoncer (liste vide sinon, ou sans règle).
        /// </summary>
        public static List<BondNews> AddShared(CampaignState state, IReadOnlyList<int> soldierIds, int points, BondRules rules)
        {
            var news = new List<BondNews>();
            if (state == null || rules == null || soldierIds == null || points <= 0)
            {
                return news;
            }
            state.bonds ??= new List<SoldierBond>();
            RemoveBroken(state);
            var team = new List<int>();
            foreach (int id in soldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier != null && soldier.IsInService && !team.Contains(id))
                {
                    team.Add(id);
                }
            }

            var shared = new List<SoldierBond>();
            for (int i = 0; i < team.Count; i++)
            {
                for (int j = i + 1; j < team.Count; j++)
                {
                    SoldierBond bond = FindOrCreate(state, team[i], team[j]);
                    int before = rules.GetLevel(bond.points);
                    bond.points += points;
                    int after = rules.GetLevel(bond.points);
                    if (bond.paired && after > before)
                    {
                        news.Add(new BondNews { first = bond.first, second = bond.second, level = after });
                    }
                    shared.Add(bond);
                }
            }

            // Nouveaux binômes : la plus forte cohésion d'abord ; à égalité, l'ordre de l'équipe.
            var candidates = new List<SoldierBond>();
            foreach (SoldierBond bond in shared)
            {
                if (!bond.paired && rules.GetLevel(bond.points) > 0)
                {
                    int at = candidates.Count;
                    while (at > 0 && candidates[at - 1].points < bond.points)
                    {
                        at--;
                    }
                    candidates.Insert(at, bond);
                }
            }
            foreach (SoldierBond bond in candidates)
            {
                if (FindPair(state, bond.first) == null && FindPair(state, bond.second) == null)
                {
                    bond.paired = true;
                    news.Add(new BondNews { first = bond.first, second = bond.second, level = rules.GetLevel(bond.points), isNew = true });
                }
            }
            return news;
        }

        /// <summary>Binôme de ce soldat (l'autre peut être blessé, parti ou prisonnier) ; null s'il n'en a pas.</summary>
        public static SoldierBond FindPair(CampaignState state, int soldierId)
        {
            return state?.bonds?.Find(bond => bond.paired && bond.Has(soldierId) && IsUnbroken(state, bond));
        }

        /// <summary>L'autre soldat du binôme ; null s'il n'y en a pas.</summary>
        public static SoldierRecord FindPartner(CampaignState state, int soldierId)
        {
            SoldierBond pair = FindPair(state, soldierId);
            return pair != null ? state.FindSoldier(pair.GetOther(soldierId)) : null;
        }

        public static bool HasPairs(CampaignState state)
        {
            return state?.bonds != null && state.bonds.Exists(bond => bond.paired && IsUnbroken(state, bond));
        }

        private static SoldierBond FindOrCreate(CampaignState state, int first, int second)
        {
            SoldierBond bond = state.bonds.Find(candidate => candidate.Has(first) && candidate.Has(second));
            if (bond == null)
            {
                bond = new SoldierBond { first = first, second = second };
                state.bonds.Add(bond);
            }
            return bond;
        }

        /// <summary>Oublie les liens d'un soldat mort ou parti : l'autre pourra former un nouveau binôme.</summary>
        private static void RemoveBroken(CampaignState state)
        {
            state.bonds.RemoveAll(bond => !IsUnbroken(state, bond));
        }

        private static bool IsUnbroken(CampaignState state, SoldierBond bond)
        {
            SoldierRecord first = state.FindSoldier(bond.first);
            SoldierRecord second = state.FindSoldier(bond.second);
            return first != null && second != null && first.IsAlive && second.IsAlive;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>« +5 en visée et +5 en défense ».</summary>
        public static string FormatEffect(BondLevel level)
        {
            if (level == null || (level.aim == 0 && level.defense == 0))
            {
                return "aucun effet";
            }
            string aim = level.aim > 0 ? $"+{level.aim} en visée" : string.Empty;
            string defense = level.defense > 0 ? $"+{level.defense} en défense" : string.Empty;
            return aim.Length > 0 && defense.Length > 0 ? $"{aim} et {defense}" : aim + defense;
        }

        /// <summary>
        /// Lignes de la fiche : « Binôme : Boussole — Coéquipiers (6 / 12) » et l'effet, ou « Binôme : aucun (Boussole : 2 / 4) ».
        /// </summary>
        public static string FormatSheet(CampaignState state, int soldierId, BondRules rules)
        {
            if (state == null || rules == null || rules.Levels.Count == 0)
            {
                return string.Empty;
            }
            SoldierBond pair = FindPair(state, soldierId);
            if (pair == null)
            {
                SoldierBond best = null;
                foreach (SoldierBond bond in state.bonds ?? new List<SoldierBond>())
                {
                    if (bond.Has(soldierId) && IsUnbroken(state, bond) && FindPair(state, bond.GetOther(soldierId)) == null
                        && (best == null || bond.points > best.points))
                    {
                        best = bond;
                    }
                }
                return best == null ? "Binôme : aucun"
                    : $"Binôme : aucun ({state.FindSoldier(best.GetOther(soldierId)).ShortName} : {best.points} / {rules.Levels[0].points})";
            }
            int level = rules.GetLevel(pair.points);
            BondLevel current = rules.Find(level);
            BondLevel next = rules.Find(level + 1);
            return $"Binôme : <b>{state.FindSoldier(pair.GetOther(soldierId)).ShortName}</b> — {current?.name}"
                + (next != null ? $" ({pair.points} / {next.points})" : string.Empty)
                + $"\nÀ {rules.Radius} cases ou moins : {FormatEffect(current)}";
        }

        /// <summary>Annonces d'un rapport, une par ligne ; vide sans nouvelle.</summary>
        public static string FormatNews(CampaignState state, IReadOnlyList<BondNews> news, BondRules rules)
        {
            if (state == null || news == null || news.Count == 0)
            {
                return string.Empty;
            }
            rules ??= new BondRules();
            var lines = new List<string>();
            foreach (BondNews item in news)
            {
                SoldierRecord first = state.FindSoldier(item.first);
                SoldierRecord second = state.FindSoldier(item.second);
                BondLevel level = rules.Find(item.level);
                if (first == null || second == null || level == null)
                {
                    continue;
                }
                lines.Add($"{first.ShortName} et {second.ShortName} "
                    + (item.isNew ? $"forment un binôme : {level.name}" : $"sont maintenant : {level.name}")
                    + $" ({FormatEffect(level)} quand ils sont proches).");
            }
            return string.Join("\n", lines);
        }
    }
}
