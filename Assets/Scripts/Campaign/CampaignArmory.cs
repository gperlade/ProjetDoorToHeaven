using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Combat;

namespace DoorToHeaven.Campaign
{
    /// <summary>Emplacement d'équipement d'un soldat.</summary>
    public enum EquipmentSlot
    {
        Weapon = 0,
        Armor = 1,
        Item = 2,
        /// <summary>Seconde arme (étape 82) : une arme de la catégorie « Arme de poing », pour toutes les classes.</summary>
        Sidearm = 3,
        /// <summary>Pièce montée sur l'arme principale (étape 100).</summary>
        Module = 4
    }

    /// <summary>Un objet du catalogue de l'armurerie, sans Unity (ArmoryCatalog.CreateOffers).</summary>
    public sealed class ArmoryOffer
    {
        public string Id { get; }
        public EquipmentSlot Slot { get; }
        public string DisplayName { get; }
        /// <summary>Prix d'achat (0 : pas en vente).</summary>
        public long Price { get; }
        public int StartingStock { get; }
        /// <summary>Catégorie (armes seulement).</summary>
        public WeaponCategory Category { get; }
        /// <summary>Caractéristiques en une ligne (« 3–5 dégâts, portée 20 »).</summary>
        public string Stats { get; }
        /// <summary>
        /// Valeur pour comparer deux armes de la même catégorie, ou deux armures (étape 92) : la plus grande est la meilleure.
        /// 0 : ne se compare pas (objets, armes particulières comme le zat).
        /// </summary>
        public int Power { get; }

        public bool ForSale => Price > 0;

        public ArmoryOffer(string id, EquipmentSlot slot, string displayName, long price, int startingStock, WeaponCategory category, string stats,
            int power = 0)
        {
            Id = id;
            Slot = slot;
            DisplayName = displayName;
            Price = Math.Max(0, price);
            StartingStock = Math.Max(0, startingStock);
            Category = category;
            Stats = stats ?? string.Empty;
            Power = Math.Max(0, power);
        }
    }

    /// <summary>Exemplaires d'un objet rangés à l'armurerie (non portés), tels qu'ils sont sauvegardés.</summary>
    [Serializable]
    public sealed class ArmoryStock
    {
        public string itemId;
        public int count;
    }

    /// <summary>Règles de l'armurerie (CampaignSettings.ArmoryRules) : catalogue, équipement des classes, taille de l'équipe.</summary>
    public sealed class ArmoryRules
    {
        private readonly Dictionary<string, ArmoryOffer> offersById = new Dictionary<string, ArmoryOffer>();

        public IReadOnlyList<ArmoryOffer> Offers { get; }
        /// <summary>Catégories d'armes autorisées pour une classe (identifiant de classe).</summary>
        public Func<string, IReadOnlyList<WeaponCategory>> AllowedCategories { get; }
        /// <summary>Arme de la classe, donnée aux soldats qui n'en ont pas (soldats de départ, recrues).</summary>
        public Func<string, string> DefaultWeapon { get; }
        /// <summary>Seconde arme de la classe, donnée aux soldats qui n'en ont pas (vide : la classe n'en a pas, le joueur peut en choisir une).</summary>
        public Func<string, string> DefaultSidearm { get; }
        /// <summary>Armure de la classe, donnée aux soldats de départ (vide : aucune).</summary>
        public Func<string, string> DefaultArmor { get; }
        /// <summary>Objet donné aux soldats de départ (la grenade).</summary>
        public string StartingItem { get; }
        /// <summary>Nombre maximum de soldats dans l'équipe.</summary>
        public int SquadSize { get; }

        public ArmoryRules(IReadOnlyList<ArmoryOffer> offers, Func<string, IReadOnlyList<WeaponCategory>> allowedCategories,
            Func<string, string> defaultWeapon, Func<string, string> defaultArmor, string startingItem, int squadSize,
            Func<string, string> defaultSidearm = null)
        {
            Offers = offers ?? Array.Empty<ArmoryOffer>();
            foreach (ArmoryOffer offer in Offers)
            {
                offersById[offer.Id] = offer;
            }
            AllowedCategories = allowedCategories ?? (classId => Array.Empty<WeaponCategory>());
            DefaultWeapon = defaultWeapon ?? (classId => string.Empty);
            DefaultArmor = defaultArmor ?? (classId => string.Empty);
            DefaultSidearm = defaultSidearm ?? (classId => string.Empty);
            StartingItem = startingItem ?? string.Empty;
            SquadSize = Math.Max(1, squadSize);
        }

