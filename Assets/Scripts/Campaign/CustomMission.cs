using System;
using DoorToHeaven.AI;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;

namespace DoorToHeaven.Campaign
{
    /// <summary>Décor choisi pour une mission sur mesure.</summary>
    public enum MissionSetting { Address, Forest, Desert, Snow, Volcano, Ship, Replicators, Mine, Pyramid, Fortress, Village }

    /// <summary>
    /// Mission sur mesure (étape 155) : ce qu'on veut y trouver, et le plan de mission qui en découle. Sert à la simulation du menu principal
    /// et à la fenêtre d'essais de la base. Un choix laissé vide (null, 0) est tiré comme dans une campagne.
    /// </summary>
    public class CustomMission
    {
        /// <summary>Niveau de menace qui permet le canon, l'infiltré, le planeur et le tireur d'élite.</summary>
        private const int FullOptionsThreat = 3;
        private const int PriestThreat = PriestRules.MinLevel;
        private const int SeedTries = 400;

        public MissionType? Type;
        /// <summary>1 à 8 ; 0 : celle du plan de départ.</summary>
        public int Threat;
        public MissionSetting Setting;
        public TimeOfDay? Time;
        public MissionCondition? Condition;
        public bool Cannon, Rings, Lookout, Glider, Ashrak, Infiltrator, Priest, Sniper;

        private bool NeedsThreat => Cannon || Glider || Infiltrator || Sniper;

        /// <summary>
        /// Plan de cette mission. old : plan de départ, dont le reste est gardé (options et difficulté de la campagne). address : description
        /// lue par EnvironmentResolver quand aucun décor n'est choisi. Une option demandée est sûre de venir, sauf si elle est impossible ici.
        /// </summary>
        public MissionPlan CreatePlan(CampaignSettings settings, string address, MissionPlan old, int seed)
        {
            MissionPlan plan = old.Clone();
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
            MissionPlan fresh = MissionPlanner.CreatePlanFromDescription(GetDescription(address), false, seed, Type ?? old.type);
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
            plan.timeOfDay = plan.IsInsideShip || plan.IsInsideBase ? fresh.timeOfDay : Time ?? fresh.timeOfDay;

            // Les tirages habituels, refaits pour ce plan ; une option demandée est tirée à 100 %.
            plan.condition = MissionConditionRules.Draw(plan, settings.ConditionChance);
            if (Condition.HasValue && (Condition.Value == MissionCondition.None || MissionConditionRules.IsPossible(plan, Condition.Value)))
            {
                plan.condition = Condition.Value;
            }
            plan.cannons = CannonRules.Draw(plan, Cannon ? 100 : settings.CannonChance);
            plan.rings = RingPadRules.Draw(plan, Rings ? 100 : settings.RingChance);
            plan.lookout = LookoutRules.Draw(plan, Lookout ? 100 : settings.LookoutChance);
            plan.infiltrators = InfiltrationRules.Draw(plan, Infiltrator ? 100 : settings.InfiltratorChance);
            plan.priest = PriestRules.Draw(plan, Priest ? 100 : settings.PriestChance);
            plan.sniper = SniperRules.Draw(plan, Sniper ? 100 : settings.SniperChance);
            plan.inhabitants = InhabitantRules.IsPossible(plan) ? settings.Inhabitants : 0; // étape 149
            plan.site = SiteKind.None; // étape 143 : le lieu demandé, sinon le tirage habituel
            plan.site = !SiteVarietyRules.IsPossible(plan) ? SiteKind.None : GetSite() != SiteKind.None ? GetSite() : SiteVarietyRules.Draw(plan, settings.NewSiteChance);
            plan.ashrak = CampaignAshrak.CanCome(plan) && (Ashrak || old.ashrak);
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
                case MissionSetting.Forest: return "Forêt tempérée.";
                case MissionSetting.Desert: return "Désert de sable.";
                case MissionSetting.Snow: return "Toundra glacée.";
                case MissionSetting.Volcano: return "Plateau volcanique.";
                case MissionSetting.Ship: return CampaignShips.Description;
                case MissionSetting.Replicators: return "Forêt tempérée. Réplicateurs.";
                default: return address;
            }
        }

        private SiteKind GetSite()
        {
            switch (Setting)
            {
                case MissionSetting.Mine: return SiteKind.NaquadahMine;
                case MissionSetting.Pyramid: return SiteKind.Pyramid;
                case MissionSetting.Fortress: return SiteKind.Fortress;
                case MissionSetting.Village: return SiteKind.Village;
                default: return SiteKind.None;
            }
        }

        public static string GetSettingName(MissionSetting setting)
        {
            switch (setting)
            {
                case MissionSetting.Forest: return "forêt";
                case MissionSetting.Desert: return "désert";
                case MissionSetting.Snow: return "neige";
                case MissionSetting.Volcano: return "volcan";
                case MissionSetting.Ship: return "vaisseau goa'uld";
                case MissionSetting.Replicators: return "Réplicateurs";
                case MissionSetting.Mine: return "mine de naquadah";
                case MissionSetting.Pyramid: return "pyramide";
                case MissionSetting.Fortress: return "forteresse";
                case MissionSetting.Village: return "village";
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
    }
}
