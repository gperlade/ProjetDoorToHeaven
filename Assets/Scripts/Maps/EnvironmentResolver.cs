using System.Text;

namespace DoorToHeaven.Maps
{
    /// <summary>Particularité du relief ou de la végétation d'une carte (étape 40c), tirée de la description de l'adresse.</summary>
    public enum TerrainVariant
    {
        Standard = 0,
        /// <summary>Canyon : plus de falaises et de hauteurs.</summary>
        Canyon = 1,
        /// <summary>Végétation dense (jungle) : plus d'arbres.</summary>
        Dense = 2,
        /// <summary>Terrain ouvert (plaine, savane) : moins d'arbres, autant de rochers.</summary>
        Open = 3
    }

    /// <summary>Environnement d'une carte et ses particularités, déduits de la description de l'adresse (étape 40c).</summary>
    public readonly struct EnvironmentChoice
    {
        public const string Forest = "forest";
        public const string Desert = "desert";
        public const string Snow = "snow";
        /// <summary>L'intérieur de la base (étape 56) : jamais choisi par une description, seulement par la mission de défense de la base.</summary>
        public const string Base = "base";
        /// <summary>L'intérieur d'un vaisseau goa'uld (étape 84) : « Vaisseau goa'uld en orbite. »</summary>
        public const string Ship = "ship";

        /// <summary>Identifiant de l'environnement (« forest », « desert », « snow »), voir MapEnvironmentData.</summary>
        public string EnvironmentId { get; }
        public TerrainVariant Terrain { get; }
        public LiquidKind Liquid { get; }
        /// <summary>Brume épaisse (description « brumeux », « brouillard »).</summary>
        public bool Misty { get; }

        public EnvironmentChoice(string environmentId, TerrainVariant terrain, LiquidKind liquid, bool misty)
        {
            EnvironmentId = string.IsNullOrEmpty(environmentId) ? Forest : environmentId;
            Terrain = terrain;
            Liquid = liquid;
            Misty = misty;
        }

        /// <summary>Forêt sans particularité (description inconnue, carte de test).</summary>
        public static EnvironmentChoice Default => new EnvironmentChoice(Forest, TerrainVariant.Standard, LiquidKind.None, false);
    }

    /// <summary>
    /// Choix de l'environnement d'après la description de l'adresse (étape 40c, logique pure) : seuls les mots de la première phrase
    /// (« Désert de sable rouge. », « Forêt dense ; ») comptent, le détail qui suit n'est pas lu.
    /// Trois environnements : la forêt (forêt tempérée, jungle, marais, plaine, littoral, et toute description inconnue),
    /// le désert (désert, canyon, savane, plateau volcanique) et la neige (toundra glacée). Étape 84 : « Vaisseau… » mène à bord d'un ha'tak.
    /// Des mots ajoutent une particularité : canyon, jungle, plaine ou savane, marais, littoral, volcan, brume.
    /// </summary>
    public static class EnvironmentResolver
    {
        private static readonly string[] ShipWords = { "vaisseau", "ha'tak" };
        private static readonly string[] DesertWords = { "desert", "canyon", "savane", "volcan", "dune" };
        private static readonly string[] SnowWords = { "toundra", "glac", "neige", "enneig", "banquise", "polaire" };
        private static readonly string[] CanyonWords = { "canyon", "gorge" };
        private static readonly string[] DenseWords = { "jungle", "dense" };
        private static readonly string[] OpenWords = { "plaine", "savane", "steppe", "prairie" };
        private static readonly string[] PondWords = { "marais", "marecag" };
        private static readonly string[] SeaWords = { "littoral", "cotier", "cotiere", "rivage", "plage" };
        private static readonly string[] LavaWords = { "volcan" };
        private static readonly string[] MistWords = { "brum", "brouillard" };

