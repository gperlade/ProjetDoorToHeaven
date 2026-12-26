using System;
using System.Collections.Generic;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Prisonnier d'une mission de sauvetage (étape 40d) : sa classe et son identité, tirées d'après la graine de la mission
    /// (« Recommencer la mission » redonne le même). S'il est sauvé, il rejoint la base : c'est le moyen d'obtenir un Jaffa,
    /// que le recrutement ne propose pas.
    /// </summary>
    public static class CaptivePlanner
    {
        /// <summary>Chance que le prisonnier soit un Jaffa rebelle.</summary>
        public const float JaffaChance = 0.5f;

        /// <summary>
        /// Classe du prisonnier parmi celles du jeu (null si la liste est vide). wantedClassId : classe imposée par une mission
        /// de l'histoire (étape 48) ; vide ou inconnue : tirée au hasard.
        /// </summary>
        public static SoldierClassData ChooseClass(IReadOnlyList<SoldierClassData> classes, int seed, string wantedClassId = "")
        {
            if (!string.IsNullOrEmpty(wantedClassId))
            {
                foreach (SoldierClassData classData in classes ?? Array.Empty<SoldierClassData>())
                {
                    if (classData != null && CampaignSettings.GetClassId(classData) == wantedClassId)
                    {
                        return classData;
                    }
                }
            }
            var random = new MapRandom(unchecked(seed * 37 + 11));
            bool wantsJaffa = random.Chance(JaffaChance);
            var options = new List<SoldierClassData>();
            var others = new List<SoldierClassData>();
            foreach (SoldierClassData classData in classes ?? Array.Empty<SoldierClassData>())
            {
                if (classData != null)
                {
                    (classData.Origin == SoldierOrigin.Jaffa == wantsJaffa ? options : others).Add(classData);
                }
            }
            List<SoldierClassData> list = options.Count > 0 ? options : others;
            return list.Count > 0 ? list[random.Next(0, list.Count)] : null;
        }

        /// <summary>Soldat de la base retenu dans cette mission (étape 63) ; null : un inconnu.</summary>
        public static SoldierRecord FindSoldier(MissionPlan plan, CampaignState state)
        {
            return plan != null && plan.captiveSoldierId > 0 ? state?.FindSoldier(plan.captiveSoldierId) : null;
        }

        /// <summary>Identité d'un soldat de la base retenu par l'ennemi : la sienne.</summary>
        public static CaptiveIdentity CreateIdentity(SoldierRecord soldier)
        {
            return new CaptiveIdentity
            {
                SoldierId = soldier.id,
                Name = string.IsNullOrEmpty(soldier.nickname) ? soldier.name : soldier.nickname,
                ClassId = soldier.classId,
                Nationality = soldier.nationality ?? string.Empty,
                FormerGod = soldier.formerGod ?? string.Empty
            };
        }

        /// <summary>Nom et origine, différents de ceux des soldats de la partie (state peut être null hors campagne).</summary>
        public static CaptiveIdentity CreateIdentity(SoldierClassData classData, int seed, CampaignState state)
        {
            var taken = new List<string>();
            if (state != null)
            {
                foreach (SoldierRecord soldier in state.soldiers)
                {
                    taken.Add(soldier.name);
                }
            }
            SoldierIdentity identity = SoldierNames.Generate(new Random(seed), taken, classData != null ? classData.Origin : SoldierOrigin.Earth);
            return new CaptiveIdentity
            {
                Name = identity.Name,
                ClassId = CampaignSettings.GetClassId(classData),
                Nationality = identity.Nationality,
                FormerGod = identity.FormerGod
            };
        }
    }
}
