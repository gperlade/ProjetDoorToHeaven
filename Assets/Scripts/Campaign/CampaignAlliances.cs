using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>Peuples qui peuvent devenir nos alliés (étape 83). L'ordre est sauvegardé : ne jamais renuméroter.</summary>
    public enum AllyFaction
    {
        [InspectorName("Tok'ra")] Tokra = 0,
        [InspectorName("Jaffas libres")] FreeJaffa = 1,
        [InspectorName("Asgard")] Asgard = 2
    }

    /// <summary>Aide particulière d'un allié ; les autres bonus passent par les effets de la recherche (ResearchEffect).</summary>
    public enum AllianceAbility
    {
        [InspectorName("Aucune")] None = 0,
        /// <summary>Interrogatoires plus courts (valeur : %).</summary>
        [InspectorName("Interrogatoires plus courts (%)")] FastInterrogation = 1,
        /// <summary>Les gardes du site sont signalés au début de la mission (valeur : 1).</summary>
        [InspectorName("Gardes du site signalés")] EnemyIntel = 2,
        /// <summary>L'invasion recule d'un cran régulièrement (valeur : jours).</summary>
        [InspectorName("Invasion retardée (jours par cran)")] FleetSabotage = 3,
        /// <summary>Un guerrier accompagne l'équipe, puis se repose (valeur : jours de repos).</summary>
        [InspectorName("Guerrier allié (jours de repos)")] Warrior = 4,
        /// <summary>Un soldat à terre qui va mourir est ramené à l'infirmerie, une fois par mission (valeur : 1).</summary>
        [InspectorName("Téléportation d'urgence")] EmergencyBeam = 5
    }

    /// <summary>Un palier d'alliance : ce qu'il coûte en points, et ce qu'il apporte.</summary>
    [Serializable]
    public sealed class AllianceLevel
    {
        [Tooltip("Points pour l'atteindre.")]
        [Min(1)] public int points = 1;
        [Tooltip("Nom court du palier.")]
        public string title = string.Empty;
        [Tooltip("Ce qu'il apporte, en une phrase (fenêtre des alliances et annonce).")]
        [TextArea(1, 3)] public string benefit = string.Empty;
        [Tooltip("Texte de l'annonce.")]
        [TextArea(2, 6)] public string news = string.Empty;
        [Tooltip("Cadeau, une seule fois.")]
        public DecisionEffects gift = new DecisionEffects();
        [Tooltip("Bonus permanents, les mêmes que ceux de la recherche.")]
        public ResearchEffect[] effects = Array.Empty<ResearchEffect>();
        public AllianceAbility ability;
        [Tooltip("Valeur de l'aide particulière (voir son nom).")]
        [Min(0)] public int abilityValue;
    }

    /// <summary>Un allié possible et ses paliers.</summary>
    [Serializable]
    public sealed class AllianceProfile
    {
        public AllyFaction faction;
        [TextArea(2, 4)] public string description = string.Empty;
        [Tooltip("Ce qui rapproche de lui, pour le joueur.")]
        [TextArea(1, 3)] public string earnedBy = string.Empty;
        public AllianceLevel[] levels = Array.Empty<AllianceLevel>();
    }

    /// <summary>Réglages des alliances (étape 83), créés par CampaignSettings.</summary>
    [Serializable]
    public sealed class AllianceRules
    {
        [Header("Tok'ra : points gagnés")]
        public int sabotage = 2;
        public int leaderCaptured = 3;
        public int leaderKilled = 1;
        public int interrogation = 1;
        [Header("Jaffas libres : points gagnés ou perdus")]
        public int rescue = 2;
        [Tooltip("Agent de la Tok'ra ou chef des Jaffas libres conduit aux anneaux (étape 154).")]
        public int escort = 3;
        public int villageSaved = 3;
        public int villageLost = -2;
        public int prisonerJoined = 1;
        [Tooltip("Le guerrier qu'ils nous ont prêté est mort.")]
        public int warriorLost = -2;
        [Header("Asgard : points gagnés")]
        public int recovery = 2;
        [Tooltip("Par super-soldat détruit, zone sécurisée, au plus deux par mission.")]
        public int superSoldier = 1;
        public int baseDefended = 2;
        [Tooltip("Un monde envahi par les Réplicateurs est nettoyé (étape 85).")]
        public int worldCleansed = 3;
        [Header("Les alliés")]
        public AllianceProfile[] profiles = CreateDefaults();

        /// <summary>De quoi donner les cadeaux des paliers (recrues, adresses…), comme pour une décision. Rempli par CampaignSettings.</summary>
        [NonSerialized] public DecisionRules Rewards = new DecisionRules();

        /// <summary>Super-soldats comptés au plus par mission.</summary>
        public const int MaxSuperSoldiers = 2;

        public AllianceProfile Find(AllyFaction faction)
        {
            foreach (AllianceProfile profile in profiles ?? Array.Empty<AllianceProfile>())
            {
                if (profile != null && profile.faction == faction)
                {
                    return profile;
                }
            }
            return null;
        }

        /// <summary>Alliances d'origine (modifiables ensuite dans CampaignSettings).</summary>
        public static AllianceProfile[] CreateDefaults()
        {
            return new[]
            {
                new AllianceProfile
                {
                    faction = AllyFaction.Tokra,
                    description = "Des Goa'ulds qui ont renoncé à régner. Ils partagent un corps avec un hôte consentant, et ils espionnent les Grands Maîtres "
                        + "depuis deux mille ans.",
                    earnedBy = "sabotages, chefs capturés, prisonniers interrogés, agents escortés",
                    levels = new[]
                    {
                        new AllianceLevel
                        {
                            points = 4, title = "Premier contact", benefit = "Interrogatoires deux fois plus courts, et une adresse.",
                            news = "Une femme aux yeux trop calmes a passé la porte, seule et sans arme. Sa voix a changé au milieu d'une phrase.\n"
                                + "« Vous gênez les mêmes maîtres que nous. Il serait dommage que chacun travaille dans son coin. »",
                            gift = new DecisionEffects { addresses = 1 }, ability = AllianceAbility.FastInterrogation, abilityValue = 50
                        },
                        new AllianceLevel
                        {
                            points = 10, title = "Agents infiltrés", benefit = "Les gardes du site sont signalés au début de chaque mission.",
                            news = "La liste tient sur une feuille : des noms de code, et les mondes où ils servent un dieu qu'ils détestent.\n"
                                + "« Avant chaque départ, demandez-nous. L'un d'eux aura vu les gardes. »",
                            ability = AllianceAbility.EnemyIntel, abilityValue = 1
                        },
                        new AllianceLevel
                        {
                            points = 18, title = "Sabotage de l'intérieur", benefit = "Les préparatifs de l'invasion reculent d'un cran tous les 30 jours.",
                            news = "Deux de leurs agents travaillent sur les chantiers de Montu. Ils n'attendaient qu'un ordre.\n"
                                + "« Un vaisseau qui explose attire l'attention. Un vaisseau qui ne démarre pas, personne n'en parle. »",
                            ability = AllianceAbility.FleetSabotage, abilityValue = 30
                        }
                    }
                },
                new AllianceProfile
                {
                    faction = AllyFaction.FreeJaffa,
                    description = "Des guerriers qui ne servent plus aucun dieu. Leur marque au front rappelle ce qu'ils ont quitté. Ils n'oublient ni une dette, "
                        + "ni un affront.",
                    earnedBy = "sauvetages, villages défendus, prisonniers ralliés",
                    levels = new[]
                    {
                        new AllianceLevel
                        {
                            points = 4, title = "Frères d'armes", benefit = "Un guerrier jaffa rejoint la base.",
                            news = "Ils ont allumé un feu devant notre porte, et ils ont parlé jusqu'à l'aube. Au matin, l'un d'eux est resté.\n"
                                + "« Vous vous battez pour des gens qui ne vous ont rien demandé. Je veux voir cela de près. »",
                            gift = new DecisionEffects { volunteers = 1, volunteerClassId = "Class_Jaffa" }
                        },
                        new AllianceLevel
                        {
                            points = 10, title = "Renfort", benefit = "Un guerrier jaffa accompagne l'équipe en mission, puis se repose 12 jours.",
                            news = "Leur conseil a voté. Un guerrier attendra près de la porte, prêt à partir avec notre prochaine équipe.\n"
                                + "« Ramenez-le vivant, et il reviendra. »",
                            ability = AllianceAbility.Warrior, abilityValue = 12
                        },
                        new AllianceLevel
                        {
                            points = 18, title = "Armée libre", benefit = "+20 % d'expérience en mission, et le guerrier ne se repose plus que 6 jours.",
                            news = "Trois bataillons ont changé de camp en une seule nuit. Ils s'entraînent maintenant avec nos soldats.\n"
                                + "« Vous tirez bien. Nous allons vous apprendre à tomber moins souvent. »",
                            effects = new[] { new ResearchEffect(ResearchEffectType.Experience, 20) }, ability = AllianceAbility.Warrior, abilityValue = 6
                        }
                    }
                },
                new AllianceProfile
                {
                    faction = AllyFaction.Asgard,
                    description = "Une race très ancienne, qui protège les jeunes mondes depuis ses vaisseaux. Elle observe longtemps avant d'aider.",
                    earnedBy = "artefacts rapportés, super-soldats détruits, base défendue, mondes libérés des Réplicateurs",
                    levels = new[]
                    {
                        new AllianceLevel
                        {
                            points = 4, title = "Conseils médicaux", benefit = "Soins 25 % plus rapides.",
                            news = "Un éclair blanc, et une silhouette grise se tenait devant l'infirmerie. Elle a regardé nos appareils en silence.\n"
                                + "« Vos méthodes sont… surprenantes. Permettez quelques corrections. »",
                            effects = new[] { new ResearchEffect(ResearchEffectType.HealingSpeed, 25) }
                        },
                        new AllianceLevel
                        {
                            points = 10, title = "Capteurs", benefit = "Adresses trouvées 25 % plus vite, 25 % de matériaux en plus.",
                            news = "Leurs capteurs lisent un filon de naquadah à travers une montagne. Ils nous en prêtent un, sans mode d'emploi.\n"
                                + "« Ce n'est pas une arme. Vous avez posé la question trois fois. »",
                            effects = new[] { new ResearchEffect(ResearchEffectType.DiscoverySpeed, 25), new ResearchEffect(ResearchEffectType.RecoveredMaterials, 25) }
                        },
                        new AllianceLevel
                        {
                            points = 18, title = "Rayon de téléportation",
                            benefit = "Une fois par mission, un soldat à terre qui va mourir est ramené à l'infirmerie.",
                            news = "Un de leurs vaisseaux restera en orbite pendant nos missions. Il n'interviendra pas dans les combats.\n"
                                + "« Mais nous ne regarderons pas vos soldats mourir. »",
                            ability = AllianceAbility.EmergencyBeam, abilityValue = 1
                        }
                    }
                }
            };
        }
    }

    /// <summary>Alliances dans la sauvegarde. Une place par peuple, dans l'ordre d'AllyFaction.</summary>
    [Serializable]
    public sealed class AllianceState
    {
        public int[] points = new int[CampaignAlliances.FactionCount];
        /// <summary>Paliers atteints : un palier reste acquis, même si des points sont perdus ensuite.</summary>
        public int[] levels = new int[CampaignAlliances.FactionCount];
        /// <summary>Repos du guerrier jaffa, en heures (0 : prêt à partir).</summary>
        public int warriorRest;
        /// <summary>Heures depuis le dernier sabotage de la flotte par les Tok'ra.</summary>
        public int fleetHours;
    }

    /// <summary>
    /// Alliances (étape 83), logique pure et testable. Trois peuples observent nos missions. Ce que nous faisons les rapproche de nous ;
    /// chaque palier atteint est annoncé, donne un cadeau et une aide permanente. Rien à payer : c'est la façon de jouer qui décide.
    /// </summary>
    public static class CampaignAlliances
    {
        public const int FactionCount = 3;
        private static readonly Random SharedRandom = new Random();

        private static AllianceState Ensure(CampaignState state)
        {
            state.alliances ??= new AllianceState();
            if (state.alliances.points == null || state.alliances.points.Length != FactionCount)
            {
                state.alliances.points = new int[FactionCount];
            }
            if (state.alliances.levels == null || state.alliances.levels.Length != FactionCount)
            {
                state.alliances.levels = new int[FactionCount];
            }
            return state.alliances;
        }

        public static int GetPoints(CampaignState state, AllyFaction faction) => state != null ? Ensure(state).points[(int)faction] : 0;

        /// <summary>Paliers atteints avec ce peuple (0 : pas encore de contact).</summary>
        public static int GetLevel(CampaignState state, AllyFaction faction) => state != null ? Ensure(state).levels[(int)faction] : 0;

        // ------------------------------------------------------------------
        // Points et paliers
        // ------------------------------------------------------------------

        /// <summary>Ajoute (ou retire) des points. Un palier atteint est annoncé, son cadeau est donné tout de suite.</summary>
        public static void AddPoints(CampaignState state, AllyFaction faction, int amount, StoryRules story, Random random = null)
        {
            AllianceProfile profile = story?.Alliances?.Find(faction);
            if (state == null || profile == null || amount == 0)
            {
                return;
            }
            AllianceState alliances = Ensure(state);
            int index = (int)faction;
            alliances.points[index] = Math.Max(0, alliances.points[index] + amount);
            while (alliances.levels[index] < profile.levels.Length && alliances.points[index] >= profile.levels[alliances.levels[index]].points)
            {
                AllianceLevel level = profile.levels[alliances.levels[index]];
                alliances.levels[index]++;
                Reach(state, faction, level, alliances.levels[index], story, random ?? SharedRandom);
            }
        }

        private static void Reach(CampaignState state, AllyFaction faction, AllianceLevel level, int number, StoryRules story, Random random)
        {
            state.bonuses ??= new CampaignBonuses();
            foreach (ResearchEffect effect in level.effects ?? Array.Empty<ResearchEffect>())
            {
                CampaignResearch.AddEffect(state.bonuses, effect);
            }
            string changes = level.gift != null ? CampaignDecisions.Apply(state, level.gift, story, story.Alliances.Rewards ?? new DecisionRules(), random) : string.Empty;
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews
            {
                type = StoryNewsType.Alliance,
                detail = $"ALLIANCE : {GetName(faction).ToUpperInvariant()}\n{level.news}\n\n<b>Palier {number} — {level.title}</b>\n{level.benefit}"
                    + (changes.Length > 0 ? "\n\n" + changes : string.Empty)
            });
        }

        /// <summary>Bonus permanents des paliers atteints, ajoutés à ceux de la recherche (CampaignResearch.RefreshBonuses).</summary>
        public static void AddBonuses(CampaignState state, AllianceRules rules, CampaignBonuses bonuses)
        {
            foreach (AllianceProfile profile in rules?.profiles ?? Array.Empty<AllianceProfile>())
            {
                int reached = profile != null ? Math.Min(GetLevel(state, profile.faction), profile.levels.Length) : 0;
                for (int i = 0; i < reached; i++)
                {
                    foreach (ResearchEffect effect in profile.levels[i].effects ?? Array.Empty<ResearchEffect>())
                    {
                        CampaignResearch.AddEffect(bonuses, effect);
                    }
                }
            }
        }

        /// <summary>Valeur d'une aide particulière : celle du plus haut palier atteint qui la donne ; 0 si aucun allié ne l'apporte encore.</summary>
        public static int GetAbility(CampaignState state, AllianceRules rules, AllianceAbility ability)
        {
            int value = 0;
            foreach (AllianceProfile profile in rules?.profiles ?? Array.Empty<AllianceProfile>())
            {
                int reached = profile != null && state != null ? Math.Min(GetLevel(state, profile.faction), profile.levels.Length) : 0;
                for (int i = 0; i < reached; i++)
                {
                    value = profile.levels[i].ability == ability ? profile.levels[i].abilityValue : value;
                }
            }
            return value;
        }

        // ------------------------------------------------------------------
        // Le temps passe, une mission commence, une mission se termine
        // ------------------------------------------------------------------

        public static void Progress(CampaignState state, int hours, StoryRules story)
        {
            if (state == null || story?.Alliances == null || hours <= 0 || state.IsCampaignOver)
            {
                return;
            }
            AllianceState alliances = Ensure(state);
            alliances.warriorRest = Math.Max(0, alliances.warriorRest - hours);
            int days = GetAbility(state, story.Alliances, AllianceAbility.FleetSabotage);
            if (days <= 0)
            {
                return;
            }
            alliances.fleetHours += hours;
            if (alliances.fleetHours < days * BaseConstruction.HoursPerDay)
            {
                return;
            }
            alliances.fleetHours = 0;
            CampaignStory.ReduceInvasion(state, story, 1);
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews
            {
                type = StoryNewsType.Alliance,
                detail = "LES TOK'RA ONT FRAPPÉ\nUn vaisseau de la flotte n'a pas démarré ce matin. Les mécaniciens ont tout démonté, sans rien trouver.\n\n"
                    + "Préparatifs de l'invasion −1 cran"
            });
        }

        /// <summary>Aides alliées de la mission qui commence : gardes signalés, guerrier, téléportation d'urgence. Peut être rappelé avant le départ.</summary>
        public static void PreparePlan(CampaignState state, StoryRules story, MissionPlan plan)
        {
            AllianceRules rules = story?.Alliances;
            if (state == null || rules == null || plan == null || plan.testMap)
            {
                return;
            }
            plan.emergencyBeam = GetAbility(state, rules, AllianceAbility.EmergencyBeam) > 0;
            if (plan.type == MissionType.BaseDefense || plan.type == MissionType.Ambush)
            {
                return; // l'ennemi vient à nous : la base a ses propres gardes, et personne n'accompagnait l'expédition
            }
            plan.guardsReported = GetAbility(state, rules, AllianceAbility.EnemyIntel) > 0 && !plan.infested && !plan.trust; // pas d'agent chez les Réplicateurs, ni chez le Trust
            plan.allyName = IsWarriorReady(state, rules) ? DrawWarriorName(state, plan.seed) : string.Empty;
        }

        /// <summary>Un guerrier des Jaffas libres attend près de la porte.</summary>
        public static bool IsWarriorReady(CampaignState state, AllianceRules rules)
        {
            return state != null && GetAbility(state, rules, AllianceAbility.Warrior) > 0 && Ensure(state).warriorRest <= 0;
        }

        /// <summary>Nom d'après la graine de la mission (le même si elle est recommencée), différent de ceux des soldats de la base.</summary>
        private static string DrawWarriorName(CampaignState state, int seed)
        {
            var taken = new List<string>();
            foreach (SoldierRecord soldier in state.soldiers)
            {
                taken.Add(soldier.name);
            }
            return SoldierNames.Generate(new Random(unchecked(seed * 47 + 13)), taken, SoldierOrigin.Jaffa).Name;
        }

        /// <summary>Fin de mission : points gagnés selon ce qui a été fait, et repos du guerrier. Écrit la ligne du rapport.</summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story)
        {
            AllianceRules rules = story?.Alliances;
            if (state == null || report == null || rules == null || state.IsCampaignOver)
            {
                return;
            }
            var gains = new int[FactionCount];
            if (report.victory && report.infested)
            {
                gains[(int)AllyFaction.Asgard] += rules.worldCleansed; // étape 85 : ni sabotage ni objectif goa'uld
            }
            else if (report.victory && !report.trust) // étape 145 : une affaire entre humains
            {
                switch (report.missionType)
                {
                    case MissionType.Sabotage: gains[(int)AllyFaction.Tokra] += rules.sabotage; break;
                    case MissionType.Capture: gains[(int)AllyFaction.Tokra] += report.leaderCaptured ? rules.leaderCaptured : rules.leaderKilled; break;
                    case MissionType.Rescue: gains[(int)AllyFaction.FreeJaffa] += rules.rescue; break;
                    case MissionType.Escort:
                        if (Objectives.EscortRules.GetFaction(report.envoy) is AllyFaction escorted)
                        {
                            gains[(int)escorted] += rules.escort;
                        }
                        break;
                    case MissionType.Defense:
                    case MissionType.Evacuation: gains[(int)AllyFaction.FreeJaffa] += rules.villageSaved; break;
                    case MissionType.Study: // étape 125 : ce que disent les Anciens intéresse aussi les Asgards
                    case MissionType.Recovery: gains[(int)AllyFaction.Asgard] += rules.recovery; break;
                    case MissionType.BaseDefense: gains[(int)AllyFaction.Asgard] += rules.baseDefended; break;
                }
                int superSoldiers = 0;
                foreach (DefeatedEnemy defeated in report.defeatedEnemies ?? new List<DefeatedEnemy>())
                {
                    superSoldiers += defeated.typeKey == "kull" ? defeated.count : 0;
                }
                gains[(int)AllyFaction.Asgard] += Math.Min(superSoldiers, AllianceRules.MaxSuperSoldiers) * rules.superSoldier;
            }
            else if (MissionTypeRules.IsVillageCall(report.missionType))
            {
                gains[(int)AllyFaction.FreeJaffa] += rules.villageLost;
            }
            if (!string.IsNullOrEmpty(report.allyName))
            {
                Ensure(state).warriorRest = GetAbility(state, rules, AllianceAbility.Warrior) * BaseConstruction.HoursPerDay;
                gains[(int)AllyFaction.FreeJaffa] += report.allyLost ? rules.warriorLost : 0;
            }

            gains[(int)AllyFaction.Tokra] += CampaignHosts.GetLoss(state, report); // étape 162
            var parts = new List<string>();
            for (int i = 0; i < FactionCount; i++)
            {
                if (gains[i] != 0 && rules.Find((AllyFaction)i) != null)
                {
                    parts.Add(FormatChange((AllyFaction)i, gains[i]));
                    AddPoints(state, (AllyFaction)i, gains[i], story);
                }
            }
            report.allianceNews = FormatReport(report, parts);
        }

        /// <summary>Lignes du rapport de mission : le guerrier perdu, le soldat ramené par les Asgard, les points gagnés.</summary>
        private static string FormatReport(MissionReport report, List<string> gains)
        {
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(report.allyName) && report.allyLost)
            {
                lines.Add($"{report.allyName}, guerrier des Jaffas libres, est mort à nos côtés.");
            }
            if (!string.IsNullOrEmpty(report.beamedName))
            {
                lines.Add($"Les Asgard ont ramené {report.beamedName} à l'infirmerie.");
            }
            if (gains.Count > 0)
            {
                lines.Add("Alliances : " + string.Join(", ", gains));
            }
            return string.Join("\n", lines);
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static string GetName(AllyFaction faction)
        {
            switch (faction)
            {
                case AllyFaction.Tokra: return "Tok'ra";
                case AllyFaction.FreeJaffa: return "Jaffas libres";
                default: return "Asgard";
            }
        }

        /// <summary>« Tok'ra +2 ».</summary>
        public static string FormatChange(AllyFaction faction, int amount) => $"{GetName(faction)} {(amount > 0 ? "+" : "−")}{Math.Abs(amount)}";

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.Alliance;

        public static string FormatNewsTitle(StoryNews news) => news.detail.Split('\n')[0];

        public static string FormatNewsBody(StoryNews news)
        {
            int end = news.detail.IndexOf('\n');
            return end < 0 ? string.Empty : news.detail.Substring(end + 1);
        }

        /// <summary>« Palier 1 sur 3 — 6 / 10 points », « Pas encore de contact — 2 / 4 points », « Palier 3 sur 3 ».</summary>
        public static string FormatProgress(CampaignState state, AllianceProfile profile)
        {
            int level = GetLevel(state, profile.faction);
            string text = level == 0 ? "Pas encore de contact" : $"Palier {level} sur {profile.levels.Length}";
            return level < profile.levels.Length
                ? $"{text} — {Math.Min(GetPoints(state, profile.faction), profile.levels[level].points)} / {profile.levels[level].points} points" : text;
        }

        /// <summary>Fiche d'un allié : qui il est, où nous en sommes, ses paliers (vert : atteints), et ce qui le rapproche de nous.</summary>
        public static string FormatProfile(CampaignState state, AllianceProfile profile)
        {
            int level = GetLevel(state, profile.faction);
            var text = new StringBuilder();
            text.Append(profile.description).Append("\n\n<b>").Append(FormatProgress(state, profile)).Append("</b>\n");
            for (int i = 0; i < profile.levels.Length; i++)
            {
                text.Append("\n<color=").Append(i < level ? "#8CFF8C" : i == level ? "#E0B45A" : "#8A8A8A").Append("><b>").Append(i + 1).Append(". ")
                    .Append(profile.levels[i].title).Append("</b>\n").Append(profile.levels[i].benefit).Append("</color>\n");
            }
            text.Append("\n<color=#8FD0FF>Pour les convaincre :</color> ").Append(profile.earnedBy).Append('.');
            if (profile.faction == AllyFaction.FreeJaffa && state?.alliances != null && state.alliances.warriorRest > 0)
            {
                text.Append("\nLeur guerrier se repose encore ").Append(CampaignMedical.FormatDuration(state.alliances.warriorRest)).Append('.');
            }
            return text.ToString();
        }
    }
}
