using System;
using System.Collections.Generic;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Conseils avant le départ (étape 169), logique pure et testable : ce qui manque à l'équipe pour cette mission-là. Un conseil n'est donné que
    /// s'il peut être suivi tout de suite : le soldat est libre, ou l'objet est en stock ou à vendre. Rien n'est obligatoire, on peut partir sans.
    /// </summary>
    public static class SquadAdvice
    {
        public const string ZatId = "Weapon_Zat";
        public const string StunGrenadeId = "Grenade_Stun";
        public const string MedkitId = "Device_Medkit";
        public const string DisruptorId = "Weapon_KullDisruptor";
        public const string AntidoteId = "Gear_NishtaAntidote";
        public const string HealerClassId = "Class_Scientifique";
        public const string ReaderClassId = "Class_Archeologue";
        /// <summary>Clés des types d'ennemis que la sonde peut avoir vus.</summary>
        public const string KullKey = "kull";
        public const string PriestKey = "pretre";

        /// <summary>
        /// Conseils du plus utile au moins utile. enemies : les ennemis vus par la sonde (null : aucune sonde). waiting : un soldat reposé attend alors
        /// qu'une place est vide.
        /// </summary>
        public static List<string> Collect(CampaignState state, MissionType type, ArmoryRules armory, bool waiting = false, IReadOnlyList<string> enemies = null)
        {
            var advice = new List<string>(4);
            if (state == null)
            {
                return advice;
            }
            List<SoldierRecord> squad = GetSoldiers(state);
            if (squad.Count == 0)
            {
                return advice; // l'équipe n'est pas encore choisie
            }
            if (waiting)
            {
                advice.Add("il reste une place, et un soldat disponible");
            }
            if (type == MissionType.Capture && !IsCarried(squad, ZatId, StunGrenadeId) && CanGet(state, armory, ZatId, StunGrenadeId))
            {
                advice.Add("pour prendre le chef vivant, un zat'nik'tel ou une grenade étourdissante");
            }
            if (type == MissionType.Study && !HasClass(squad, ReaderClassId) && IsClassFree(state, ReaderClassId))
            {
                advice.Add("un Archéologue déchiffre les dalles deux fois plus vite");
            }
            if (Contains(enemies, KullKey) && !IsCarried(squad, DisruptorId) && CanGet(state, armory, DisruptorId))
            {
                advice.Add("la sonde a vu un super-soldat : le Perturbateur est fait pour lui");
            }
            if (Contains(enemies, PriestKey) && !HasClass(squad, "Class_Jaffa") && !IsCarried(squad, AntidoteId) && CanGet(state, armory, AntidoteId))
            {
                advice.Add("la sonde a vu un prêtre : l'antidote protège du Nish'ta");
            }
            if (!HasClass(squad, HealerClassId) && !IsCarried(squad, MedkitId) && (IsClassFree(state, HealerClassId) || CanGet(state, armory, MedkitId)))
            {
                advice.Add("personne ne peut soigner : un Scientifique ou une trousse de secours");
            }
            return advice;
        }

        /// <summary>« Conseil : … » ou « Conseils : … ; … », limité aux premiers ; vide quand tout va bien.</summary>
        public static string Format(IReadOnlyList<string> advice, int max = 2)
        {
            int count = advice != null ? Math.Min(max, advice.Count) : 0;
            if (count == 0)
            {
                return string.Empty;
            }
            var parts = new string[count];
            for (int i = 0; i < count; i++)
            {
                parts[i] = advice[i];
            }
            return (count > 1 ? "Conseils : " : "Conseil : ") + string.Join(" ; ", parts) + ".";
        }

        private static List<SoldierRecord> GetSoldiers(CampaignState state)
        {
            var squad = new List<SoldierRecord>();
            foreach (int id in CampaignArmory.GetSquad(state))
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier != null)
                {
                    squad.Add(soldier);
                }
            }
            return squad;
        }

        private static bool HasClass(List<SoldierRecord> squad, string classId) => squad.Exists(soldier => soldier.classId == classId);

        /// <summary>Un soldat de cette classe pourrait partir, et n'est pas dans l'équipe.</summary>
        private static bool IsClassFree(CampaignState state, string classId)
        {
            return state.soldiers.Exists(soldier => soldier.classId == classId && soldier.IsAvailable && CampaignArmory.FindSlot(state, soldier.id) < 0);
        }

        private static bool IsCarried(List<SoldierRecord> squad, params string[] ids)
        {
            return squad.Exists(soldier => Array.IndexOf(ids, soldier.weaponId) >= 0 || Array.IndexOf(ids, soldier.sidearmId) >= 0
                || Array.IndexOf(ids, soldier.itemId) >= 0);
        }

        private static bool CanGet(CampaignState state, ArmoryRules armory, params string[] ids)
        {
            foreach (string id in ids)
            {
                if (CampaignArmory.GetStock(state, id) > 0 || (armory?.Find(id) is ArmoryOffer offer && offer.ForSale))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Contains(IReadOnlyList<string> enemies, string key)
        {
            if (enemies != null)
            {
                foreach (string enemy in enemies)
                {
                    if (enemy == key)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
