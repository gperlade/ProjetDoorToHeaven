using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>Une opération de l'ennemi et ses effets (étape 67). La liste est dans CampaignSettings ; 0 ou décoché : pas d'effet.</summary>
    [Serializable]
    public sealed class EnemyOperation
    {
        [Tooltip("Identifiant, à ne plus changer une fois une partie commencée.")]
        public string id = string.Empty;
        public string name = string.Empty;
        [Tooltip("Ce que nos informateurs ont appris (les effets sont ajoutés tout seuls).")]
        [TextArea(2, 4)] public string text = string.Empty;
        [Tooltip("Points de vie des ennemis, en plus.")]
        [Range(0, 5)] public int enemyHealth;
        [Tooltip("Visée des ennemis, en plus.")]
        [Range(0, 30)] public int enemyAim;
        [Tooltip("Niveaux de menace en plus : des ennemis plus dangereux.")]
        [Range(0, 3)] public int threatLevels;
        [Tooltip("Part du financement mensuel perdue, en %.")]
        [Range(0, 90)] public int fundingLoss;
        [Tooltip("Vitesse des préparatifs de l'invasion en plus, en %.")]
        [Range(0, 200)] public int invasionSpeed;
        [Tooltip("Vitesse des soins en moins, en % (pour les blessures reçues pendant l'opération).")]
        [Range(0, 90)] public int healingLoss;
        [Tooltip("Vitesse des super-ordinateurs en moins, en %.")]
        [Range(0, 90)] public int discoveryLoss;
        [Tooltip("Risque d'embuscade des expéditions en plus, en points.")]
        [Range(0, 50)] public int expeditionRisk;
        [Tooltip("La sonde ne peut plus être envoyée.")]
        public bool blocksProbe;
        [Tooltip("Le comptoir d'échange est fermé.")]
        public bool blocksTrade;

        public EnemyOperation Clone() => (EnemyOperation)MemberwiseClone();
    }

    /// <summary>Opération préparée ou en cours, sauvegardée dans la partie avec une copie de ses effets.</summary>
    [Serializable]
    public sealed class OperationState
    {
        public EnemyOperation current = new EnemyOperation();
        /// <summary>Relais qui la coordonne : une mission là-bas l'empêche.</summary>
        public DiscoveredAddress address = new DiscoveredAddress();
        /// <summary>Faux : elle se prépare. Vrai : ses effets agissent.</summary>
        public bool started;
        /// <summary>Heures avant son début, puis avant sa fin.</summary>
        public int hoursLeft;
        /// <summary>Heures avant la prochaine (0 : pas encore tiré).</summary>
        public int hoursToNext;
        public List<string> seen = new List<string>();

        /// <summary>JsonUtility recrée un objet vide à la place de null.</summary>
        public bool Exists => current != null && !string.IsNullOrEmpty(current.id);
        public bool IsPrepared => Exists && !started;
        public bool IsActive => Exists && started;
    }

    /// <summary>Réglages des opérations ennemies (étape 67), créés par CampaignSettings.StoryRules.</summary>
    public sealed class OperationRules
    {
        public IReadOnlyList<EnemyOperation> Operations = CreateDefaults();
        /// <summary>La première est découverte entre ces deux jours de campagne.</summary>
        public int FirstDayMin = 26;
        public int FirstDayMax = 32;
        /// <summary>Jours pour l'empêcher, puis durée de ses effets (31 : un bilan mensuel tombe toujours dedans).</summary>
        public int PrepareDays = 8;
        public int DurationDays = 31;
        /// <summary>Jours entre la fin d'une opération et la suivante.</summary>
        public int DelayMin = 16;
        public int DelayMax = 26;
        /// <summary>Confiance gagnée quand une opération est empêchée (en plus de celle de la victoire).</summary>
        public int StoppedConfidence = 2;

        public static EnemyOperation[] CreateDefaults()
        {
            return new[]
            {
                new EnemyOperation
                {
                    id = "alloy", name = "Alliage de guerre", enemyHealth = 1,
                    text = "Les forges de Montu coulent un nouvel alliage. Bientôt, chaque garde portera une cuirasse plus épaisse."
                },
                new EnemyOperation
                {
                    id = "training", name = "Les camps d'entraînement", enemyAim = 10,
                    text = "Des maîtres d'armes rassemblent les troupes de Montu et les font tirer du matin au soir, sur des cibles qui portent nos uniformes."
                },
                new EnemyOperation
                {
                    id = "guard", name = "La garde du temple", threatLevels = 1,
                    text = "Montu rappelle sa garde personnelle des mondes lointains. Ses meilleurs guerriers vont renforcer chaque garnison."
                },
                new EnemyOperation
                {
                    id = "leak", name = "Fuites dans la presse", fundingLoss = 25,
                    text = "Un agent infiltré sur Terre s'apprête à livrer des photos de la base aux journaux. Le gouvernement devra se faire discret, et ses virements aussi."
                },
                new EnemyOperation
                {
                    id = "shipyard", name = "Les chantiers forcés", invasionSpeed = 50,
                    text = "Des milliers de prisonniers vont être envoyés sur les chantiers de la flotte. On y travaillera jour et nuit."
                },
                new EnemyOperation
                {
                    id = "poison", name = "Les lames empoisonnées", healingLoss = 50,
                    text = "Un alchimiste de Montu a trouvé un poison que notre médecine ne connaît pas. Ses soldats vont en recevoir pour leurs armes."
                },
                new EnemyOperation
                {
                    id = "jamming", name = "Le grand brouillage", discoveryLoss = 50, blocksProbe = true,
                    text = "Une antenne enterrée sur une lune va brouiller les transmissions qui passent par les portes."
                },
                new EnemyOperation
                {
                    id = "blockade", name = "Le blocus des marchands", expeditionRisk = 20, blocksTrade = true,
                    text = "Les patrouilles de Montu vont fermer les routes du commerce. Aucun marchand n'osera plus nous ouvrir sa porte."
                }
            };
        }
    }

    /// <summary>
    /// Opérations ennemies (étape 67), logique pure et testable, comme les « événements sombres » de XCOM 2 : nos informateurs apprennent
    /// ce que l'ennemi prépare et d'où il le dirige. Une mission de sabotage là-bas, avant la date prévue, l'empêche. Sinon ses effets
    /// durent un mois. Une seule opération à la fois ; les effets sont copiés dans la partie, chaque règle du jeu les lit par GetEffects.
    /// </summary>
    public static class CampaignOperations
    {
        public const string Detail = "Relais de commandement de Montu.";

        private static readonly Random SharedRandom = new Random();
        private static readonly EnemyOperation NoEffect = new EnemyOperation();

        // ------------------------------------------------------------------
        // Effets
        // ------------------------------------------------------------------

        /// <summary>Effets en ce moment (aucun effet si rien n'est en cours ; jamais null).</summary>
        public static EnemyOperation GetEffects(CampaignState state)
        {
            return state?.operation != null && state.operation.IsActive ? state.operation.current : NoEffect;
        }

        /// <summary>Heures comptées par une horloge accélérée (150 : 3 heures pour 2), exactes même quand le temps passe heure par heure.</summary>
        internal static int ScaleHours(CampaignState state, int hours, int percent)
        {
            if (percent == 100 || hours <= 0)
            {
                return hours;
            }
            long now = (long)state.day * BaseConstruction.HoursPerDay + state.hour;
            return (int)(now * percent / 100 - (now - hours) * percent / 100);
        }

        // ------------------------------------------------------------------
        // Le temps passe
        // ------------------------------------------------------------------

        public static void Progress(CampaignState state, int hours, StoryRules story, DiscoveryRules discovery, Random random = null)
        {
            OperationRules rules = story?.Operations;
            if (state == null || rules?.Operations == null || rules.Operations.Count == 0 || discovery == null || hours <= 0
                || !state.storyInitialized || state.IsCampaignOver)
            {
                return;
            }
            random ??= SharedRandom;
            OperationState operation = state.operation ??= new OperationState();
            operation.seen ??= new List<string>();
            while (hours > 0)
            {
                int step;
                if (operation.Exists)
                {
                    step = Math.Min(hours, Math.Max(1, operation.hoursLeft));
                    operation.hoursLeft -= step;
                    if (operation.hoursLeft <= 0)
                    {
                        if (operation.started)
                        {
                            End(operation, rules, random);
                        }
                        else
                        {
                            Start(state, rules);
                        }
                    }
                }
                else
                {
                    if (operation.hoursToNext <= 0)
                    {
                        // Première fois : jour de campagne tiré au hasard ; bientôt, si ce jour est déjà passé (sauvegarde plus ancienne).
                        int day = random.Next(rules.FirstDayMin, Math.Max(rules.FirstDayMin, rules.FirstDayMax) + 1);
                        int now = state.day * BaseConstruction.HoursPerDay + state.hour - hours;
                        operation.hoursToNext = Math.Max(BaseConstruction.HoursPerDay, day * BaseConstruction.HoursPerDay - now);
                    }
                    step = Math.Min(hours, operation.hoursToNext);
                    operation.hoursToNext -= step;
                    if (operation.hoursToNext <= 0)
                    {
                        Prepare(state, rules, discovery, random);
                    }
                }
                hours -= step;
            }
        }

        /// <summary>Nos informateurs découvrent une opération : tirée parmi celles qu'on n'a pas encore vues.</summary>
        internal static void Prepare(CampaignState state, OperationRules rules, DiscoveryRules discovery, Random random, string id = null)
        {
            OperationState operation = state.operation ??= new OperationState();
            var possible = new List<EnemyOperation>();
            Collect(rules, operation.seen, id, possible);
            if (possible.Count == 0 && operation.seen.Count > 0)
            {
                operation.seen.RemoveRange(0, operation.seen.Count - 1); // toutes vues : on recommence, sans reprendre la dernière
                Collect(rules, operation.seen, id, possible);
            }
            if (possible.Count == 0)
            {
                operation.hoursToNext = DrawDelay(rules, random);
                return;
            }
            EnemyOperation chosen = possible[random.Next(possible.Count)];
            operation.seen.Add(chosen.id);
            operation.current = chosen.Clone();
            operation.started = false;
            operation.hoursLeft = Math.Max(1, rules.PrepareDays) * BaseConstruction.HoursPerDay;
            operation.address = CampaignDiscovery.CreateAddress(state, discovery, random);
            operation.address.description = $"{discovery.Environments[random.Next(discovery.Environments.Count)]}. {Detail}";
            AddNews(state, StoryNewsType.OperationPrepared);
        }

        private static void Collect(OperationRules rules, List<string> seen, string id, List<EnemyOperation> possible)
        {
            foreach (EnemyOperation operation in rules.Operations)
            {
                if (operation != null && !string.IsNullOrEmpty(operation.id) && (id != null ? operation.id == id : !seen.Contains(operation.id)))
                {
                    possible.Add(operation);
                }
            }
        }

        private static void Start(CampaignState state, OperationRules rules)
        {
            state.operation.started = true;
            state.operation.hoursLeft = Math.Max(1, rules.DurationDays) * BaseConstruction.HoursPerDay;
            state.operation.address = new DiscoveredAddress();
            AddNews(state, StoryNewsType.OperationStarted);
        }

        private static void End(OperationState operation, OperationRules rules, Random random)
        {
            operation.current = new EnemyOperation();
            operation.address = new DiscoveredAddress();
            operation.started = false;
            operation.hoursLeft = 0;
            operation.hoursToNext = DrawDelay(rules, random);
        }

        private static int DrawDelay(OperationRules rules, Random random)
        {
            return random.Next(Math.Max(1, rules.DelayMin), Math.Max(rules.DelayMin, rules.DelayMax) + 1) * BaseConstruction.HoursPerDay;
        }

        private static void AddNews(CampaignState state, StoryNewsType type)
        {
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = type, detail = state.operation.current.name });
        }

        // ------------------------------------------------------------------
        // La mission qui l'empêche
        // ------------------------------------------------------------------

        /// <summary>Vrai si cette adresse est celle du relais qui prépare l'opération : la mission y est un sabotage.</summary>
        public static bool IsTarget(CampaignState state, string designation)
        {
            return !string.IsNullOrEmpty(designation) && state?.operation != null && state.operation.IsPrepared
                && state.operation.address != null && state.operation.address.designation == designation;
        }

        public static void AddDestinations(CampaignState state, List<IGateDestination> result)
        {
            if (state?.operation != null && state.operation.IsPrepared && state.operation.address != null
                && !string.IsNullOrEmpty(state.operation.address.designation))
            {
                result.Insert(0, state.operation.address);
            }
        }

        /// <summary>Retour de mission : le relais détruit, l'opération n'aura pas lieu. En cas d'échec, on peut réessayer jusqu'à la date prévue.</summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, Random random = null)
        {
            if (report == null || !report.victory || !IsTarget(state, report.destination))
            {
                return;
            }
            OperationRules rules = story?.Operations ?? new OperationRules();
            report.operationStopped = state.operation.current.name;
            state.confidence = Math.Clamp(state.confidence + rules.StoppedConfidence, 0, 100);
            End(state.operation, rules, random ?? SharedRandom);
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news)
        {
            return news.type == StoryNewsType.OperationPrepared || news.type == StoryNewsType.OperationStarted;
        }

        /// <summary>Effets en clair, calculés depuis les chiffres : « PV des ennemis +1 · … ».</summary>
        public static string FormatEffects(EnemyOperation operation)
        {
            var parts = new List<string>();
            Add(parts, operation.enemyHealth, $"points de vie des ennemis +{operation.enemyHealth}");
            Add(parts, operation.enemyAim, $"visée des ennemis +{operation.enemyAim}");
            Add(parts, operation.threatLevels, "ennemis plus dangereux en mission");
            Add(parts, operation.fundingLoss, $"financement du mois −{operation.fundingLoss} %");
            Add(parts, operation.invasionSpeed, $"préparatifs de l'invasion {operation.invasionSpeed} % plus rapides");
            Add(parts, operation.healingLoss, $"blessures {100 * operation.healingLoss / Math.Max(1, 100 - operation.healingLoss)} % plus longues à soigner");
            Add(parts, operation.discoveryLoss, $"recherche d'adresses ralentie de {operation.discoveryLoss} %");
            Add(parts, operation.blocksProbe ? 1 : 0, "plus de sonde");
            Add(parts, operation.blocksTrade ? 1 : 0, "comptoir d'échange fermé");
            Add(parts, operation.expeditionRisk, $"risque des expéditions +{operation.expeditionRisk} %");
            return string.Join(" · ", parts);
        }

        private static void Add(List<string> parts, int value, string text)
        {
            if (value > 0)
            {
                parts.Add(text);
            }
        }

        /// <summary>Ligne de la liste des travaux : l'opération qui se prépare, ou celle qui est en cours.</summary>
        public static string FormatProgressLine(CampaignState state)
        {
            OperationState operation = state?.operation;
            if (operation == null || !operation.Exists)
            {
                return string.Empty;
            }
            string time = CampaignMedical.FormatDuration(operation.hoursLeft);
            return operation.started
                ? $"Opération ennemie « {operation.current.name} » : {FormatEffects(operation.current)} — encore {time}"
                : $"<color=#FF8A70><b>Opération ennemie dans {time} : « {operation.current.name} » (relais sur {operation.address.designation})</b></color>";
        }

        /// <summary>« OPÉRATION ENNEMIE : Alliage de guerre — 6 j 4 h pour l'empêcher » (fenêtre de la porte), ou vide.</summary>
        public static string FormatDestination(CampaignState state, string designation)
        {
            return IsTarget(state, designation)
                ? $"<b>OPÉRATION ENNEMIE</b> : « {state.operation.current.name} » — {CampaignMedical.FormatDuration(state.operation.hoursLeft)} pour l'empêcher"
                : string.Empty;
        }

        public static string FormatNewsTitle(StoryNews news)
        {
            return news.type == StoryNewsType.OperationPrepared ? "L'ENNEMI PRÉPARE UNE OPÉRATION" : "L'OPÉRATION A COMMENCÉ";
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            OperationState operation = state?.operation;
            if (operation == null || !operation.Exists || operation.current.name != news.detail)
            {
                return $"« {news.detail} »"; // nouvelle lue après la fin de l'opération
            }
            OperationRules rules = story?.Operations ?? new OperationRules();
            string effects = $"<b>Effet :</b> {FormatEffects(operation.current)}";
            if (operation.started)
            {
                return $"<b>« {operation.current.name} »</b>\n\nPersonne n'a pu l'empêcher.\n\n{effects}.\n"
                    + $"<b>Durée :</b> {CampaignMedical.FormatDuration(operation.hoursLeft)}.";
            }
            return $"<b>« {operation.current.name} »</b>\n\n{operation.current.text}\n\n{effects}, pendant {rules.DurationDays} jours.\n\n"
                + $"Tout est coordonné depuis un relais, sur <b>{operation.address.designation}</b>. Détruit à temps, il n'y aura pas "
                + $"d'opération.\n\n<b>Temps pour agir : {CampaignMedical.FormatDuration(operation.hoursLeft)}</b> (bouton COMPOSER LA PORTE).";
        }

        /// <summary>Ligne du rapport de mission (vide pour les autres missions).</summary>
        public static string FormatReport(MissionReport report)
        {
            return string.IsNullOrEmpty(report?.operationStopped) ? string.Empty
                : $"Opération ennemie « {report.operationStopped} » empêchée.";
        }
    }
}