        public ArmoryOffer Find(string id)
        {
            return !string.IsNullOrEmpty(id) && offersById.TryGetValue(id, out ArmoryOffer offer) ? offer : null;
        }

        /// <summary>Vrai si cet objet va dans cet emplacement, classe du soldat non comprise : toute arme de poing peut servir de seconde arme.</summary>
        public static bool Fits(EquipmentSlot slot, ArmoryOffer offer)
        {
            return offer != null && (slot == EquipmentSlot.Sidearm
                ? offer.Slot == EquipmentSlot.Weapon && offer.Category == WeaponCategory.Sidearm
                : offer.Slot == slot);
        }

        /// <summary>Vrai si l'emplacement peut rester vide : jamais l'arme, ni l'arme de poing si la classe en a une.</summary>
        public bool CanBeEmpty(EquipmentSlot slot, string classId)
        {
            return slot != EquipmentSlot.Weapon && (slot != EquipmentSlot.Sidearm || string.IsNullOrEmpty(DefaultSidearm(classId)));
        }

        /// <summary>Vrai si la classe accepte cette arme (sa catégorie est dans la liste de la classe).</summary>
        public bool IsWeaponAllowed(string classId, ArmoryOffer weapon)
        {
            if (weapon == null || weapon.Slot != EquipmentSlot.Weapon)
            {
                return false;
            }
            IReadOnlyList<WeaponCategory> allowed = AllowedCategories(classId);
            for (int i = 0; i < allowed.Count; i++)
            {
                if (allowed[i] == weapon.Category)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>Résultat de la vérification d'un changement d'équipement.</summary>
    public enum EquipCheck
    {
        Ok = 0,
        SoldierUnavailable = 1,
        NoArmory = 2,
        UnknownItem = 3,
        AlreadyEquipped = 4,
        CategoryNotAllowed = 5,
        NotInStock = 6,
        WeaponRequired = 7
    }

    /// <summary>Résultat de la vérification d'un achat.</summary>
    public enum BuyCheck
    {
        Ok = 0,
        NoArmory = 1,
        UnknownItem = 2,
        NotForSale = 3,
        NotEnoughBudget = 4
    }

    /// <summary>
    /// Armurerie et préparation de l'équipe (étape 31, validé le 2026-12-22), sans Unity (testées automatiquement) :
    /// stock limité acheté avec le budget, équipement porté par chaque soldat (arme d'une catégorie autorisée par sa classe,
    /// arme de poing, armure, objet) et gardé d'une mission à l'autre, emplacements de l'équipe (1 à SquadSize soldats).
    /// Changer d'équipement ou acheter demande une armurerie active.
    /// </summary>
    public static class CampaignArmory
    {
        // ------------------------------------------------------------------
        // Mise en place (nouvelle partie, anciennes sauvegardes, recrues)
        // ------------------------------------------------------------------

        /// <summary>
        /// Prépare l'armurerie : au premier appel, stock de départ du catalogue et équipement de la classe offert aux soldats
        /// vivants (arme, armure, objet de départ). Ensuite, un soldat vivant sans arme (recrue arrivée) reçoit celle de sa classe ;
        /// de même pour l'arme de poing (étape 82), y compris dans une ancienne partie.
        /// </summary>
        public static void EnsureArmory(CampaignState state, ArmoryRules rules)
        {
            if (state == null)
            {
                return;
            }
            state.armory ??= new List<ArmoryStock>();
            state.squadSlots ??= new List<int>();
            if (rules == null)
            {
                return;
            }

            if (!state.armoryInitialized)
            {
                foreach (ArmoryOffer offer in rules.Offers)
                {
                    if (offer.StartingStock > 0)
                    {
                        AddStock(state, offer.Id, offer.StartingStock);
                    }
                }
                foreach (SoldierRecord soldier in state.soldiers)
                {
                    if (soldier.IsInService && string.IsNullOrEmpty(soldier.weaponId))
                    {
                        soldier.armorId = rules.DefaultArmor(soldier.classId) ?? string.Empty;
                        soldier.itemId = rules.StartingItem;
                    }
                }
                state.armoryInitialized = true;
            }

            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (soldier.IsInService && string.IsNullOrEmpty(soldier.weaponId))
                {
                    soldier.weaponId = rules.DefaultWeapon(soldier.classId) ?? string.Empty;
                }
                if (soldier.IsInService && string.IsNullOrEmpty(soldier.sidearmId))
                {
                    soldier.sidearmId = rules.DefaultSidearm(soldier.classId) ?? string.Empty;
                }
            }
        }

        // ------------------------------------------------------------------
        // Stock
        // ------------------------------------------------------------------

        public static int GetStock(CampaignState state, string itemId)
        {
            ArmoryStock entry = FindStock(state, itemId);
            return entry != null ? entry.count : 0;
        }

        public static void AddStock(CampaignState state, string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId) || count == 0)
            {
                return;
            }
            state.armory ??= new List<ArmoryStock>();
            ArmoryStock entry = FindStock(state, itemId);
            if (entry == null)
            {
                entry = new ArmoryStock { itemId = itemId };
                state.armory.Add(entry);
            }
            entry.count = Math.Max(0, entry.count + count);
        }

