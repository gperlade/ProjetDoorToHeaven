using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Ce que vend le comptoir (étape 58). L'ordre est sauvegardé : ne jamais renuméroter.</summary>
    public enum TradeOfferType
    {
        Naquadah = 0,
        Trinium = 1,
        /// <summary>Arme, armure ou objet que la Terre ne vend pas (itemId).</summary>
        Equipment = 2,
        /// <summary>Combattant expérimenté qui rejoint la base (recruit, rank).</summary>
        Soldier = 3,
        /// <summary>Adresse d'un nouveau monde.</summary>
        Address = 4
    }

    /// <summary>Une offre du mois, telle qu'elle est sauvegardée. Elle ne s'achète qu'une fois.</summary>
    [Serializable]
    public sealed class TradeOffer
    {
        public TradeOfferType type;
        public string itemId = string.Empty;
        public int quantity = 1;
        public long price;
        public RecruitCandidate recruit = new RecruitCandidate();
        public int rank;
        public bool sold;
    }

    /// <summary>Comptoir d'échange (étape 58), sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class TradeState
    {
        /// <summary>Vrai quand la base connaît le comptoir.</summary>
        public bool open;

        /// <summary>Mois des offres (année × 12 + mois) : elles changent le 1er du mois suivant.</summary>
        public int month;

        /// <summary>Marchandise demandée ce mois-ci, mieux payée.</summary>
        public string demand = string.Empty;

        public List<TradeOffer> offers = new List<TradeOffer>();
    }

    /// <summary>Réglages du comptoir, créés par CampaignSettings.StoryRules.</summary>
    public sealed class TradeRules
    {
        /// <summary>Jour où la base apprend l'existence du comptoir.</summary>
        public int OpeningDay = 20;
        /// <summary>Prix payé à la base pour une unité.</summary>
        public long NaquadahPrice = 4000;
        public long TriniumPrice = 2500;
        /// <summary>Part de la valeur d'un équipement payée à la base, en %.</summary>
        public int ResalePercent = 25;
        /// <summary>Prix en plus pour la marchandise demandée, en %.</summary>
        public int DemandBonusPercent = 50;
        /// <summary>Nombre d'offres par mois.</summary>
        public int OfferCount = 4;
        public int NaquadahLot = 8;
        public int TriniumLot = 12;
        /// <summary>Prix d'un lot de matériaux acheté, par rapport au prix de vente, en %.</summary>
        public int MaterialMarkupPercent = 200;
        /// <summary>Prix d'un équipement acheté, par rapport à sa valeur, en %.</summary>
        public int EquipmentMarkupPercent = 150;
        /// <summary>Le comptoir ne propose pas d'équipement d'une valeur plus haute.</summary>
        public long MaxEquipmentValue = 65000;
        public long SoldierPrice = 40000;
        /// <summary>Prix en plus par promotion déjà gagnée.</summary>
        public long SoldierRankPrice = 20000;
        public long AddressPrice = 40000;

        /// <summary>Équipements possibles (identifiants du catalogue) : ce que la Terre ne vend pas.</summary>
        public IReadOnlyList<string> Equipment = Array.Empty<string>();
        /// <summary>Armes récupérées sur les ennemis : elles peuvent être demandées par les marchands.</summary>
        public IReadOnlyList<string> RecoveredWeapons = Array.Empty<string>();
        /// <summary>Valeur d'un équipement, en dollars.</summary>
        public Func<string, long> EquipmentValue = _ => 0;
        public ArmoryRules Armory;
        public RecruitmentRules Recruitment;
        public DiscoveryRules Discovery;
        /// <summary>Grade des volontaires dans cette partie : le combattant du comptoir en a un de plus.</summary>
        public Func<CampaignState, int> VolunteerRank;
        /// <summary>Grade le plus haut d'un combattant du comptoir.</summary>
        public int MaxSoldierRank = 3;
    }

    /// <summary>Résultat de la vérification d'un achat au comptoir.</summary>
    public enum TradeCheck
    {
        Ok,
        Closed,
        AlreadySold,
        NotEnoughBudget,
        NoFreeBed
    }

    /// <summary>
    /// Comptoir d'échange (étape 58), logique pure et testable. Comme le marché noir de XCOM 2 : les surplus deviennent de l'argent, une
    /// marchandise différente est mieux payée chaque mois, et quelques offres changent le 1er du mois.
    /// </summary>
    public static class CampaignTrade
    {
        /// <summary>Identifiants des matériaux dans la demande du mois et dans un panier (les équipements ont celui du catalogue).</summary>
        public const string NaquadahId = "naquadah";
        public const string TriniumId = "trinium";

        /// <summary>Hasard par défaut (les tests passent le leur).</summary>
        private static readonly Random SharedRandom = new Random();

        /// <summary>Vrai si l'on peut y commercer (faux avant sa découverte, et pendant un blocus ennemi, étape 67).</summary>
        public static bool IsOpen(CampaignState state) => state?.trade != null && state.trade.open && !CampaignOperations.GetEffects(state).blocksTrade;

        /// <summary>Le temps passe : le comptoir se fait connaître, puis ses offres changent chaque mois.</summary>
        public static void Progress(CampaignState state, StoryRules story, Random random = null)
        {
            TradeRules rules = story?.Trade;
            if (state == null || rules == null || !state.storyInitialized || state.IsCampaignOver || state.day < rules.OpeningDay)
            {
                return;
            }
            state.trade ??= new TradeState();
            if (!state.trade.open)
            {
                state.trade.open = true;
                state.storyNews ??= new List<StoryNews>();
                state.storyNews.Add(new StoryNews { type = StoryNewsType.Trade });
            }
            else if (state.trade.month == GetMonth(state))
            {
                return;
            }
            Renew(state, rules, random ?? SharedRandom);
        }

        private static int GetMonth(CampaignState state) => state.CurrentDate.Year * 12 + state.CurrentDate.Month;

        /// <summary>Tire la demande et les offres du mois.</summary>
        internal static void Renew(CampaignState state, TradeRules rules, Random random)
        {
            TradeState trade = state.trade;
            trade.month = GetMonth(state);

            var demands = new List<string> { NaquadahId, TriniumId };
            demands.AddRange(rules.RecoveredWeapons);
            demands.Remove(trade.demand); // jamais deux mois de suite la même demande
            trade.demand = demands[random.Next(demands.Count)];

            trade.offers = new List<TradeOffer>();
            var types = new List<TradeOfferType>
            {
                TradeOfferType.Naquadah, TradeOfferType.Trinium, TradeOfferType.Equipment, TradeOfferType.Equipment,
                TradeOfferType.Soldier, TradeOfferType.Address
            };
            // Le comptoir ne vend pas le métal qu'il recherche lui-même.
            types.Remove(trade.demand == NaquadahId ? TradeOfferType.Naquadah : trade.demand == TriniumId ? TradeOfferType.Trinium : TradeOfferType.Equipment);
            while (types.Count > 0 && trade.offers.Count < rules.OfferCount)
            {
                int index = random.Next(types.Count);
                TradeOffer offer = CreateOffer(state, types[index], rules, random);
                types.RemoveAt(index);
                if (offer != null)
                {
                    trade.offers.Add(offer);
                }
            }
            trade.offers.Sort((first, second) => first.type.CompareTo(second.type));
        }

        private static TradeOffer CreateOffer(CampaignState state, TradeOfferType type, TradeRules rules, Random random)
        {
            switch (type)
            {
                case TradeOfferType.Naquadah:
                    return new TradeOffer { type = type, quantity = rules.NaquadahLot, price = rules.NaquadahPrice * rules.NaquadahLot * rules.MaterialMarkupPercent / 100 };
                case TradeOfferType.Trinium:
                    return new TradeOffer { type = type, quantity = rules.TriniumLot, price = rules.TriniumPrice * rules.TriniumLot * rules.MaterialMarkupPercent / 100 };
                case TradeOfferType.Equipment:
                    var possible = new List<string>();
                    foreach (string id in rules.Equipment)
                    {
                        long value = rules.EquipmentValue(id);
                        if (value > 0 && value <= rules.MaxEquipmentValue && !state.trade.offers.Exists(offer => offer.itemId == id))
                        {
                            possible.Add(id);
                        }
                    }
                    if (possible.Count == 0)
                    {
                        return null;
                    }
                    string item = possible[random.Next(possible.Count)];
                    return new TradeOffer { type = type, itemId = item, price = RoundUp(rules.EquipmentValue(item) * rules.EquipmentMarkupPercent / 100, 1000) };
                case TradeOfferType.Soldier:
                    if (rules.Recruitment == null || rules.Recruitment.ClassIds.Count == 0)
                    {
                        return null;
                    }
                    int rank = Math.Min(rules.MaxSoldierRank, 1 + (rules.VolunteerRank != null ? Math.Max(0, rules.VolunteerRank(state)) : 0));
                    return new TradeOffer
                    {
                        type = type, rank = rank, recruit = CampaignRecruitment.DrawCandidate(state, rules.Recruitment, random),
                        price = rules.SoldierPrice + rules.SoldierRankPrice * rank
                    };
                case TradeOfferType.Address:
                    return rules.Discovery == null ? null : new TradeOffer { type = type, price = rules.AddressPrice };
                default:
                    return null;
            }
        }

        private static long RoundUp(long value, long step) => (value + step - 1) / step * step;

        // ------------------------------------------------------------------
        // Vente
        // ------------------------------------------------------------------

        /// <summary>Quantité que la base peut vendre : matériaux, ou équipement rangé à l'armurerie (jamais celui que porte un soldat).</summary>
        public static int GetOwned(CampaignState state, string id)
        {
            return id == NaquadahId ? state.naquadah : id == TriniumId ? state.trinium : CampaignArmory.GetStock(state, id);
        }

        /// <summary>Prix payé à la base pour une unité ce mois-ci (0 : le comptoir n'en veut pas).</summary>
        public static long GetSellPrice(CampaignState state, string id, TradeRules rules)
        {
            long price = id == NaquadahId ? rules.NaquadahPrice : id == TriniumId ? rules.TriniumPrice
                : rules.EquipmentValue(id) * rules.ResalePercent / 100;
            if (IsDemanded(state, id))
            {
                price = price * (100 + rules.DemandBonusPercent) / 100;
            }
            return price / 100 * 100;
        }

        public static bool IsDemanded(CampaignState state, string id) => state?.trade != null && !string.IsNullOrEmpty(id) && state.trade.demand == id;

        /// <summary>Tout ce que la base peut vendre : les matériaux, puis les équipements en stock, dans l'ordre du catalogue.</summary>
        public static List<string> GetSellable(CampaignState state, TradeRules rules)
        {
            var result = new List<string>();
            if (state.naquadah > 0)
            {
                result.Add(NaquadahId);
            }
            if (state.trinium > 0)
            {
                result.Add(TriniumId);
            }
            if (rules.Armory != null)
            {
                foreach (ArmoryOffer item in rules.Armory.Offers)
                {
                    if (CampaignArmory.GetStock(state, item.Id) > 0 && GetSellPrice(state, item.Id, rules) > 0)
                    {
                        result.Add(item.Id);
                    }
                }
            }
            return result;
        }

        /// <summary>Total d'un panier (identifiant → quantité), sans dépasser ce que la base possède.</summary>
        public static long GetTotal(CampaignState state, IReadOnlyDictionary<string, int> basket, TradeRules rules)
        {
            long total = 0;
            foreach (KeyValuePair<string, int> line in basket)
            {
                total += GetSellPrice(state, line.Key, rules) * Math.Clamp(line.Value, 0, GetOwned(state, line.Key));
            }
            return total;
        }

        /// <summary>Vend le panier. Retourne la somme reçue (0 : rien de vendu).</summary>
        public static long Sell(CampaignState state, IReadOnlyDictionary<string, int> basket, TradeRules rules)
        {
            if (!IsOpen(state) || rules == null || basket == null)
            {
                return 0;
            }
            long total = GetTotal(state, basket, rules);
            foreach (KeyValuePair<string, int> line in basket)
            {
                int count = Math.Clamp(line.Value, 0, GetOwned(state, line.Key));
                if (count == 0 || GetSellPrice(state, line.Key, rules) <= 0)
                {
                    continue;
                }
                switch (line.Key)
                {
                    case NaquadahId: CampaignMaterials.Pay(state, count, 0); break;
                    case TriniumId: CampaignMaterials.Pay(state, 0, count); break;
                    default: CampaignArmory.AddStock(state, line.Key, -count); break;
                }
            }
            state.budget += total;
            return total;
        }

        // ------------------------------------------------------------------
        // Achat
        // ------------------------------------------------------------------

        /// <summary>Peut-on acheter cette offre ? beds : lits des casernes actives (pour un combattant).</summary>
        public static TradeCheck CheckBuy(CampaignState state, TradeOffer offer, int beds)
        {
            if (!IsOpen(state) || offer == null || !state.trade.offers.Contains(offer))
            {
                return TradeCheck.Closed;
            }
            if (offer.sold)
            {
                return TradeCheck.AlreadySold;
            }
            if (state.budget < offer.price)
            {
                return TradeCheck.NotEnoughBudget;
            }
            if (offer.type == TradeOfferType.Soldier && CampaignRecruitment.GetOccupiedBeds(state) >= beds)
            {
                return TradeCheck.NoFreeBed;
            }
            return TradeCheck.Ok;
        }

        /// <summary>
        /// Achète une offre : elle est payée et livrée tout de suite, sauf le combattant, qui arrive avec le délai d'une recrue.
        /// Une adresse achetée est ajoutée à found (peut être null).
        /// </summary>
        public static TradeCheck TryBuy(CampaignState state, TradeOffer offer, TradeRules rules, int beds, List<DiscoveredAddress> found = null, Random random = null)
        {
            TradeCheck check = CheckBuy(state, offer, beds);
            if (check != TradeCheck.Ok)
            {
                return check;
            }
            state.budget -= offer.price;
            offer.sold = true;
            switch (offer.type)
            {
                case TradeOfferType.Naquadah: state.naquadah += offer.quantity; break;
                case TradeOfferType.Trinium: state.trinium += offer.quantity; break;
                case TradeOfferType.Equipment: CampaignArmory.AddStock(state, offer.itemId, offer.quantity); break;
                case TradeOfferType.Soldier: CampaignRecruitment.Hire(state, offer.recruit, rules.Recruitment, offer.rank); break;
                case TradeOfferType.Address:
                    DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, rules.Discovery, random ?? SharedRandom);
                    state.discoveredAddresses.Add(address);
                    found?.Add(address);
                    break;
            }
            return TradeCheck.Ok;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static string GetName(string id, TradeRules rules)
        {
            return id == NaquadahId ? "Naquadah" : id == TriniumId ? "Trinium" : CampaignArmory.GetItemName(rules.Armory, id);
        }

        /// <summary>« Demande du mois : naquadah, payé 50 % plus cher. ».</summary>
        public static string FormatDemand(CampaignState state, TradeRules rules)
        {
            return IsOpen(state) && !string.IsNullOrEmpty(state.trade.demand)
                ? $"Demande du mois : {GetName(state.trade.demand, rules)} (+{rules.DemandBonusPercent} %)" : string.Empty;
        }

        /// <summary>« Naquadah — 12 en stock », puis le prix de l'unité et la quantité choisie.</summary>
        public static string FormatSellLine(CampaignState state, string id, int chosen, TradeRules rules)
        {
            string price = CampaignRules.FormatBudget(GetSellPrice(state, id, rules)) + " l'unité";
            if (IsDemanded(state, id))
            {
                price = $"<color=#8CFF8C>{price} — demandé ce mois-ci</color>";
            }
            string amount = chosen > 0 ? $"  <color=#E0B45A><b>vendre {chosen}</b></color>" : string.Empty;
            return $"<b>{GetName(id, rules)}</b> — {GetOwned(state, id)} en stock{amount}\n{price}";
        }

        /// <summary>Nom et détail d'une offre sur deux lignes, prix à la fin.</summary>
        public static string FormatOffer(TradeOffer offer, TradeRules rules, Func<string, string> className)
        {
            string text;
            switch (offer.type)
            {
                case TradeOfferType.Naquadah: text = $"<b>{offer.quantity} naquadah</b>\nPour l'atelier et la recherche"; break;
                case TradeOfferType.Trinium: text = $"<b>{offer.quantity} trinium</b>\nPour l'atelier et la recherche"; break;
                case TradeOfferType.Equipment:
                    ArmoryOffer item = rules.Armory?.Find(offer.itemId);
                    text = $"<b>{GetName(offer.itemId, rules)}</b>\n{(item != null ? item.Stats : string.Empty)}";
                    break;
                case TradeOfferType.Soldier:
                    text = $"<b>{CampaignRecruitment.FormatCandidate(offer.recruit, className)}</b>\n"
                        + (offer.rank > 1 ? $"{offer.rank} promotions déjà gagnées" : "Une promotion déjà gagnée");
                    break;
                default: text = "<b>Adresse d'un nouveau monde</b>\nAjoutée tout de suite à la porte"; break;
            }
            return $"{text}\n{(offer.sold ? "Vendu" : CampaignRules.FormatBudget(offer.price))}";
        }

        /// <summary>Raison d'un refus.</summary>
        public static string FormatCheck(TradeCheck check)
        {
            switch (check)
            {
                case TradeCheck.Closed: return "Le comptoir n'est pas accessible.";
                case TradeCheck.AlreadySold: return "Déjà acheté.";
                case TradeCheck.NotEnoughBudget: return "Budget insuffisant.";
                case TradeCheck.NoFreeBed: return "Aucun lit libre dans les casernes.";
                default: return string.Empty;
            }
        }

        /// <summary>Message après un achat.</summary>
        public static string FormatBought(TradeOffer offer, TradeRules rules, IReadOnlyList<DiscoveredAddress> found)
        {
            switch (offer.type)
            {
                case TradeOfferType.Soldier:
                    return $"{offer.recruit.name} arrive à la base dans {BaseConstruction.FormatDuration(rules.Recruitment.ArrivalHours)}.";
                case TradeOfferType.Address:
                    return CampaignDiscovery.FormatFound(found);
                case TradeOfferType.Equipment:
                    return $"{GetName(offer.itemId, rules)} : rangé à l'armurerie.";
                default:
                    return $"{offer.quantity} {(offer.type == TradeOfferType.Naquadah ? NaquadahId : TriniumId)} reçus.";
            }
        }

        public static string FormatNewsTitle() => "UN COMPTOIR NEUTRE";

        public static string FormatNewsBody()
        {
            return "Un village allié nous a transmis l'adresse d'un monde neutre. Ses marchands traitent avec tous les voyageurs de la porte, "
                + "sauf avec ceux qui servent un Goa'uld.\n\n"
                + "Ils achètent le naquadah, le trinium et les armes prises à l'ennemi. Ils vendent ce que la Terre ne sait pas encore fabriquer.\n\n"
                + "Bouton <b>COMPTOIR</b>, en bas de l'écran. Les offres et la demande changent le 1er de chaque mois.";
        }
    }
}
