using System;
using System.Collections.Generic;

namespace DoorToHeaven.Combat
{
    /// <summary>Ce qu'un soldat a fait au combat (étape 156), pour une mission ou pour toute sa carrière. Enregistré tel quel.</summary>
    [Serializable]
    public sealed class CombatRecord
    {
        /// <summary>Tirs, dont réussis et critiques. Les coups au corps à corps et les grenades n'en sont pas.</summary>
        public int shots;
        public int hits;
        public int criticals;
        /// <summary>Points de vie retirés à l'ennemi, par tous les moyens.</summary>
        public int damage;
        /// <summary>Tirs reçus de l'ennemi, réussis ou non.</summary>
        public int shotsFaced;
        /// <summary>Points de vie perdus.</summary>
        public int damageTaken;
        /// <summary>Cases parcourues.</summary>
        public int cells;

        public bool IsEmpty => shots == 0 && damage == 0 && shotsFaced == 0 && damageTaken == 0 && cells == 0;

        /// <summary>Tirs réussis, en pourcentage (0 sans aucun tir).</summary>
        public int Accuracy => shots > 0 ? (hits * 100 + shots / 2) / shots : 0;

        public CombatRecord Clone() => (CombatRecord)MemberwiseClone();

        public void Add(CombatRecord other)
        {
            if (other == null)
            {
                return;
            }
            shots += other.shots;
            hits += other.hits;
            criticals += other.criticals;
            damage += other.damage;
            shotsFaced += other.shotsFaced;
            damageTaken += other.damageTaken;
            cells += other.cells;
        }
    }

    /// <summary>Une distinction de fin de mission : « Le plus de dégâts », « Karlsson », « 17 points ».</summary>
    public readonly struct CombatHonour
    {
        public CombatHonour(string title, string name, string detail)
        {
            Title = title;
            Name = name;
            Detail = detail;
        }

        public string Title { get; }
        public string Name { get; }
        public string Detail { get; }
    }

    /// <summary>Distinctions d'une mission, comme à la fin de celles de XCOM 2 (étape 156), logique pure.</summary>
    public static class CombatHonours
    {
        /// <summary>Tirs qu'il faut avoir faits pour être le plus précis.</summary>
        public const int MinShots = 3;

        /// <summary>De zéro à quatre distinctions, toujours dans le même ordre. À égalité, le premier de l'escouade l'emporte.</summary>
        public static List<CombatHonour> Choose(IReadOnlyList<(string name, CombatRecord record)> squad)
        {
            var honours = new List<CombatHonour>();
            Add(honours, squad, "LE PLUS DE DÉGÂTS", record => record.damage, record => Count(record.damage, "point"));
            Add(honours, squad, "LE PLUS PRÉCIS", record => record.shots >= MinShots && record.hits > 0 ? record.hits * 1000 / record.shots * 100 + Math.Min(99, record.shots) : 0,
                record => $"{Count(record.hits, "tir")} sur {record.shots}");
            Add(honours, squad, "LE PLUS VISÉ", record => record.shotsFaced, record => Count(record.shotsFaced, "tir") + (record.shotsFaced > 1 ? " essuyés" : " essuyé"));
            Add(honours, squad, "LE PLUS MOBILE", record => record.cells, record => Count(record.cells, "case"));
            return honours;
        }

        private static void Add(List<CombatHonour> honours, IReadOnlyList<(string name, CombatRecord record)> squad, string title,
            Func<CombatRecord, int> getScore, Func<CombatRecord, string> getDetail)
        {
            int best = 0, winner = -1;
            for (int i = 0; i < squad.Count; i++)
            {
                int score = squad[i].record != null ? getScore(squad[i].record) : 0;
                if (score > best)
                {
                    best = score;
                    winner = i;
                }
            }
            if (winner >= 0)
            {
                honours.Add(new CombatHonour(title, squad[winner].name, getDetail(squad[winner].record)));
            }
        }

        private static string Count(int value, string noun) => $"{value} {noun}{(value > 1 ? "s" : string.Empty)}";

        /// <summary>Carrière, sur la fiche d'un soldat : « Précision : 64 % sur 41 tirs — 87 dégâts » ; vide s'il n'a jamais tiré ni blessé.</summary>
        public static string FormatCareer(CombatRecord record)
        {
            if (record == null || (record.shots == 0 && record.damage == 0))
            {
                return string.Empty;
            }
            string damage = Count(record.damage, "dégât");
            return record.shots == 0 ? damage : $"Précision : {record.Accuracy} % sur {Count(record.shots, "tir")} — {damage}";
        }
    }
}