        private static ArmoryStock FindStock(CampaignState state, string itemId)
        {
            if (state?.armory == null || string.IsNullOrEmpty(itemId))
            {
                return null;
            }
            foreach (ArmoryStock entry in state.armory)
            {
                if (entry.itemId == itemId)
                {
                    return entry;
                }
            }
            return null;
        }

        // ------------------------------------------------------------------
        // Équipement
        // ------------------------------------------------------------------

        /// <summary>Objet porté dans un emplacement (vide : rien).</summary>
        public static string GetEquipped(SoldierRecord soldier, EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Weapon: return soldier.weaponId ?? string.Empty;
                case EquipmentSlot.Armor: return soldier.armorId ?? string.Empty;
                case EquipmentSlot.Sidearm: return soldier.sidearmId ?? string.Empty;
                case EquipmentSlot.Module: return soldier.moduleId ?? string.Empty;
                default: return soldier.itemId ?? string.Empty;
            }
        }

        private static void SetEquipped(SoldierRecord soldier, EquipmentSlot slot, string itemId)
        {
            switch (slot)
            {
                case EquipmentSlot.Weapon: soldier.weaponId = itemId; break;
                case EquipmentSlot.Armor: soldier.armorId = itemId; break;
                case EquipmentSlot.Sidearm: soldier.sidearmId = itemId; break;
                case EquipmentSlot.Module: soldier.moduleId = itemId; break;
                default: soldier.itemId = itemId; break;
            }
        }

        /// <summary>Peut-on équiper ce soldat de cet objet (itemId vide : retirer l'objet de l'emplacement) ?</summary>
        public static EquipCheck CheckEquip(CampaignState state, int soldierId, EquipmentSlot slot, string itemId, ArmoryRules rules, bool armoryActive)
        {
            SoldierRecord soldier = state?.FindSoldier(soldierId);
            if (soldier == null || !soldier.IsInService || soldier.status == SoldierStatus.Away || rules == null)
            {
                return EquipCheck.SoldierUnavailable;
            }
            if (!armoryActive)
            {
                return EquipCheck.NoArmory;
            }
            string current = GetEquipped(soldier, slot);
            if (string.IsNullOrEmpty(itemId))
            {
                if (!rules.CanBeEmpty(slot, soldier.classId))
                {
                    return EquipCheck.WeaponRequired;
                }
                return string.IsNullOrEmpty(current) ? EquipCheck.AlreadyEquipped : EquipCheck.Ok;
            }
            ArmoryOffer offer = rules.Find(itemId);
            if (!ArmoryRules.Fits(slot, offer))
            {
                return EquipCheck.UnknownItem;
            }
            if (current == itemId)
            {
                return EquipCheck.AlreadyEquipped;
            }
            if (slot == EquipmentSlot.Weapon && !rules.IsWeaponAllowed(soldier.classId, offer))
            {
                return EquipCheck.CategoryNotAllowed;
            }
            return GetStock(state, itemId) > 0 ? EquipCheck.Ok : EquipCheck.NotInStock;
        }

