using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;

namespace DoorToHeaven.Campaign.Testing
{
    /// <summary>
    /// OUTIL DE TEST (étape 117, à retirer avec le dossier Testing à la fin du développement) : ce que le Game Director veut voir dans la
    /// prochaine mission ordinaire. Les choix ne sont pas sauvegardés et ne servent qu'une fois ; la mission partie, elle, est sauvegardée
    /// comme une autre. Les missions particulières (histoire, appel à l'aide, vaisseau, piste…) ne sont jamais changées.
    /// </summary>
    public sealed class TestMission : CustomMission
    {
        /// <summary>Choix en attente du prochain départ (null : aucun).</summary>
        public static TestMission Next;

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
            MissionPlan plan = CreatePlan(settings, destination.Description, old, old.seed != 0 ? old.seed : MissionPlanner.NewSeed(null));
            plan.upperFloors = 100; // étape 146 : toutes les maisons possibles, pour les essayer
            plan.ashrakTargetId = plan.ashrak ? CampaignAshrak.ChooseTarget(state, squad) : 0;
            return plan;
        }

        /// <summary>« évacuation, menace 5, désert, canon » ; vide sans aucun choix.</summary>
        public string Format()
        {
            var parts = new List<string>();
            if (Type.HasValue) parts.Add(MissionTypeRules.GetName(Type.Value).ToLowerInvariant());
            if (Threat > 0) parts.Add($"menace {Threat}");
            if (Setting != MissionSetting.Address) parts.Add(GetSettingName(Setting));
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
