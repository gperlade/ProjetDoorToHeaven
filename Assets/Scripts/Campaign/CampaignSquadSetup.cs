using System;
using System.Collections.Generic;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Ce que le bouton d'aide de la préparation peut faire pour l'équipe.</summary>
    public enum SquadHelp
    {
        /// <summary>Rien : l'équipe est pleine et reposée, ou personne d'autre ne peut partir.</summary>
        None = 0,
        /// <summary>Remplir les emplacements libres.</summary>
        Complete = 1,
        /// <summary>Remplacer les soldats fatigués par des soldats reposés.</summary>
        Relieve = 2
    }

    /// <summary>Un changement d'équipe : qui arrive, et qui il remplace (null : l'emplacement était libre).</summary>
    public readonly struct SquadChange
    {
        public SoldierRecord Incoming { get; }
        public SoldierRecord Outgoing { get; }

        public SquadChange(SoldierRecord incoming, SoldierRecord outgoing)
        {
            Incoming = incoming;
            Outgoing = outgoing;
        }
    }

    /// <summary>
    /// Préparation rapide de l'équipe (étape 92), sans Unity (testée automatiquement) : compléter l'équipe avec les meilleurs soldats
    /// reposés, relever les soldats fatigués, et donner à l'équipe le meilleur équipement que la base possède déjà. Rien n'est acheté.
    /// </summary>
    public static class CampaignSquadSetup
    {
        /// <summary>Un grade compte pour 2 ; une classe absente de l'équipe ou un binôme déjà choisi comptent pour 3.</summary>
        private const int RankScore = 2;
        private const int MissingClassScore = 3;
        private const int PartnerScore = 3;

        // ------------------------------------------------------------------
        // Soldats
        // ------------------------------------------------------------------

        /// <summary>Ce que <see cref="Apply"/> ferait maintenant. everyone : même les soldats épuisés (défense de la base).</summary>
        public static SquadHelp GetHelp(CampaignState state, FatigueRules fatigue, bool everyone = false)
        {
            if (state?.squadSlots == null)
            {
                return SquadHelp.None;
            }
            if (state.squadSlots.Contains(0) && FindBest(state, fatigue, everyone ? FatigueLevel.Exhausted : FatigueLevel.Tired) != null)
            {
                return SquadHelp.Complete;
            }
            return FindMostTiredSlot(state, fatigue) >= 0 && FindBest(state, fatigue, FatigueLevel.Rested) != null ? SquadHelp.Relieve : SquadHelp.None;
        }

        /// <summary>Complète l'équipe s'il reste une place, sinon relève les soldats fatigués. Retourne les changements faits.</summary>
        public static List<SquadChange> Apply(CampaignState state, FatigueRules fatigue, bool everyone = false)
        {
            var changes = new List<SquadChange>();
            SquadHelp help = GetHelp(state, fatigue, everyone);
            if (help == SquadHelp.Complete)
            {
                for (int slot = 0; slot < state.squadSlots.Count; slot++)
                {
                    SoldierRecord best = state.squadSlots[slot] == 0
                        ? FindBest(state, fatigue, everyone ? FatigueLevel.Exhausted : FatigueLevel.Tired) : null;
                    if (best != null)
                    {
                        state.squadSlots[slot] = best.id;
                        changes.Add(new SquadChange(best, null));
                    }
                }
            }
            else if (help == SquadHelp.Relieve)
            {
                for (int slot = FindMostTiredSlot(state, fatigue); slot >= 0; slot = FindMostTiredSlot(state, fatigue))
                {
                    SoldierRecord tired = state.FindSoldier(state.squadSlots[slot]);
                    state.squadSlots[slot] = 0; // sa classe et son binôme ne comptent plus
                    SoldierRecord rested = FindBest(state, fatigue, FatigueLevel.Rested);
                    if (rested == null)
                    {
                        state.squadSlots[slot] = tired.id;
                        break;
                    }
                    state.squadSlots[slot] = rested.id;
                    changes.Add(new SquadChange(rested, tired));
                }
            }
            return changes;
        }

        /// <summary>
        /// Meilleur soldat hors de l'équipe : le moins fatigué d'abord, puis le grade, une classe qui manque à l'équipe, un binôme déjà choisi.
        /// </summary>
        private static SoldierRecord FindBest(CampaignState state, FatigueRules fatigue, FatigueLevel maximum)
        {
            SoldierRecord best = null;
            FatigueLevel bestLevel = FatigueLevel.Rested;
            int bestScore = 0;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                FatigueLevel level = CampaignFatigue.GetLevel(soldier, fatigue);
                if (!soldier.IsAvailable || level > maximum || CampaignArmory.FindSlot(state, soldier.id) >= 0)
                {
                    continue;
                }
                int score = GetScore(state, soldier);
                if (best == null || level < bestLevel || (level == bestLevel && score > bestScore))
                {
                    best = soldier;
                    bestLevel = level;
                    bestScore = score;
                }
            }
            return best;
        }

        private static int GetScore(CampaignState state, SoldierRecord soldier)
        {
            bool classMissing = true;
            foreach (int id in state.squadSlots)
            {
                SoldierRecord member = id != 0 ? state.FindSoldier(id) : null;
                classMissing &= member == null || member.classId != soldier.classId;
            }
            SoldierRecord partner = CampaignBonds.FindPartner(state, soldier.id);
            bool partnerChosen = partner != null && CampaignArmory.FindSlot(state, partner.id) >= 0;
            return soldier.rank * RankScore + (classMissing ? MissingClassScore : 0) + (partnerChosen ? PartnerScore : 0);
        }

        /// <summary>Emplacement du soldat le plus fatigué de l'équipe (−1 : tous reposés).</summary>
        private static int FindMostTiredSlot(CampaignState state, FatigueRules fatigue)
        {
            int slot = -1, hours = 0;
            for (int i = 0; i < state.squadSlots.Count; i++)
            {
                SoldierRecord soldier = state.squadSlots[i] != 0 ? state.FindSoldier(state.squadSlots[i]) : null;
                if (CampaignFatigue.GetLevel(soldier, fatigue) != FatigueLevel.Rested && soldier.fatigueHours > hours)
                {
                    slot = i;
                    hours = soldier.fatigueHours;
                }
            }
            return slot;
        }

        /// <summary>« Dans l'équipe : Lou Petit, Ren Sato. » ou « Relève : Lou Petit pour Ren Sato. ».</summary>
        public static string FormatChanges(IReadOnlyList<SquadChange> changes)
        {
            if (changes == null || changes.Count == 0)
            {
                return string.Empty;
            }
            var names = new List<string>();
            foreach (SquadChange change in changes)
            {
                names.Add(change.Outgoing != null ? $"{change.Incoming.ShortName} pour {change.Outgoing.ShortName}" : change.Incoming.ShortName);
            }
            return (changes[0].Outgoing != null ? "Relève : " : "Dans l'équipe : ") + string.Join(", ", names) + ".";
        }

        // ------------------------------------------------------------------
        // Équipement
        // ------------------------------------------------------------------

        /// <summary>Emplacements améliorés, dans cet ordre.</summary>
        private static readonly EquipmentSlot[] ImprovedSlots = { EquipmentSlot.Weapon, EquipmentSlot.Sidearm, EquipmentSlot.Armor, EquipmentSlot.Item, EquipmentSlot.Module };

        /// <summary>Vrai si l'équipe pourrait être mieux équipée avec ce que la base possède.</summary>
        public static bool HasBetterGear(CampaignState state, ArmoryRules rules)
        {
            if (state?.squadSlots == null || rules == null)
            {
                return false;
            }
            foreach (int id in state.squadSlots)
            {
                SoldierRecord soldier = id != 0 ? state.FindSoldier(id) : null;
                foreach (EquipmentSlot slot in ImprovedSlots)
                {
                    if (soldier != null && FindUpgrade(state, soldier, slot, rules, out _) != null)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Équipe au mieux chaque membre de l'équipe : une meilleure arme de la même catégorie, une meilleure armure, une grenade s'il n'a
        /// aucun objet, une pièce d'arme du stock si la sienne n'en a pas (étape 100). Les objets viennent du stock, sinon d'un soldat qui reste à la base : il reçoit l'ancien en échange.
        /// Une arme particulière (zat, perturbateur) n'est jamais remplacée. Retourne le nombre d'objets changés, dont borrowed échangés.
        /// </summary>
        public static int EquipBest(CampaignState state, ArmoryRules rules, bool armoryActive, out int borrowed)
        {
            borrowed = 0;
            if (state?.squadSlots == null || rules == null || !armoryActive)
            {
                return 0;
            }
            int changed = 0;
            foreach (int id in state.squadSlots)
            {
                SoldierRecord soldier = id != 0 ? state.FindSoldier(id) : null;
                if (soldier == null)
                {
                    continue;
                }
                foreach (EquipmentSlot slot in ImprovedSlots)
                {
                    ArmoryOffer upgrade = FindUpgrade(state, soldier, slot, rules, out SoldierRecord owner);
                    if (upgrade == null)
                    {
                        continue;
                    }
                    if (owner != null)
                    {
                        CampaignArmory.Exchange(soldier, owner, slot);
                        borrowed++;
                        changed++;
                    }
                    else if (CampaignArmory.TryEquip(state, soldier.id, slot, upgrade.Id, rules, true) == EquipCheck.Ok)
                    {
                        changed++;
                    }
                }
            }
            return changed;
        }

        /// <summary>Meilleur objet que celui porté (null : aucun). owner : le soldat resté à la base qui le porte (null : il est en stock).</summary>
        private static ArmoryOffer FindUpgrade(CampaignState state, SoldierRecord soldier, EquipmentSlot slot, ArmoryRules rules, out SoldierRecord owner)
        {
            owner = null;
            string currentId = CampaignArmory.GetEquipped(soldier, slot);
            if (slot == EquipmentSlot.Item)
            {
                ArmoryOffer item = string.IsNullOrEmpty(currentId) ? rules.Find(rules.StartingItem) : null;
                return item != null && TryFindSource(state, item, slot, out owner) ? item : null;
            }
            if (slot == EquipmentSlot.Module)
            {
                return string.IsNullOrEmpty(currentId) ? FindSpareModule(state, rules) : null; // étape 100 : rien à comparer, on monte ce qui dort en stock
            }
            ArmoryOffer current = rules.Find(currentId);
            bool isWeapon = slot != EquipmentSlot.Armor;
            if (isWeapon && (current == null || current.Power <= 0))
            {
                return null; // pas d'arme à comparer, ou une arme particulière que le joueur a choisie
            }
            if (!isWeapon && current != null && current.Power <= 0)
            {
                return null; // tenue spéciale (étape 163) : le joueur l'a choisie
            }
            ArmoryOffer best = null;
            int bestPower = current != null ? current.Power : 0;
            foreach (ArmoryOffer offer in rules.Offers)
            {
                if (offer.Power <= bestPower || !ArmoryRules.Fits(slot, offer) || (isWeapon && offer.Category != current.Category)
                    || !TryFindSource(state, offer, slot, out SoldierRecord source))
                {
                    continue;
                }
                best = offer;
                bestPower = offer.Power;
                owner = source;
            }
            return best;
        }

        private static ArmoryOffer FindSpareModule(CampaignState state, ArmoryRules rules)
        {
            foreach (ArmoryOffer offer in rules.Offers)
            {
                if (offer.Slot == EquipmentSlot.Module && CampaignArmory.GetStock(state, offer.Id) > 0)
                {
                    return offer;
                }
            }
            return null;
        }

        /// <summary>Où prendre cet objet : le stock d'abord (owner null), sinon un soldat resté à la base.</summary>
        private static bool TryFindSource(CampaignState state, ArmoryOffer offer, EquipmentSlot slot, out SoldierRecord owner)
        {
            owner = null;
            if (CampaignArmory.GetStock(state, offer.Id) > 0)
            {
                return true;
            }
            foreach (SoldierRecord other in state.soldiers)
            {
                if (other.IsInService && other.status != SoldierStatus.Away && CampaignArmory.FindSlot(state, other.id) < 0
                    && CampaignArmory.GetEquipped(other, slot) == offer.Id)
                {
                    owner = other;
                    return true;
                }
            }
            return false;
        }

        /// <summary>« 5 objets changés, dont 2 échangés avec des soldats qui restent à la base. »</summary>
        public static string FormatGear(int changed, int borrowed)
        {
            string text = $"{changed} {(changed > 1 ? "objets changés" : "objet changé")}";
            return borrowed == 0 ? text + "."
                : $"{text}, dont {borrowed} {(borrowed > 1 ? "échangés" : "échangé")} avec {(borrowed > 1 ? "des soldats qui restent" : "un soldat qui reste")} à la base.";
        }
    }
}