        /// <summary>Environnement et particularités d'une description (vide ou inconnue : forêt sans particularité).</summary>
        public static EnvironmentChoice Resolve(string description)
        {
            string words = Normalize(FirstSentence(description));
            if (words.Length == 0)
            {
                return EnvironmentChoice.Default;
            }

            if (ContainsAny(words, ShipWords))
            {
                return new EnvironmentChoice(EnvironmentChoice.Ship, TerrainVariant.Standard, LiquidKind.None, false); // étape 84 : ni relief ni météo
            }
            string environment = ContainsAny(words, DesertWords) ? EnvironmentChoice.Desert
                : ContainsAny(words, SnowWords) ? EnvironmentChoice.Snow
                : EnvironmentChoice.Forest;

            TerrainVariant terrain = ContainsAny(words, CanyonWords) ? TerrainVariant.Canyon
                : ContainsAny(words, DenseWords) ? TerrainVariant.Dense
                : ContainsAny(words, OpenWords) ? TerrainVariant.Open
                : TerrainVariant.Standard;

            LiquidKind liquid = ContainsAny(words, LavaWords) ? LiquidKind.Lava
                : ContainsAny(words, SeaWords) ? LiquidKind.Sea
                : ContainsAny(words, PondWords) ? LiquidKind.Ponds
                : LiquidKind.None;

            return new EnvironmentChoice(environment, terrain, liquid, ContainsAny(words, MistWords));
        }

        /// <summary>Environnement annoncé par la fenêtre de la porte (étape 40d) : « Désert », « Forêt (mares, brume) ».</summary>
        public static string Describe(string description)
        {
            EnvironmentChoice choice = Resolve(description);
            string name = choice.EnvironmentId == EnvironmentChoice.Ship ? "Intérieur d'un vaisseau goa'uld" : GetName(choice.EnvironmentId);
            string variant = DescribeVariant(choice.Terrain, choice.Liquid, choice.Misty);
            return variant.Length > 0 ? $"{name} ({variant})" : name;
        }

        /// <summary>« Désert », « Neige », « Forêt » ou « Vaisseau » : le décor en un mot, pour les listes (étape 168).</summary>
        public static string GetShortName(string description)
        {
            string id = Resolve(description).EnvironmentId;
            return id == EnvironmentChoice.Ship ? "Vaisseau" : GetName(id);
        }

        private static string GetName(string environmentId)
        {
            return environmentId == EnvironmentChoice.Desert ? "Désert" : environmentId == EnvironmentChoice.Snow ? "Neige" : "Forêt";
        }

        /// <summary>Nom affiché d'une particularité (Console, journal de mission) ; vide pour une carte sans particularité.</summary>
        public static string DescribeVariant(TerrainVariant terrain, LiquidKind liquid, bool misty)
        {
            var text = new StringBuilder();
            void Add(string part)
            {
                text.Append(text.Length > 0 ? ", " : string.Empty).Append(part);
            }
            switch (terrain)
            {
                case TerrainVariant.Canyon: Add("canyon"); break;
                case TerrainVariant.Dense: Add("végétation dense"); break;
                case TerrainVariant.Open: Add("terrain ouvert"); break;
            }
            switch (liquid)
            {
                case LiquidKind.Ponds: Add("mares"); break;
                case LiquidKind.Sea: Add("mer"); break;
                case LiquidKind.Lava: Add("lave"); break;
            }
            if (misty)
            {
                Add("brume");
            }
            return text.ToString();
        }

        /// <summary>Texte jusqu'au premier point ou point-virgule : l'environnement, sans le détail.</summary>
        private static string FirstSentence(string description)
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                return string.Empty;
            }
            int end = description.IndexOfAny(new[] { '.', ';', '\n' });
            return end >= 0 ? description.Substring(0, end) : description;
        }

        /// <summary>Minuscules sans accents (« Forêt tempérée » → « foret temperee »).</summary>
        private static string Normalize(string text)
        {
            var result = new StringBuilder(text.Length);
            foreach (char character in text.ToLowerInvariant())
            {
                switch (character)
                {
                    case 'à': case 'â': case 'ä': result.Append('a'); break;
                    case 'é': case 'è': case 'ê': case 'ë': result.Append('e'); break;
                    case 'î': case 'ï': result.Append('i'); break;
                    case 'ô': case 'ö': result.Append('o'); break;
                    case 'ù': case 'û': case 'ü': result.Append('u'); break;
                    case 'ç': result.Append('c'); break;
                    default: result.Append(character); break;
                }
            }
            return result.ToString().Trim();
        }

        private static bool ContainsAny(string text, string[] words)
        {
            foreach (string word in words)
            {
                if (text.Contains(word))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
