using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Objectives
{
    /// <summary>Contenu d'un butin (étape 167). Numéros enregistrés avec la mission : ne jamais les changer.</summary>
    public enum LootKind
    {
        None = 0,
        Materials = 1,
        /// <summary>Plans de bataille : des points de tactique.</summary>
        Documents = 2,
        /// <summary>Bijoux et cristaux : de l'argent.</summary>
        Valuables = 3
    }

    /// <summary>Un butin : ce qu'il contient.</summary>
    public readonly struct Loot
    {
        public readonly LootKind Kind;
        public readonly int Naquadah;
        public readonly int Trinium;
        public readonly int Tactics;
        public readonly int Money;

        public Loot(LootKind kind, int naquadah = 0, int trinium = 0, int tactics = 0, int money = 0)
        {
            Kind = kind;
            Naquadah = naquadah;
            Trinium = trinium;
            Tactics = tactics;
            Money = money;
        }
    }

    /// <summary>
    /// Butin laissé par certains ennemis éliminés (étape 167, comme dans XCOM 2), logique pure testée. Plus l'ennemi est important, plus il a de
    /// chances de porter quelque chose. Le tirage suit la graine de la mission et le nom de l'ennemi : recharger ne le change pas.
    /// </summary>
    public static class LootRules
    {
        /// <summary>Tours pour le ramasser, celui en cours compris.</summary>
        public const int Turns = 3;

        /// <summary>Au plus par mission : le butin doit rester un événement.</summary>
        public const int MaxDrops = 3;

        internal const int Tactics = 3;

        /// <summary>Chance de laisser un butin, en %. Un type absent n'en laisse jamais (Réplicateurs, canons, animaux, Montu).</summary>
        private static readonly Dictionary<string, int> Chances = new Dictionary<string, int>
        {
            { "jaffa", 6 }, { "zat", 10 }, { "agent", 10 },
            { "elite", 25 }, { "tireur", 25 }, { "commando", 25 },
            { "kull", 40 }, { "pretre", 40 }, { "officier", 50 }, { "cellule", 50 }, { "goauld", 60 },
            { "ashrak", 100 }, { "directeur", 100 }
        };

        public static int GetChance(string typeKey) => typeKey != null && Chances.TryGetValue(typeKey, out int chance) ? chance : 0;

        /// <summary>Butin de cet ennemi ; Kind = None s'il ne laisse rien.</summary>
        public static Loot Draw(string typeKey, string enemyName, int seed, int level)
        {
            var random = new MapRandom(unchecked(seed * 67 + Hash(enemyName)));
            return random.Next(0, 100) < GetChance(typeKey) ? Create((LootKind)random.Next(1, 4), level) : default;
        }

        /// <summary>Contenu selon le niveau de menace.</summary>
        public static Loot Create(LootKind kind, int level)
        {
            level = EnemyForceRules.ClampLevel(level);
            switch (kind)
            {
                case LootKind.Materials: return new Loot(kind, naquadah: 3 + level / 2, trinium: 2 + level / 2);
                case LootKind.Documents: return new Loot(kind, tactics: Tactics);
                case LootKind.Valuables: return new Loot(kind, money: 15000 + 3000 * level);
                default: return default;
            }
        }

        /// <summary>Dernier tour pour le ramasser. Tombé pendant le tour ennemi, il attend trois tours entiers de l'escouade.</summary>
        public static int GetLastTurn(int turn, bool isEnemyPhase, CampaignOption options)
        {
            return Math.Max(1, turn) + CampaignOptionRules.ScaleTurns(options, Turns) - (isEnemyPhase ? 0 : 1);
        }

        /// <summary>Suite de lettres en nombre, identique sur tous les ordinateurs.</summary>
        private static int Hash(string text)
        {
            unchecked
            {
                int hash = 17;
                foreach (char letter in text ?? string.Empty)
                {
                    hash = hash * 31 + letter;
                }
                return hash;
            }
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static string GetName(LootKind kind)
        {
            switch (kind)
            {
                case LootKind.Materials: return "MINERAIS";
                case LootKind.Documents: return "PLANS";
                case LootKind.Valuables: return "OBJET DE VALEUR";
                default: return string.Empty;
            }
        }

        /// <summary>Repère au-dessus du butin : son contenu et les tours restants.</summary>
        public static string FormatMarker(LootKind kind, int turnsLeft)
        {
            return GetName(kind) + (turnsLeft <= 1 ? "\ndernier tour" : $"\n{turnsLeft} tours");
        }

        /// <summary>« 4 naquadah, 3 trinium », « 3 points de tactique » ou « 21 000 $ ».</summary>
        public static string FormatContent(int naquadah, int trinium, int tactics, int money)
        {
            var parts = new List<string>(3);
            string materials = CampaignMaterials.Format(naquadah, trinium);
            if (materials.Length > 0)
            {
                parts.Add(materials);
            }
            if (tactics > 0)
            {
                parts.Add($"{tactics} points de tactique");
            }
            if (money > 0)
            {
                parts.Add(CampaignRules.FormatBudget(money));
            }
            return string.Join(", ", parts);
        }

        /// <summary>Au-dessus du soldat qui ramasse.</summary>
        public static string FormatTaken(Loot loot) => "+" + FormatContent(loot.Naquadah, loot.Trinium, loot.Tactics, loot.Money);

        public static string FormatDropped(LootKind kind, int turns)
        {
            return $"BUTIN AU SOL ({GetName(kind).ToLowerInvariant()}) : passez à côté pour le ramasser, {turns} tours";
        }

        public const string LostText = "Un butin est perdu : plus personne ne pourra le ramasser";
    }
}
