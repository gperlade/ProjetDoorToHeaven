using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;

namespace DoorToHeaven.Campaign.Testing
{
    /// <summary>Décor imposé à la prochaine mission d'essai.</summary>
    public enum TestSetting { Address, Forest, Desert, Snow, Volcano, Ship, Replicators, Mine, Pyramid, Fortress, Village }

    /// <summary>
    /// OUTIL DE TEST (étape 117, à retirer avec le dossier Testing à la fin du développement) : ce que le Game Director veut voir dans la
    /// prochaine mission ordinaire. Les choix ne sont pas sauvegardés et ne servent qu'une fois ; la mission partie, elle, est sauvegardée
    /// comme une autre. Les missions particulières (histoire, appel à l'aide, vaisseau, piste…) ne sont jamais changées.
    /// </summary>
    public sealed class TestMission
    {
        /// <summary>Niveau de menace qui permet toutes les options (canon, infiltré, planeur).</summary>
        private const int FullOptionsThreat = 3;
        private const int PriestThreat = PriestRules.MinLevel;
        private const int SeedTries = 400;

        public MissionType? Type;
        /// <summary>1 à 8 ; 0 : celle de la campagne.</summary>
        public int Threat;
        public TestSetting Setting;
        public TimeOfDay? Time;
        public MissionCondition? Condition;
        public bool Cannon, Rings, Lookout, Glider, Ashrak, Infiltrator, Priest, Sniper;

        /// <summary>Choix en attente du prochain départ (null : aucun).</summary>
        public static TestMission Next;

        public bool NeedsThreat => Cannon || Glider || Infiltrator || Sniper;

        /// <summary>Départ de l'équipe : retourne le plan changé, et oublie les choix. Une mission particulière garde son plan, et les choix.</summary>
        public static MissionPlan Apply(CampaignState state, CampaignSettings settings, IGateDestination destination, IReadOnlyList<int> squad,
            MissionPlan plan)
        {
            if (Next == null || plan == null || settings == null || !IsOrdinary(state, settings, destination, plan))
            {
                return plan;
            }
            TestMission test = Next;
            Next = null;
            return test.Change(state, settings, destination, squad, plan);
        }

        /// <summary>Adresse sans rôle dans la campagne : la mission peut y être changée sans rien casser.</summary>
        public static bool IsOrdinary(CampaignState state, CampaignSettings settings, IGateDestination destination, MissionPlan plan)
        {
            if (state == null || destination == null || plan == null || plan.IsInsideBase || plan.IsInsideShip || plan.infested
                || (plan.siteGuards != null && plan.siteGuards.Length > 0) || plan.captiveSoldierId != 0)
            {
                return false;
            }
            StoryChapterData chapter = CampaignStory.GetCurrent(state, settings.StoryRules);
            string designation = destination.Designation;
            return !(destination is GateDestination fixedDestination && fixedDestination.IsStoryMission)
                && !(chapter != null && chapter.IsMission && chapter.Destination.Designation == designation)
                && !CampaignDistress.IsDistress(state, designation) && !CampaignOperations.IsTarget(state, designation)
                && !CampaignTrails.IsTarget(state, designation) && CampaignCaptivity.Find(state, designation) == null;
        }

        private MissionPlan Change(CampaignState state, CampaignSettings settings, IGateDestination destination, IReadOnlyList<int> squad, MissionPlan old)
        {
            MissionPlan plan = old.Clone();
            int seed = old.seed != 0 ? old.seed : MissionPlanner.NewSeed(null);
            if (Threat > 0)
            {
                plan.threatLevel = EnemyForceRules.ClampLevel(Threat);
            }
            if (NeedsThreat)
            {
                plan.threatLevel = Math.Max(plan.threatLevel, FullOptionsThreat);
            }
            if (Priest)
            {
                plan.threatLevel = Math.Max(plan.threatLevel, PriestThreat);
            }
            MissionPlan fresh = MissionPlanner.CreatePlanFromDescription(GetDescription(destination.Description), false, seed, Type ?? old.type);
            if (Glider)
            {
                seed = FindGliderSeed(settings, fresh.type, plan.threatLevel, seed);
            }
            plan.testMap = false;
            plan.seed = seed;
            plan.type = fresh.type;
            plan.environmentId = fresh.environmentId;
            plan.terrain = fresh.terrain;
            plan.liquid = fresh.liquid;
            plan.misty = fresh.misty;
            plan.infested = fresh.infested;
            plan.swarm = fresh.infested ? 1 : 0;
            plan.timeOfDay = plan.IsInsideShip ? TimeOfDay.Day : Time ?? fresh.timeOfDay;

            // Les tirages habituels, refaits pour ce plan ; une option demandée est tirée à 100 % (elle reste absente si elle est impossible ici).
            plan.condition = MissionConditionRules.Draw(plan, settings.ConditionChance);
            if (Condition.HasValue && (Condition.Value == MissionCondition.None || MissionConditionRules.IsPossible(plan, Condition.Value)))
            {
                plan.condition = Condition.Value;
            }
            plan.cannons = CannonRules.Draw(plan, Cannon ? 100 : settings.CannonChance);
            plan.rings = RingPadRules.Draw(plan, Rings ? 100 : settings.RingChance);
            plan.upperFloors = 100; // étape 146 : toutes les maisons possibles, pour les essayer
            plan.lookout = LookoutRules.Draw(plan, Lookout ? 100 : settings.LookoutChance);
            plan.infiltrators = InfiltrationRules.Draw(plan, Infiltrator ? 100 : settings.InfiltratorChance);
            plan.priest = PriestRules.Draw(plan, Priest ? 100 : settings.PriestChance);
            plan.sniper = SniperRules.Draw(plan, Sniper ? 100 : settings.SniperChance);
            plan.inhabitants = InhabitantRules.IsPossible(plan) ? InhabitantRules.DefaultCount : 0; // étape 149
            plan.site = SiteKind.None; // étape 143 : le lieu demandé, sinon le tirage habituel
            plan.site = !SiteVarietyRules.IsPossible(plan) ? SiteKind.None : GetSite() != SiteKind.None ? GetSite() : SiteVarietyRules.Draw(plan, settings.NewSiteChance);
            plan.ashrak = CampaignAshrak.CanCome(plan) && (Ashrak || old.ashrak);
            plan.ashrakTargetId = plan.ashrak ? CampaignAshrak.ChooseTarget(state, squad) : 0;
            return plan;
        }