        /// <summary>Équipe le soldat : l'ancien objet retourne en stock, le nouveau en sort.</summary>
        public static EquipCheck TryEquip(CampaignState state, int soldierId, EquipmentSlot slot, string itemId, ArmoryRules rules, bool armoryActive)
        {
            EquipCheck check = CheckEquip(state, soldierId, slot, itemId, rules, armoryActive);
            if (check != EquipCheck.Ok)
            {
                return check;
            }
            SoldierRecord soldier = state.FindSoldier(soldierId);
            AddStock(state, GetEquipped(soldier, slot), 1);
            if (!string.IsNullOrEmpty(itemId))
            {
                AddStock(state, itemId, -1);
            }
            SetEquipped(soldier, slot, itemId ?? string.Empty);
            return EquipCheck.Ok;
        }

        /// <summary>Deux soldats échangent ce qu'ils portent dans un emplacement (étape 92), sans passer par le stock.</summary>
        internal static void Exchange(SoldierRecord first, SoldierRecord second, EquipmentSlot slot)
        {
            string item = GetEquipped(first, slot);
            SetEquipped(first, slot, GetEquipped(second, slot));
            SetEquipped(second, slot, item);
        }

        /// <summary>
        /// Vrai si un article a sa place dans la liste de choix : en vente, en stock ou déjà porté (étape 47 : ce que l'atelier
        /// ne sait pas encore fabriquer n'est pas montré).
        /// </summary>
        public static bool IsListed(CampaignState state, ArmoryOffer offer, string equippedId)
        {
            return offer != null && (offer.ForSale || offer.Id == equippedId || GetStock(state, offer.Id) > 0);
        }

        /// <summary>Soldat renvoyé : son équipement retourne à l'armurerie.</summary>
        public static void ReturnEquipment(CampaignState state, SoldierRecord soldier)
        {
            if (state == null || soldier == null)
            {
                return;
            }
            AddStock(state, soldier.weaponId, 1);
            AddStock(state, soldier.sidearmId, 1);
            AddStock(state, soldier.armorId, 1);
            AddStock(state, soldier.itemId, 1);
            AddStock(state, soldier.moduleId, 1);
            ClearEquipment(soldier);
        }

        /// <summary>Soldat mort : son équipement est perdu.</summary>
        public static void ClearEquipment(SoldierRecord soldier)
        {
            soldier.weaponId = string.Empty;
            soldier.sidearmId = string.Empty;
            soldier.armorId = string.Empty;
            soldier.itemId = string.Empty;
            soldier.moduleId = string.Empty;
        }

        // ------------------------------------------------------------------
        // Achats
        // ------------------------------------------------------------------

        public static BuyCheck CheckBuy(CampaignState state, string itemId, ArmoryRules rules, bool armoryActive)
        {
            if (!armoryActive)
            {
                return BuyCheck.NoArmory;
            }
            ArmoryOffer offer = rules?.Find(itemId);
            if (offer == null)
            {
                return BuyCheck.UnknownItem;
            }
            if (!offer.ForSale)
            {
                return BuyCheck.NotForSale;
            }
            return state.budget >= offer.Price ? BuyCheck.Ok : BuyCheck.NotEnoughBudget;
        }

        /// <summary>Achète un exemplaire : le prix est retiré du budget, l'objet entre en stock.</summary>
        public static BuyCheck TryBuy(CampaignState state, string itemId, ArmoryRules rules, bool armoryActive)
        {
            BuyCheck check = CheckBuy(state, itemId, rules, armoryActive);
            if (check != BuyCheck.Ok)
            {
                return check;
            }
            state.budget -= rules.Find(itemId).Price;
            AddStock(state, itemId, 1);
            return BuyCheck.Ok;
        }

        // ------------------------------------------------------------------
        // Équipe (emplacements)
        // ------------------------------------------------------------------

        /// <summary>
        /// Prépare les emplacements de l'équipe (squadSize cases, 0 = vide) : la première fois, les premiers soldats disponibles ;
        /// ensuite, un soldat qui n'est plus disponible (mort, blessé, renvoyé) libère sa place.
        /// </summary>
        public static void EnsureSquad(CampaignState state, int squadSize)
        {
            if (state == null)
            {
                return;
            }
            state.squadSlots ??= new List<int>();
            squadSize = Math.Max(1, squadSize);
            while (state.squadSlots.Count < squadSize)
            {
                state.squadSlots.Add(0);
            }
            if (state.squadSlots.Count > squadSize)
            {
                state.squadSlots.RemoveRange(squadSize, state.squadSlots.Count - squadSize);
            }
            if (!state.squadInitialized)
            {
                List<int> first = CampaignRules.ChooseMissionSquad(state, squadSize);
                for (int i = 0; i < squadSize; i++)
                {
                    state.squadSlots[i] = i < first.Count ? first[i] : 0;
                }
                state.squadInitialized = true;
            }
            for (int i = 0; i < state.squadSlots.Count; i++)
            {
                SoldierRecord soldier = state.squadSlots[i] != 0 ? state.FindSoldier(state.squadSlots[i]) : null;
                if (soldier == null || !soldier.IsAvailable)
                {
                    state.squadSlots[i] = 0;
                }
            }
        }

