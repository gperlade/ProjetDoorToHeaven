using System.Collections.Generic;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Biographie d'un soldat (étape 166) : d'où il vient, ce qu'il faisait avant, un trait de caractère. Trois phrases choisies par un
    /// nombre gardé dans son parcours : la même biographie revient toujours. Phrases sans accord : le jeu ne connaît pas le genre des soldats.
    /// </summary>
    public static class SoldierBiography
    {
        private static readonly Dictionary<string, (string where, string[] cities)> Homes = new Dictionary<string, (string, string[])>
        {
            { "France", ("en France", new[] { "Lyon", "Brest", "Grenoble", "Lille" }) },
            { "États-Unis", ("aux États-Unis", new[] { "Denver", "Boston", "El Paso", "Seattle" }) },
            { "Japon", ("au Japon", new[] { "Osaka", "Sapporo", "Nagasaki", "Kyoto" }) },
            { "Nigeria", ("au Nigeria", new[] { "Lagos", "Ibadan", "Enugu" }) },
            { "Italie", ("en Italie", new[] { "Turin", "Naples", "Bologne" }) },
            { "Brésil", ("au Brésil", new[] { "Recife", "Porto Alegre", "Belém" }) },
            { "Allemagne", ("en Allemagne", new[] { "Hambourg", "Leipzig", "Cologne" }) },
            { "Inde", ("en Inde", new[] { "Pune", "Jaipur", "Cochin" }) },
            { "Mexique", ("au Mexique", new[] { "Puebla", "Oaxaca", "Monterrey" }) },
            { "Suède", ("en Suède", new[] { "Göteborg", "Uppsala", "Kiruna" }) },
            { "Turquie", ("en Turquie", new[] { "Izmir", "Ankara", "Trabzon" }) },
            { "Ghana", ("au Ghana", new[] { "Accra", "Kumasi", "Tamale" }) },
            { "Égypte", ("en Égypte", new[] { "Alexandrie", "Louxor", "Assouan" }) }
        };

        private static readonly string[] SoldierPasts =
        {
            "Sept ans dans les troupes de montagne, dont deux hivers au-dessus de 4 000 mètres.",
            "Quatre ans de déminage : des mains sûres et très peu de mots.",
            "Une carrière dans les transmissions, jusqu'au jour où il a fallu poser la radio et tirer.",
            "Trois opérations extérieures, deux citations, et aucune envie d'en parler.",
            "Des années d'escorte de convois : le regard va toujours d'abord vers les hauteurs.",
            "Un long passage chez les parachutistes, avec plus de trois cents sauts.",
            "Une formation de secouriste, abandonnée pour l'infanterie la veille de l'examen.",
            "Quatre ans à enseigner le tir : la patience est venue avec."
        };

        private static readonly string[] ScientistPasts =
        {
            "Un doctorat sur les plasmas froids, refusé deux fois avant de faire référence.",
            "Cinq ans dans un accélérateur de particules, puis une lettre sans en-tête et un billet d'avion.",
            "Spécialité : les alliages. Le premier échantillon de trinium a changé tous ses plans.",
            "Douze articles publiés, dont quatre que l'armée a fait retirer.",
            "Des études de médecine, puis la biologie des milieux extrêmes.",
            "Deux hivers dans un laboratoire en Antarctique : l'isolement ne fait plus peur.",
            "A réparé un réacteur de recherche avec une agrafeuse. L'histoire est vraie."
        };

        private static readonly string[] ArchaeologistPasts =
        {
            "Quatorze chantiers de fouilles, et une thèse sur des signes que personne ne voulait lire.",
            "Parle six langues, dont trois que plus personne ne parle.",
            "A défendu pendant dix ans l'idée que les pyramides servaient de plates-formes. Plus personne n'en rit.",
            "Des années dans les réserves d'un musée, à dater ce que les autres avaient renoncé à dater.",
            "A retrouvé une tombe intacte en suivant une faute de copie dans un papyrus.",
            "Lit une inscription abîmée comme d'autres lisent le journal."
        };

        private static readonly string[] JaffaPasts =
        {
            "A porté sa première lance à douze ans, et le doute bien plus tard.",
            "A quitté son temple la nuit où l'ordre fut donné de brûler un village.",
            "Croyait servir un dieu, jusqu'au jour où ce dieu a saigné.",
            "Formait les jeunes guerriers. L'un d'eux garde encore la porte d'en face.",
            "Gardait une mine de naquadah. Des prisonniers qui s'en sont échappés lui doivent la vie.",
            "Sa famille vit cachée sur un monde dont personne ici ne connaît l'adresse."
        };

        private static readonly string[] Habits =
        {
            "Écrit chaque dimanche à ses parents une lettre sur un travail de bureau imaginaire.",
            "Garde dans une poche une pièce de monnaie de chaque pays traversé.",
            "Dort mal avant les missions, et très bien après.",
            "Bat toute la base aux échecs, sauf les Jaffas.",
            "Porte une montre arrêtée et ne dit jamais pourquoi.",
            "Fait le meilleur café de la base, et le sait.",
            "Connaît par cœur le prénom de tous ceux qui ne sont pas rentrés.",
            "Lit les rapports de mission des autres équipes, tous, jusqu'au bout.",
            "Chante faux, surtout dans les ascenseurs.",
            "A dit oui au programme avant la fin de la phrase.",
            "Collectionne les cailloux d'autres mondes, malgré les soupirs du laboratoire.",
            "A promis à sa mère d'arrêter dans deux ans. C'était il y a cinq ans."
        };

        private static readonly string[] JaffaHabits =
        {
            "Découvre le chocolat avec une méfiance qui diminue.",
            "Médite deux heures par nuit et ne comprend pas l'intérêt des lits.",
            "Refuse que l'on touche à ses armes, même pour les nettoyer.",
            "Demande souvent pourquoi les Terriens rient avant le combat.",
            "Rit rarement. Quand cela arrive, toute la cantine se retourne.",
            "Apprend à conduire. Le garage préfère ne pas en parler.",
            "Raconte aux recrues des batailles plus vieilles que leurs grands-parents."
        };

        /// <summary>Nombre tiré du nom et du numéro du soldat, le même sur tous les ordinateurs (GetHashCode ne le garantit pas).</summary>
        internal static int GetSeed(SoldierRecord soldier)
        {
            unchecked
            {
                uint seed = 2166136261;
                foreach (char letter in soldier.name ?? string.Empty)
                {
                    seed = (seed ^ letter) * 16777619;
                }
                seed = (seed ^ (uint)soldier.id) * 16777619;
                return (int)(seed & 0x7FFFFFFF);
            }
        }

        /// <summary>Les trois phrases, séparées par une ligne vide.</summary>
        public static string Format(SoldierRecord soldier)
        {
            if (soldier == null)
            {
                return string.Empty;
            }
            int seed = soldier.diary != null && soldier.diary.started ? soldier.diary.seed : GetSeed(soldier);
            bool isJaffa = !string.IsNullOrEmpty(soldier.formerGod);
            return $"{FormatOrigin(soldier, seed, isJaffa)}\n\n{Pick(GetPasts(soldier.classId, isJaffa), seed / 7)}\n\n{Pick(isJaffa ? JaffaHabits : Habits, seed / 101)}";
        }

        private static string FormatOrigin(SoldierRecord soldier, int seed, bool isJaffa)
        {
            if (isJaffa)
            {
                return $"A servi {soldier.formerGod} pendant {35 + seed % 56} ans.";
            }
            return Homes.TryGetValue(soldier.nationality ?? string.Empty, out (string where, string[] cities) home)
                ? $"A grandi à {Pick(home.cities, seed)}, {home.where}."
                : "Ne parle jamais de l'endroit où tout a commencé.";
        }

        private static string[] GetPasts(string classId, bool isJaffa)
        {
            switch (classId)
            {
                case "Class_Scientifique": return ScientistPasts;
                case "Class_Archeologue": return ArchaeologistPasts;
                default: return isJaffa ? JaffaPasts : SoldierPasts;
            }
        }

        private static string Pick(string[] lines, int seed) => lines[seed % lines.Length];

        /// <summary>Pays qui ont leurs villes ; un test vérifie qu'aucune nationalité du jeu ne manque.</summary>
        internal static bool Knows(string nationality) => Homes.ContainsKey(nationality);
    }
}
