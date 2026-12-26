using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Fiches des ennemis vaincus (étape 116), logique pure testée. Un type est connu dès qu'un ennemi de ce type est tombé dans une mission
    /// dont la zone a été sécurisée (CampaignState.defeatedEnemies, étape 47) ; les autres restent des lignes « inconnu ».
    /// </summary>
    public static class CampaignArchives
    {
        private const string TitleColor = "#E0B45A";
        private const string NoteColor = "#9FB4C8";

        /// <summary>Types connus, dans l'ordre de la liste (du plus courant au plus rare).</summary>
        public static List<EnemyTypeData> GetKnown(CampaignState state, IReadOnlyList<EnemyTypeData> types)
        {
            var known = new List<EnemyTypeData>();
            if (state != null && types != null)
            {
                foreach (EnemyTypeData type in types)
                {
                    if (type != null && CountDefeated(state, type.Key) > 0)
                    {
                        known.Add(type);
                    }
                }
            }
            return known;
        }

        public static int CountDefeated(CampaignState state, string key)
        {
            return DefeatedEnemy.Count(state.defeatedEnemies, key);
        }

        // ------------------------------------------------------------------
        // Fiches pas encore lues : leur nombre est écrit sur le bouton JOURNAL
        // ------------------------------------------------------------------

        public static bool IsRead(CampaignState state, EnemyTypeData type)
        {
            return state.readArchives != null && state.readArchives.Contains(type.Key);
        }

        public static void MarkRead(CampaignState state, EnemyTypeData type)
        {
            state.readArchives ??= new List<string>();
            if (!state.readArchives.Contains(type.Key))
            {
                state.readArchives.Add(type.Key);
            }
        }

        public static int CountUnread(CampaignState state, IReadOnlyList<EnemyTypeData> types)
        {
            int count = 0;
            foreach (EnemyTypeData type in GetKnown(state, types))
            {
                count += IsRead(state, type) ? 0 : 1;
            }
            return count;
        }

        /// <summary>Recherche encore à faire qui demandait d'avoir vaincu cet ennemi (null : aucune, ou pas encore visible).</summary>
        public static ResearchData FindResearch(CampaignState state, EnemyTypeData type, TechnologyRules rules, IReadOnlyList<ResearchData> projects)
        {
            if (projects != null)
            {
                foreach (ResearchData project in projects)
                {
                    if (project != null && project.RequiredEnemy == type && !CampaignResearch.IsCompleted(state, project)
                        && CampaignResearch.Check(state, project, rules) != ResearchCheck.Hidden)
                    {
                        return project;
                    }
                }
            }
            return null;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>Corps de la fiche : description, valeurs, capacités et conseil.</summary>
        public static string FormatEnemy(EnemyTypeData type)
        {
            var text = new StringBuilder();
            text.Append($"<color={NoteColor}>{type.Description}</color>\n");

            AppendTitle(text, "CARACTÉRISTIQUES");
            text.Append($"Points de vie : {type.MaxHealth}");
            if (type.Weapon != null)
            {
                text.Append($" — Visée : {type.Aim} %");
            }
            text.Append(type.IsStationary ? " — Fixé au sol\n" : $" — Déplacement : {type.MovementRange} cases\n");
            if (type.Weapon != null)
            {
                text.Append($"Arme : {type.Weapon.DisplayName} ({ArmoryCatalog.FormatWeaponStats(type.Weapon)})\n");
            }
            if (type.Armor != null && type.Armor.ArmorPoints > 0)
            {
                text.Append($"Armure : {type.Armor.DisplayName} ({type.Armor.ArmorPoints} point{(type.Armor.ArmorPoints > 1 ? "s" : string.Empty)})\n");
            }
            if (type.CarriesGrenade)
            {
                text.Append("Porte une grenade\n");
            }

            string traits = UnitEnemyType.FormatTraits(type);
            if (traits.Length > 0)
            {
                AppendTitle(text, "CAPACITÉS");
                text.Append(traits).Append('\n');
            }
            string advice = EnemyAdvice.Get(type.Key);
            if (advice.Length > 0)
            {
                AppendTitle(text, "CONSEIL");
                text.Append(advice);
            }
            return text.ToString().TrimEnd('\n');
        }

        /// <summary>« 1 vaincu », « 12 vaincus ».</summary>
        public static string FormatCount(int count) => count > 1 ? $"{count} vaincus" : $"{count} vaincu";

        /// <summary>« Butin d'une zone sécurisée : 1 naquadah, son arme (Lance jaffa). » Vide s'il ne laisse rien.</summary>
        public static string FormatTrophies(EnemyTypeData type)
        {
            var loot = new List<string>();
            if (type.Naquadah > 0)
            {
                loot.Add($"{type.Naquadah} naquadah");
            }
            if (type.Trinium > 0)
            {
                loot.Add($"{type.Trinium} trinium");
            }
            if (type.RecoveredWeapon != null)
            {
                loot.Add($"son arme ({type.RecoveredWeapon.DisplayName})");
            }
            return loot.Count == 0 ? string.Empty : $"Butin d'une zone sécurisée : {string.Join(", ", loot)}.";
        }

        private static void AppendTitle(StringBuilder text, string title)
        {
            text.Append($"\n<color={TitleColor}><b>{title}</b></color>\n");
        }
    }
}