        /// <summary>Emplacement d'un soldat dans l'équipe (−1 s'il n'en fait pas partie).</summary>
        public static int FindSlot(CampaignState state, int soldierId)
        {
            return state?.squadSlots != null && soldierId != 0 ? state.squadSlots.IndexOf(soldierId) : -1;
        }

        /// <summary>Met un soldat disponible dans un emplacement (il quitte son ancien emplacement s'il en avait un).</summary>
        public static bool AssignToSlot(CampaignState state, int slot, int soldierId)
        {
            SoldierRecord soldier = state?.FindSoldier(soldierId);
            if (soldier == null || !soldier.IsAvailable || state.squadSlots == null || slot < 0 || slot >= state.squadSlots.Count)
            {
                return false;
            }
            int previous = FindSlot(state, soldierId);
            if (previous >= 0)
            {
                state.squadSlots[previous] = 0;
            }
            state.squadSlots[slot] = soldierId;
            return true;
        }

        public static void ClearSlot(CampaignState state, int slot)
        {
            if (state?.squadSlots != null && slot >= 0 && slot < state.squadSlots.Count)
            {
                state.squadSlots[slot] = 0;
            }
        }

        /// <summary>Soldats de l'équipe, dans l'ordre des emplacements (sans les emplacements vides).</summary>
        public static List<int> GetSquad(CampaignState state)
        {
            var squad = new List<int>();
            GetSquad(state, squad);
            return squad;
        }

        /// <summary>Même chose, dans une liste réutilisée (vidée d'abord).</summary>
        public static void GetSquad(CampaignState state, List<int> result)
        {
            result.Clear();
            if (state?.squadSlots == null)
            {
                return;
            }
            foreach (int id in state.squadSlots)
            {
                if (id != 0)
                {
                    result.Add(id);
                }
            }
        }