        /// <summary>Le planeur est tiré d'après la graine de la carte : on en cherche une où il vient.</summary>
        private static int FindGliderSeed(CampaignSettings settings, MissionType type, int threat, int seed)
        {
            GliderSettings glider = settings.EnemyForces != null ? settings.EnemyForces.Glider : null;
            for (int i = 0; glider != null && i < SeedTries; i++)
            {
                int candidate = unchecked(seed + i) & int.MaxValue;
                if (candidate != 0 && GliderRules.GetPassCount(glider, type, threat, candidate) > 0)
                {
                    return candidate;
                }
            }
            return seed;
        }

        /// <summary>Description lue par EnvironmentResolver, comme celle d'une adresse.</summary>
        private string GetDescription(string address)
        {
            switch (Setting)
            {
                case TestSetting.Forest: return "Forêt tempérée.";
                case TestSetting.Desert: return "Désert de sable.";
                case TestSetting.Snow: return "Toundra glacée.";
                case TestSetting.Volcano: return "Plateau volcanique.";
                case TestSetting.Ship: return CampaignShips.Description;
                case TestSetting.Replicators: return "Forêt tempérée. Réplicateurs.";
                default: return address;
            }
        }

        private SiteKind GetSite()
        {
            switch (Setting)
            {
                case TestSetting.Mine: return SiteKind.NaquadahMine;
                case TestSetting.Pyramid: return SiteKind.Pyramid;
                case TestSetting.Fortress: return SiteKind.Fortress;
                case TestSetting.Village: return SiteKind.Village;
                default: return SiteKind.None;
            }
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static string GetSettingName(TestSetting setting)
        {
            switch (setting)
            {
                case TestSetting.Forest: return "forêt";
                case TestSetting.Desert: return "désert";
                case TestSetting.Snow: return "neige";
                case TestSetting.Volcano: return "volcan";
                case TestSetting.Ship: return "vaisseau goa'uld";
                case TestSetting.Replicators: return "Réplicateurs";
                case TestSetting.Mine: return "mine de naquadah";
                case TestSetting.Pyramid: return "pyramide";
                case TestSetting.Fortress: return "forteresse";
                case TestSetting.Village: return "village";
                default: return "celui de l'adresse";
            }
        }

        public static string GetTimeName(TimeOfDay? time)
        {
            switch (time)
            {
                case TimeOfDay.Day: return "jour";
                case TimeOfDay.Dawn: return "aube";
                case TimeOfDay.Dusk: return "crépuscule";
                case TimeOfDay.Night: return "nuit";
                default: return "au hasard";
            }
        }

        /// <summary>« évacuation, menace 5, désert, canon » ; vide sans aucun choix.</summary>
        public string Format()
        {
            var parts = new List<string>();
            if (Type.HasValue) parts.Add(MissionTypeRules.GetName(Type.Value).ToLowerInvariant());
            if (Threat > 0) parts.Add($"menace {Threat}");
            if (Setting != TestSetting.Address) parts.Add(GetSettingName(Setting));
            if (Time.HasValue) parts.Add(GetTimeName(Time));
            if (Condition.HasValue) parts.Add(Condition.Value == MissionCondition.None ? "aucune condition" : MissionConditionRules.GetName(Condition.Value).ToLowerInvariant());
            if (Cannon) parts.Add("canon");
            if (Rings) parts.Add("anneaux");
            if (Lookout) parts.Add("guetteur");
            if (Glider) parts.Add("planeur");
            if (Ashrak) parts.Add("Ashrak");
            if (Infiltrator) parts.Add("infiltré");
            if (Priest) parts.Add("prêtre");
            if (Sniper) parts.Add("tireur d'élite");
            return string.Join(", ", parts);
        }
    }
}
