using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;

namespace DoorToHeaven.Objectives
{
    /// <summary>Qui est escorté (étape 154), donc ce qu'on y gagne. Sauvegardé dans la mission : ne jamais renuméroter.</summary>
    public enum EnvoyKind
    {
        /// <summary>Un agent de la Tok'ra, avec ce qu'il a appris chez l'ennemi : points d'alliance.</summary>
        Tokra = 0,
        /// <summary>Un chef des Jaffas libres : points d'alliance.</summary>
        FreeJaffa = 1,
        /// <summary>L'émissaire du monde où se passe la mission : il signe un traité (étape 150).</summary>
        World = 2
    }

    /// <summary>
    /// Mission d'escorte (étape 154), logique pure testée : qui est l'émissaire, son nom, et où se trouvent les anneaux qui l'attendent.
    /// </summary>
    public static class EscortRules
    {
        /// <summary>Cases de marche entre l'arrivée et les anneaux, au moins ; moins si la carte est trop petite.</summary>
        public const int MinDistance = 24;
        /// <summary>Les anneaux sont dans le dernier cinquième du chemin possible : il faut traverser la carte.</summary>
        public const float FarShare = 0.8f;
        /// <summary>Une adresse ordinaire sur dix demande une escorte.</summary>
        public const int OneAddressIn = 8;

        private static readonly string[] TokraNames = { "Anor", "Delkan", "Orsan", "Reveth", "Sinar", "Telyar", "Vesna", "Ildor" };
        private static readonly string[] WorldNames = { "Alden", "Brina", "Corvan", "Ilane", "Maro", "Tessia", "Joren", "Selda" };

        /// <summary>Tirage d'après la graine de la mission ; canSign : ce monde peut encore signer un traité avec nous.</summary>
        public static EnvoyKind Draw(int seed, bool canSign)
        {
            return (EnvoyKind)new MapRandom(unchecked(seed * 113 + 29)).Next(0, canSign ? 3 : 2);
        }

        /// <summary>« Agent Orsan », « Chef Tal'ok », « Émissaire Brina » : le même si la mission est recommencée.</summary>
        public static string CreateName(EnvoyKind kind, int seed, ICollection<string> taken = null)
        {
            var random = new MapRandom(unchecked(seed * 127 + 61));
            switch (kind)
            {
                case EnvoyKind.FreeJaffa: return "Chef " + SoldierNames.Generate(new Random(seed), taken ?? Array.Empty<string>(), SoldierOrigin.Jaffa).Name;
                case EnvoyKind.World: return "Émissaire " + WorldNames[random.Next(0, WorldNames.Length)];
                default: return "Agent " + TokraNames[random.Next(0, TokraNames.Length)];
            }
        }

        /// <summary>« le chef Tal'ok », « l'agent Orsan », « l'émissaire Brina », dans une phrase.</summary>
        public static string WithArticle(EnvoyKind kind, string name)
        {
            string lower = string.IsNullOrEmpty(name) ? "émissaire" : char.ToLowerInvariant(name[0]) + name.Substring(1);
            return kind == EnvoyKind.FreeJaffa ? "le " + lower : "l'" + lower;
        }

        /// <summary>« un agent de la Tok'ra », pour les textes.</summary>
        public static string Describe(EnvoyKind kind)
        {
            switch (kind)
            {
                case EnvoyKind.FreeJaffa: return "un chef des Jaffas libres";
                case EnvoyKind.World: return "l'émissaire de ce monde";
                default: return "un agent de la Tok'ra";
            }
        }

        /// <summary>Classe dont l'émissaire a l'allure et les capacités (nom du fichier de classe).</summary>
        public static string GetClassId(EnvoyKind kind)
        {
            return kind == EnvoyKind.FreeJaffa ? "Class_Jaffa" : kind == EnvoyKind.World ? "Class_Archeologue" : "Class_Scientifique";
        }

        /// <summary>Alliance qui gagne des points (null : aucune, c'est un traité).</summary>
        public static AllyFaction? GetFaction(EnvoyKind kind)
        {
            return kind == EnvoyKind.Tokra ? AllyFaction.Tokra : kind == EnvoyKind.FreeJaffa ? AllyFaction.FreeJaffa : (AllyFaction?)null;
        }
    }
}
