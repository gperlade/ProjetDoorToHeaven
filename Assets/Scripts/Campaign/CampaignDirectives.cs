using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>Directives du mois. Sauvegardé dans la partie : ne pas changer les numéros.</summary>
    public enum DirectiveType
    {
        None = 0,
        Research = 1,
        Workshop = 2,
        Healing = 3,
        Experience = 4,
        Funding = 5,
        Discovery = 6,
        Materials = 7,
        Rest = 8,
        Invasion = 9,
        Recruitment = 10
    }

    /// <summary>Une directive : ses textes et sa force (CampaignSettings). « {0} » est remplacé par la valeur.</summary>
    [Serializable]
    public sealed class DirectiveProfile
    {
        public DirectiveType type;
        public string name = string.Empty;
        [TextArea(2, 3)] public string description = string.Empty;
        [Tooltip("Effet en quelques mots, pour la liste CHANTIERS (« recherche +{0} % »).")]
        public string summary = string.Empty;
        [Tooltip("Force de l'effet, en pourcentage (en jours pour les permissions).")]
        [Min(1)] public int value = 30;
    }

    /// <summary>Règles des directives du mois (étape 98).</summary>
    [Serializable]
    public sealed class DirectiveRules
    {
        [Tooltip("Décoché : aucune directive n'est proposée.")]
        public bool enabled = true;
        [Tooltip("Directives proposées chaque mois.")]
        [Range(1, 3)] public int choices = 3;
        public DirectiveProfile[] profiles = CreateDefaults();

        public DirectiveProfile Find(DirectiveType type)
        {
            return type == DirectiveType.None || profiles == null ? null : Array.Find(profiles, profile => profile != null && profile.type == type);
        }

        public static DirectiveProfile[] CreateDefaults()
        {
            return new[]
            {
                Create(DirectiveType.Research, 30, "Priorité à la recherche",
                    "Le laboratoire reçoit du personnel et du matériel en plus. La recherche avance {0} % plus vite.", "recherche +{0} %"),
                Create(DirectiveType.Workshop, 40, "Économie de guerre",
                    "L'atelier tourne jour et nuit. Les fabrications avancent {0} % plus vite.", "atelier +{0} %"),
                Create(DirectiveType.Healing, 40, "Renfort médical",
                    "Des médecins de l'armée rejoignent l'infirmerie. Les blessés guérissent {0} % plus vite.", "soins +{0} %"),
                Create(DirectiveType.Experience, 30, "Instruction intensive",
                    "Chaque mission est étudiée en détail à son retour. Elle rapporte {0} % d'expérience en plus.", "expérience +{0} %"),
                Create(DirectiveType.Funding, 15, "Audition au Sénat",
                    "Le programme défend son budget à huis clos. Le prochain financement est plus élevé de {0} %.", "prochain financement +{0} %"),
                Create(DirectiveType.Discovery, 40, "Calcul prioritaire",
                    "Les super-ordinateurs ne font plus que cela. Les adresses sont trouvées {0} % plus vite.", "recherche d'adresses +{0} %"),
                Create(DirectiveType.Materials, 40, "Équipes de récupération",
                    "Des techniciens passent derrière l'escouade. Les missions réussies rapportent {0} % de naquadah et de trinium en plus.",
                    "matériaux rapportés +{0} %"),
                Create(DirectiveType.Rest, 3, "Permissions élargies",
                    "Les soldats rentrent chez eux entre deux missions. Chaque mission demande {0} jours de repos en moins.", "repos −{0} jours par mission"),
                Create(DirectiveType.Invasion, 25, "Désinformation",
                    "De faux messages sèment le doute chez les Grands Maîtres. L'invasion se prépare {0} % moins vite.", "invasion −{0} % de vitesse"),
                Create(DirectiveType.Recruitment, 50, "Campagne de recrutement",
                    "L'état-major nous envoie ses meilleurs dossiers. Les recrues coûtent {0} % de moins.", "recrues −{0} %")
            };
        }

        private static DirectiveProfile Create(DirectiveType type, int value, string name, string description, string summary)
        {
            return new DirectiveProfile { type = type, value = value, name = name, description = description, summary = summary };
        }
    }

    /// <summary>Directive du mois, sauvegardée dans la partie.</summary>
    [Serializable]
    public sealed class DirectiveState
    {
        /// <summary>Directive en vigueur (None : aucune, ou pas encore choisie).</summary>
        public DirectiveType active;
        /// <summary>Force de la directive en vigueur, retenue quand elle est choisie.</summary>
        public int value;
        /// <summary>Directive du mois d'avant : elle n'est pas proposée deux fois de suite.</summary>
        public DirectiveType previous;
        /// <summary>Mois en cours (0 : la campagne commence, ou sauvegarde d'avant l'étape 98).</summary>
        public int monthIndex;
        /// <summary>Directives entre lesquelles choisir (vide : le choix est fait).</summary>
        public List<DirectiveType> offers = new List<DirectiveType>();
        /// <summary>Vrai si la fenêtre s'est déjà ouverte toute seule pour ce choix.</summary>
        public bool seen;
    }

    /// <summary>
    /// Directives du mois (étape 98), logique pure testée. Comme les ordres de la résistance de XCOM 2 : après chaque bilan mensuel, le
    /// commandant choisit une politique parmi trois. Elle dure jusqu'au bilan suivant ; ne pas choisir ne coûte rien, mais n'apporte rien.
    /// </summary>
    public static class CampaignDirectives
    {
        private static readonly Random SharedRandom = new Random();

        /// <summary>Vrai si une directive attend d'être choisie.</summary>
        public static bool IsPending(CampaignState state)
        {
            return state?.directives?.offers != null && state.directives.offers.Count > 0 && !state.IsCampaignOver;
        }

        /// <summary>Force de cette directive si elle est en vigueur, 0 sinon. Chaque système la demande au moment de son calcul.</summary>
        public static int GetValue(CampaignState state, DirectiveType type)
        {
            return state?.directives != null && type != DirectiveType.None && state.directives.active == type ? state.directives.value : 0;
        }

        /// <summary>Au changement de mois, après le bilan : la directive prend fin et trois autres sont proposées.</summary>
        public static void Progress(CampaignState state, StoryRules story, Random random = null)
        {
            DirectiveRules rules = story?.Directives;
            if (state == null || rules == null || !rules.enabled || state.IsCampaignOver)
            {
                return;
            }
            DirectiveState directives = state.directives ??= new DirectiveState();
            int month = CampaignFunding.GetMonthIndex(state.CurrentDate);
            if (directives.monthIndex == 0)
            {
                directives.monthIndex = month; // le premier choix vient avec le premier bilan
                return;
            }
            if (directives.monthIndex == month)
            {
                return;
            }
            directives.monthIndex = month;
            directives.previous = directives.active;
            directives.active = DirectiveType.None;
            directives.value = 0;
            directives.seen = false;
            Draw(state, rules, random ?? SharedRandom);
        }

        private static void Draw(CampaignState state, DirectiveRules rules, Random random)
        {
            var possible = new List<DirectiveType>();
            foreach (DirectiveProfile profile in rules.profiles ?? Array.Empty<DirectiveProfile>())
            {
                if (profile != null && profile.type != DirectiveType.None && profile.type != state.directives.previous && IsUseful(state, profile.type))
                {
                    possible.Add(profile.type);
                }
            }
            state.directives.offers = new List<DirectiveType>();
            while (possible.Count > 0 && state.directives.offers.Count < rules.choices)
            {
                int index = random.Next(possible.Count);
                state.directives.offers.Add(possible[index]);
                possible.RemoveAt(index);
            }
        }

        /// <summary>Faux si la base n'a pas encore la salle que cette directive ferait travailler plus vite.</summary>
        private static bool IsUseful(CampaignState state, DirectiveType type)
        {
            switch (type)
            {
                case DirectiveType.Research: return HasRoom(state, RoomType.Laboratory);
                case DirectiveType.Workshop: return HasRoom(state, RoomType.Workshop);
                default: return true;
            }
        }

        private static bool HasRoom(CampaignState state, RoomType type)
        {
            return state.facility?.rooms != null && state.facility.rooms.Exists(room => room != null && room.type == type);
        }

        /// <summary>Choisit une des directives proposées. Le choix est définitif jusqu'au bilan suivant.</summary>
        public static bool Choose(CampaignState state, DirectiveType type, StoryRules story)
        {
            DirectiveProfile profile = story?.Directives?.Find(type);
            if (profile == null || !IsPending(state) || !state.directives.offers.Contains(type))
            {
                return false;
            }
            state.directives.active = type;
            state.directives.value = profile.value;
            state.directives.offers.Clear();
            return true;
        }

        /// <summary>« Directive : Priorité à la recherche (recherche +30 %) » ; vide si aucune n'est en vigueur.</summary>
        public static string FormatProgressLine(CampaignState state, StoryRules story)
        {
            DirectiveProfile profile = state?.directives != null ? story?.Directives?.Find(state.directives.active) : null;
            return profile == null ? string.Empty : $"Directive : {profile.name} ({string.Format(profile.summary, state.directives.value)})";
        }

        /// <summary>Colonne de la fenêtre : le nom et l'effet.</summary>
        public static string FormatOffer(DirectiveProfile profile)
        {
            return profile == null ? string.Empty
                : $"<size=26><b>{profile.name.ToUpperInvariant()}</b></size>\n\n{string.Format(profile.description, profile.value)}";
        }
    }
}