        /// <summary>Vrai si au moins un soldat peut partir en mission.</summary>
        public static bool HasAvailableSoldier(CampaignState state)
        {
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (soldier.IsAvailable)
                {
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>Nom d'un objet (son identifiant s'il n'est pas au catalogue).</summary>
        public static string GetItemName(ArmoryRules rules, string itemId)
        {
            ArmoryOffer offer = rules?.Find(itemId);
            return offer != null ? offer.DisplayName : itemId;
        }

        /// <summary>Équipement en une ligne : « Fusil d'assaut · Gilet tactique · Grenade » (« sans armure », « sans objet »).
        /// L'arme de poing n'est citée que si ce n'est pas celle de la classe : « Fusil d'assaut + Zat'nik'tel · … », et la pièce d'arme
        /// (étape 100) à la fin, s'il y en a une.</summary>
        public static string FormatEquipment(SoldierRecord soldier, ArmoryRules rules)
        {
            string weapon = string.IsNullOrEmpty(soldier.weaponId) ? "sans arme" : GetItemName(rules, soldier.weaponId);
            if (!string.IsNullOrEmpty(soldier.sidearmId) && (rules == null || soldier.sidearmId != rules.DefaultSidearm(soldier.classId)))
            {
                weapon += " + " + GetItemName(rules, soldier.sidearmId);
            }
            string armor = string.IsNullOrEmpty(soldier.armorId) ? "sans armure" : GetItemName(rules, soldier.armorId);
            string item = string.IsNullOrEmpty(soldier.itemId) ? "sans objet" : GetItemName(rules, soldier.itemId);
            string module = string.IsNullOrEmpty(soldier.moduleId) ? string.Empty : " · " + GetItemName(rules, soldier.moduleId);
            return $"{weapon} · {armor} · {item}{module}";
        }

        /// <summary>Nom d'un emplacement : « Arme », « Seconde arme », « Armure », « Objet ».</summary>
        public static string GetSlotName(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Weapon: return "Arme";
                case EquipmentSlot.Armor: return "Armure";
                case EquipmentSlot.Sidearm: return "Seconde arme";
                case EquipmentSlot.Module: return "Pièce d'arme";
                default: return "Objet";
            }
        }

        /// <summary>Ligne d'un emplacement : « Arme : Fusil d'assaut (3–5 dégâts, portée 20) », « Armure : aucune ».</summary>
        public static string FormatSlotLine(SoldierRecord soldier, EquipmentSlot slot, ArmoryRules rules)
        {
            string itemId = GetEquipped(soldier, slot);
            if (string.IsNullOrEmpty(itemId))
            {
                return $"{GetSlotName(slot)} : {(slot == EquipmentSlot.Item ? "aucun" : "aucune")}";
            }
            ArmoryOffer offer = rules?.Find(itemId);
            return offer != null && offer.Stats.Length > 0
                ? $"{GetSlotName(slot)} : {offer.DisplayName} ({offer.Stats})"
                : $"{GetSlotName(slot)} : {GetItemName(rules, itemId)}";
        }

        /// <summary>Ligne d'un objet à choisir, sur deux lignes : « Fusil standard — 25 000 $ — en stock : 2 », puis « 2–4 dégâts, portée 20 ».</summary>
        public static string FormatOffer(CampaignState state, ArmoryOffer offer)
        {
            string price = offer.ForSale ? CampaignRules.FormatBudget(offer.Price) : "pas en vente";
            string stats = offer.Stats.Length > 0 ? "\n" + offer.Stats : string.Empty;
            return $"{offer.DisplayName} — {price} — en stock : {GetStock(state, offer.Id)}{stats}";
        }

        /// <summary>« Armes autorisées : Fusil d'assaut, Fusil, Arme de poing », ou « toutes, sauf Lance Jaffa » si c'est plus court (étape 132).</summary>
        public static string FormatAllowedCategories(ArmoryRules rules, string classId)
        {
            IReadOnlyList<WeaponCategory> allowed = rules.AllowedCategories(classId);
            if (allowed.Count == 0)
            {
                return "Armes autorisées : aucune";
            }
            var forbidden = new List<WeaponCategory>((WeaponCategory[])Enum.GetValues(typeof(WeaponCategory)));
            for (int i = 0; i < allowed.Count; i++)
            {
                forbidden.Remove(allowed[i]);
            }
            if (forbidden.Count == 0)
            {
                return "Armes autorisées : toutes";
            }
            bool isShorter = forbidden.Count < allowed.Count;
            var builder = new StringBuilder(isShorter ? "Armes autorisées : toutes, sauf " : "Armes autorisées : ");
            IReadOnlyList<WeaponCategory> listed = isShorter ? forbidden : allowed;
            for (int i = 0; i < listed.Count; i++)
            {
                builder.Append(i > 0 ? ", " : string.Empty).Append(WeaponCategories.GetName(listed[i]));
            }
            return builder.ToString();
        }

        public static string FormatCheck(EquipCheck check)
        {
            switch (check)
            {
                case EquipCheck.Ok: return string.Empty;
                case EquipCheck.SoldierUnavailable: return "Soldat indisponible.";
                case EquipCheck.NoArmory: return "Armurerie absente ou désactivée : l'équipement ne peut pas être changé.";
                case EquipCheck.UnknownItem: return "Objet inconnu.";
                case EquipCheck.AlreadyEquipped: return "Déjà équipé.";
                case EquipCheck.CategoryNotAllowed: return "Catégorie d'arme non autorisée pour cette classe.";
                case EquipCheck.NotInStock: return "Plus en stock : achetez-en un exemplaire.";
                case EquipCheck.WeaponRequired: return "Un soldat garde toujours une arme.";
                default: return check.ToString();
            }
        }

        public static string FormatCheck(BuyCheck check)
        {
            switch (check)
            {
                case BuyCheck.Ok: return string.Empty;
                case BuyCheck.NoArmory: return "Armurerie absente ou désactivée : rien ne peut être acheté.";
                case BuyCheck.UnknownItem: return "Objet inconnu.";
                case BuyCheck.NotForSale: return "Pas en vente.";
                case BuyCheck.NotEnoughBudget: return "Budget insuffisant.";
                default: return check.ToString();
            }
        }
    }
}
