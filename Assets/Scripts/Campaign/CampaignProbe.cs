using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Sonde envoyée vers une adresse (étape 51), sauvegardée dans la partie : la mission qu'elle a vue est gardée telle quelle,
    /// pour que le rapport reste vrai au départ de l'équipe.
    /// </summary>
    [Serializable]
    public sealed class ProbeData
    {
        public string designation = string.Empty;
        public MissionPlan plan = new MissionPlan();
        /// <summary>Temps pendant lequel les informations restent bonnes.</summary>
        public int hoursLeft;

        /// <summary>JsonUtility recrée un objet vide à la place de null.</summary>
        public bool IsActive => hoursLeft > 0 && plan != null && plan.IsSet && !string.IsNullOrEmpty(designation);
    }

    /// <summary>Peut-on envoyer une sonde vers cette adresse ? OK, ou la raison du refus.</summary>
    public enum ProbeCheck
    {
        Ok = 0,
        NoDestination = 1,
        /// <summary>Mission de test : la carte est toujours la même.</summary>
        TestMap = 2,
        /// <summary>Défense d'un village : les ennemis ne sont pas encore arrivés.</summary>
        NoEnemyYet = 3,
        AlreadySent = 4,
        NotEnoughBudget = 5,
        /// <summary>Une opération ennemie brouille la porte (étape 67).</summary>
        Jammed = 6
    }

    /// <summary>Réglages de la sonde (étape 51), créés par CampaignSettings.ProbeRules.</summary>
    public sealed class ProbeRules
    {
        public ProbeRules(long cost, int validDays, EnemyForceTable forces, Func<string, string> enemyName)
        {
            Cost = Math.Max(0, cost);
            ValidHours = Math.Max(1, validDays) * BaseConstruction.HoursPerDay;
            Forces = forces;
            EnemyName = enemyName ?? (key => key);
        }

        public long Cost { get; }
        public int ValidHours { get; }
        /// <summary>Groupes d'ennemis possibles, les mêmes que dans la scène de mission (null : valeurs de départ).</summary>
        public EnemyForceTable Forces { get; }
        /// <summary>Groupes du Trust (étape 145 ; null : valeurs de départ).</summary>
        public EnemyForceTable TrustForces { get; set; }
        /// <summary>Nom affiché d'un type d'ennemi (« jaffa » → « Guerrier jaffa »).</summary>
        public Func<string, string> EnemyName { get; }
    }

    /// <summary>
    /// Sonde envoyée par la porte avant une mission (étape 51, demandée le 2026-12-22), logique pure et testable. Comme dans la série,
    /// elle traverse la première ; comme la « chambre de l'ombre » de XCOM 2, elle annonce le nombre et les types d'ennemis.
    /// Une seule sonde à la fois : en envoyer une ailleurs fait oublier la précédente.
    /// </summary>
    public static class CampaignProbe
    {
        /// <summary>Couleur d'une condition de mission dans les textes (étape 93).</summary>
        public const string ConditionColor = "#8FD0FF";

        /// <summary>Informations encore bonnes sur cette adresse (null : aucune).</summary>
        public static ProbeData Get(CampaignState state, string designation)
        {
            ProbeData probe = state?.probe;
            return probe != null && probe.IsActive && !string.IsNullOrEmpty(designation) && probe.designation == designation ? probe : null;
        }

        public static ProbeCheck Check(CampaignState state, IGateDestination destination, ProbeRules rules)
        {
            if (state == null || destination == null || rules == null)
            {
                return ProbeCheck.NoDestination;
            }
            if (MissionPlanner.UsesTestMap(destination))
            {
                return ProbeCheck.TestMap;
            }
            if (MissionAssignment.GetType(state, destination) == MissionType.Defense)
            {
                return ProbeCheck.NoEnemyYet;
            }
            if (Get(state, destination.Designation) != null)
            {
                return ProbeCheck.AlreadySent;
            }
            if (CampaignOperations.GetEffects(state).blocksProbe)
            {
                return ProbeCheck.Jammed;
            }
            return state.budget < rules.Cost ? ProbeCheck.NotEnoughBudget : ProbeCheck.Ok;
        }

        /// <summary>Envoie la sonde : elle est payée, et la mission qu'elle a vue (plan) est gardée pour le départ.</summary>
        public static ProbeCheck TrySend(CampaignState state, IGateDestination destination, MissionPlan plan, ProbeRules rules)
        {
            ProbeCheck check = Check(state, destination, rules);
            if (check != ProbeCheck.Ok)
            {
                return check;
            }
            if (plan == null || !plan.IsSet)
            {
                return ProbeCheck.NoDestination;
            }
            state.budget -= rules.Cost;
            MissionPlan seen = plan.Clone();
            seen.probed = true;
            state.probe = new ProbeData { designation = destination.Designation, plan = seen, hoursLeft = rules.ValidHours };
            return ProbeCheck.Ok;
        }

        /// <summary>Le temps passe : les ennemis bougent, et les informations finissent par ne plus être bonnes.</summary>
        public static void Progress(CampaignState state, int hours)
        {
            if (state?.probe == null || !state.probe.IsActive || hours <= 0)
            {
                return;
            }
            state.probe.hoursLeft -= hours;
            if (state.probe.hoursLeft <= 0)
            {
                state.probe = new ProbeData();
            }
        }

        /// <summary>Départ de l'équipe : la mission vue par la sonde (null : aucune sonde sur cette adresse). Elle n'est plus gardée ensuite.</summary>
        public static MissionPlan TakePlan(CampaignState state, string designation)
        {
            ProbeData probe = Get(state, designation);
            if (probe == null)
            {
                return null;
            }
            state.probe = new ProbeData();
            return probe.plan;
        }

        /// <summary>Types des ennemis présents au début de la mission, un par ennemi (les renforts n'y sont pas).</summary>
        public static List<string> GetEnemies(MissionPlan plan, EnemyForceTable forces, out int width, out int depth)
        {
            // Mêmes tirages que la scène de mission : ils ne dépendent que de la graine et du niveau de menace, pas de l'équipe envoyée.
            MapGenerationSettings settings = MissionMapRules.CreateSettings(null, plan.type, plan.seed, 1, plan.threatLevel, forces);
            MissionMapRules.ApplyStory(settings, plan.ImposedSite, plan.siteGuards);
            CampaignFinale.Apply(settings, plan); // étape 165
            if (plan.infested)
            {
                InfestationRules.Apply(settings, plan.seed, plan.threatLevel, plan.swarm); // étape 85
            }
            MissionConditionRules.Apply(settings, plan, forces); // étape 93
            CannonRules.Apply(settings, plan); // étape 94
            PriestRules.Apply(settings, plan); // étape 119
            SniperRules.Apply(settings, plan); // étape 137
            width = settings.Width;
            depth = settings.Depth;
            var enemies = new List<string>();
            foreach (string[] group in settings.EnemyGroups)
            {
                enemies.AddRange(group);
            }
            return enemies;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>Les types vus par cette sonde, un par ennemi.</summary>
        public static List<string> GetEnemies(ProbeData probe, ProbeRules rules) => GetEnemies(probe, rules, out _, out _);

        private static List<string> GetEnemies(ProbeData probe, ProbeRules rules, out int width, out int depth)
        {
            return GetEnemies(probe.plan, probe.plan.trust ? rules.TrustForces ?? TrustForceRules.CreateDefault() : rules.Forces, out width, out depth);
        }

        /// <summary>« 8 ennemis : officier jaffa, guerrier jaffa, garde au zat » : chaque type une fois.</summary>
        public static string FormatEnemies(ProbeData probe, ProbeRules rules, out int width, out int depth)
        {
            List<string> enemies = GetEnemies(probe, rules, out width, out depth);
            var names = new List<string>();
            foreach (string key in enemies)
            {
                string name = rules.EnemyName(key) ?? key;
                if (!names.Contains(name))
                {
                    names.Add(name);
                }
            }
            return $"{enemies.Count} ennemi{(enemies.Count > 1 ? "s" : string.Empty)} ({string.Join(", ", names)})";
        }

        /// <summary>Rapport de la sonde pour la fenêtre de la porte (vide : aucune sonde sur cette adresse).</summary>
        public static string FormatReport(CampaignState state, string designation, ProbeRules rules)
        {
            ProbeData probe = Get(state, designation);
            if (probe == null || rules == null)
            {
                return string.Empty;
            }
            string enemies = FormatEnemies(probe, rules, out int width, out int depth);
            string night = probe.plan.timeOfDay == TimeOfDay.Night ? " (on y voit moins loin)" : string.Empty;
            string condition = probe.plan.condition == MissionCondition.None ? string.Empty
                : $"<color={ConditionColor}>{MissionConditionRules.Format(probe.plan.condition)}.</color> "; // étape 93
            string place = probe.plan.ImposedSite == SiteKind.None ? string.Empty : $"Lieu : {SiteKindNames.Get(probe.plan.ImposedSite)}. "; // étape 143
            return $"<b>Sonde :</b> {enemies}, sans compter d'éventuels renforts. {place}{condition}"
                + $"Moment : {TimeOfDayRules.DisplayName(probe.plan.timeOfDay)}{night}. Carte de {width} × {depth} m. "
                + $"Valable encore {CampaignMedical.FormatDuration(probe.hoursLeft)}.";
        }

        public static string FormatButton(ProbeCheck check, ProbeRules rules)
        {
            return check == ProbeCheck.AlreadySent ? "SONDE ENVOYÉE"
                : $"ENVOYER UNE SONDE\n<size=20>{CampaignRules.FormatBudget(rules != null ? rules.Cost : 0)}</size>";
        }

        /// <summary>Pourquoi la sonde ne peut pas partir (vide si elle le peut).</summary>
        public static string FormatCheck(ProbeCheck check)
        {
            switch (check)
            {
                case ProbeCheck.NoEnemyYet: return "Sonde inutile : les ennemis ne sont pas encore arrivés au village.";
                case ProbeCheck.Jammed: return "L'ennemi brouille les transmissions : la sonde ne répondrait pas.";
                case ProbeCheck.NotEnoughBudget: return "Budget insuffisant pour une sonde.";
                default: return string.Empty;
            }
        }
    }
}
