using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;

namespace DoorToHeaven.Campaign
{
    /// <summary>Adresse de la porte trouvée par les super-ordinateurs (étape 35), telle qu'elle est sauvegardée.</summary>
    [Serializable]
    public sealed class DiscoveredAddress : IGateDestination
    {
        public string designation = string.Empty;
        public string description = string.Empty;
        /// <summary>6 symboles de destination, de 2 à 39.</summary>
        public int[] address = Array.Empty<int>();
        /// <summary>Jour de campagne de la découverte.</summary>
        public int discoveredDay;

        public string Designation => designation;
        public string Description => description;
        public int[] Address => address;
        /// <summary>Pour l'instant, toutes les adresses découvertes mènent à la carte des réglages de la campagne.</summary>
        public string SceneName => string.Empty;
    }

    /// <summary>Réglages de la découverte des adresses (étape 35), créés par CampaignSettings.DiscoveryRules.</summary>
    public sealed class DiscoveryRules
    {
        /// <summary>Heures de calcul d'un seul super-ordinateur pour trouver une adresse (proposé : 240, soit 10 jours).</summary>
        public int HoursPerAddress { get; }
        /// <summary>Fiche d'une salle (énergie, pour savoir quels super-ordinateurs fonctionnent) ; null : aucun ne fonctionne.</summary>
        public Func<RoomType, RoomData> FindRoom { get; }
        /// <summary>Environnements et détails tirés au hasard pour décrire une nouvelle planète.</summary>
        public IReadOnlyList<string> Environments { get; }
        public IReadOnlyList<string> Details { get; }
        /// <summary>Destinations fixes (fichiers de données) : une adresse découverte ne reprend pas leur désignation ni leur adresse.</summary>
        public IReadOnlyList<IGateDestination> FixedDestinations { get; }
        /// <summary>Classes dont les soldats disponibles accélèrent le calcul (étape 75 ; vide : aucune), effet de chacun en %, et nombre compté au plus.</summary>
        public string[] HelperClassIds = Array.Empty<string>();
        public int HelperBonusPercent = 10;
        public int MaxHelpers = 5;
        /// <summary>Spécialistes civils (étape 108 ; null : aucun effet).</summary>
        public StaffRules Staff;

        public DiscoveryRules(int hoursPerAddress, Func<RoomType, RoomData> findRoom, IReadOnlyList<string> environments = null,
            IReadOnlyList<string> details = null, IReadOnlyList<IGateDestination> fixedDestinations = null)
        {
            HoursPerAddress = Math.Max(1, hoursPerAddress);
            FindRoom = findRoom;
            Environments = environments != null && environments.Count > 0 ? environments : DefaultEnvironments;
            Details = details != null && details.Count > 0 ? details : DefaultDetails;
            FixedDestinations = fixedDestinations ?? Array.Empty<IGateDestination>();
        }

        /// <summary>Environnements proposés (modifiables dans CampaignSettings.asset).</summary>
        public static readonly string[] DefaultEnvironments =
        {
            "Forêt tempérée", "Désert de sable rouge", "Toundra glacée", "Jungle humide", "Plaine herbeuse",
            "Canyon rocheux", "Marais brumeux", "Plateau volcanique", "Littoral battu par les vents", "Savane aride"
        };

        /// <summary>Détails proposés (modifiables dans CampaignSettings.asset).</summary>
        public static readonly string[] DefaultDetails =
        {
            "Ruines d'un temple abandonné près de la porte.", "Relevés d'énergie anormaux.", "Traces d'une présence ennemie récente.",
            "Un village isolé à quelques kilomètres.", "Avant-poste ennemi probable.", "Vestiges d'une civilisation disparue.",
            "Gisement d'un minerai inconnu.", "Un signal radio intermittent.", "Aucune donnée : planète inexplorée.",
            "Traces d'un ancien champ de bataille."
        };
    }

    /// <summary>
    /// Découverte des adresses de la porte (étape 35, validé le 2026-12-23) : logique pure, testable.
    /// Chaque super-ordinateur actif (non désactivé faute d'énergie) ajoute 1 point de calcul par heure à une jauge commune ;
    /// quand elle atteint HoursPerAddress, une nouvelle adresse est créée au hasard (désignation, 6 symboles, description).
    /// Plus de super-ordinateurs = des adresses trouvées plus vite (2 super-ordinateurs : 2 fois plus vite).
    /// Les adresses découvertes restent disponibles. Sans super-ordinateur actif, la jauge ne bouge plus (le calcul n'est pas perdu).
    /// </summary>
    public static class CampaignDiscovery
    {
        private const string DesignationLetters = "ABCDEFGHJKLMNPRSTUVWXZ"; // sans I, O, Q, Y (lisibilité)
        private const int MaxAttempts = 200;

        /// <summary>Hasard par défaut (les tests passent le leur, pour des résultats reproductibles).</summary>
        private static readonly Random SharedRandom = new Random();

        /// <summary>Liste réutilisée (appelée toutes les heures de jeu) pour éviter une allocation à chaque fois.</summary>
        private static readonly List<BaseRoomRecord> SharedDisabledBuffer = new List<BaseRoomRecord>();

        /// <summary>
        /// Une seule fois par partie : une sauvegarde d'avant l'étape 35 reçoit le super-ordinateur de départ (étage 2, à côté du
        /// générateur), si la base n'en a pas et que l'emplacement est libre (roche ou creusé, sans chantier).
        /// </summary>
        public static void EnsureDiscovery(CampaignState state)
        {
            if (state == null || state.discoveryInitialized)
            {
                return;
            }
            state.discoveryInitialized = true;
            state.discoveredAddresses ??= new List<DiscoveredAddress>();
            CampaignRules.EnsureBaseLayout(state);
            BaseFacility facility = state.facility;
            if (facility.rooms.Exists(room => room != null && room.type == RoomType.Supercomputer))
            {
                return;
            }

            const int floor = BaseLayout.StartingSupercomputerFloor;
            const int column = BaseLayout.StartingSupercomputerColumn;
            const int row = BaseLayout.StartingSupercomputerRow;
            BaseSlotKind kind = BaseLayout.GetSlotKind(facility, floor, column, row);
            if (floor >= facility.floorCount || (kind != BaseSlotKind.Rock && kind != BaseSlotKind.Excavated)
                || facility.FindProjectAt(floor, column, row) != null)
            {
                return;
            }
            facility.excavated.RemoveAll(slot => slot != null && slot.Is(floor, column, row));
            facility.rooms.Add(new BaseRoomRecord(RoomType.Supercomputer, floor, column, row));
        }

        /// <summary>Nombre de super-ordinateurs qui fonctionnent (construits et alimentés en énergie).</summary>
        public static int CountActiveComputers(CampaignState state, DiscoveryRules rules, List<BaseRoomRecord> disabledBuffer = null)
        {
            if (state?.facility?.rooms == null || rules?.FindRoom == null)
            {
                return 0;
            }
            disabledBuffer ??= SharedDisabledBuffer;
            BaseRules.GetDisabledRooms(state.facility.rooms, rules.FindRoom, disabledBuffer);
            int count = 0;
            foreach (BaseRoomRecord room in state.facility.rooms)
            {
                if (room != null && room.type == RoomType.Supercomputer && !disabledBuffer.Contains(room))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Nombre de super-ordinateurs construits (actifs ou non).</summary>
        public static int CountComputers(CampaignState state)
        {
            int count = 0;
            if (state?.facility?.rooms == null)
            {
                return count;
            }
            foreach (BaseRoomRecord room in state.facility.rooms)
            {
                if (room != null && room.type == RoomType.Supercomputer)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Fait avancer le calcul de ce nombre d'heures ; les adresses trouvées sont ajoutées à la partie et à found (facultatif).
        /// random : hasard utilisé pour créer les adresses (null : hasard par défaut).
        /// </summary>
        public static void Progress(CampaignState state, int hours, DiscoveryRules rules, List<DiscoveredAddress> found = null, Random random = null)
        {
            if (state == null || rules == null || hours <= 0)
            {
                return;
            }
            int computers = CountActiveComputers(state, rules);
            if (computers <= 0)
            {
                return;
            }
            state.discoveredAddresses ??= new List<DiscoveredAddress>();
            state.discoveryPoints += computers * hours
                + CampaignStaff.GetExtraHours(CampaignStaff.GetHour(state), hours, GetExtraPercent(state, rules)); // étapes 108 et 141
            int hoursPerAddress = GetHoursPerAddress(state, rules);
            while (state.discoveryPoints >= hoursPerAddress)
            {
                state.discoveryPoints -= hoursPerAddress;
                DiscoveredAddress address = CreateAddress(state, rules, random ?? SharedRandom);
                state.discoveredAddresses.Add(address);
                found?.Add(address);
            }
        }

        /// <summary>Aide des soldats de la base aux super-ordinateurs (étape 75), en % de vitesse.</summary>
        public static int GetHelpPercent(CampaignState state, DiscoveryRules rules)
        {
            return rules == null ? 0 : CampaignResearch.CountHelpers(state, rules.MaxHelpers, rules.HelperClassIds) * rules.HelperBonusPercent;
        }

        /// <summary>
        /// Heures de calcul par adresse, réduites par la recherche (étape 46 : +50 % de vitesse, 240 heures deviennent 160) et par les
        /// soldats qui aident (étape 75).
        /// </summary>
        public static int GetHoursPerAddress(CampaignState state, DiscoveryRules rules)
        {
            int speed = 100 + (state?.bonuses != null ? Math.Max(0, state.bonuses.discoverySpeed) : 0) + GetHelpPercent(state, rules)
                + CampaignDirectives.GetValue(state, DirectiveType.Discovery) // étape 98
                - CampaignOperations.GetEffects(state).discoveryLoss; // étape 67
            return Math.Max(1, rules.HoursPerAddress * 100 / Math.Max(10, speed));
        }

        /// <summary>Heures avant la prochaine adresse au rythme actuel (−1 : aucun super-ordinateur actif, le calcul est arrêté).</summary>
        public static int GetRemainingHours(CampaignState state, DiscoveryRules rules)
        {
            int computers = CountActiveComputers(state, rules);
            if (computers <= 0)
            {
                return -1;
            }
            int left = Math.Max(0, GetHoursPerAddress(state, rules) - state.discoveryPoints);
            int speed = computers * 100 + GetExtraPercent(state, rules);
            return Math.Max(1, (left * 100 + speed - 1) / speed);
        }

        /// <summary>Vitesse en plus des super-ordinateurs actifs, en % d'un super-ordinateur : spécialistes (étape 108), générateur voisin (étape 141).</summary>
        private static int GetExtraPercent(CampaignState state, DiscoveryRules rules)
        {
            return CampaignStaff.GetExtraPercent(state, RoomType.Supercomputer, rules.Staff, rules.FindRoom);
        }

        /// <summary>
        /// Nouvelle adresse au hasard : désignation « G4K-731 », 6 symboles différents (de 2 à 39) et description
        /// (environnement + détail). Ni la désignation ni l'adresse ne reprennent une destination déjà connue.
        /// </summary>
        public static DiscoveredAddress CreateAddress(CampaignState state, DiscoveryRules rules, Random random)
        {
            random ??= SharedRandom;
            string designation = string.Empty;
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                string candidate = $"G{random.Next(1, 10)}{DesignationLetters[random.Next(DesignationLetters.Length)]}-{random.Next(100, 1000)}";
                if (!IsKnownDesignation(state, rules, candidate))
                {
                    designation = candidate;
                    break;
                }
            }

            int[] glyphs = Array.Empty<int>();
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                int[] candidate = CreateGlyphs(random);
                glyphs = candidate;
                if (!IsKnownAddress(state, rules, candidate))
                {
                    break;
                }
            }

            string environment = rules.Environments[random.Next(rules.Environments.Count)];
            string detail = rules.Details[random.Next(rules.Details.Count)];
            return new DiscoveredAddress
            {
                designation = designation,
                description = $"{environment}. {detail}",
                address = glyphs,
                discoveredDay = state != null ? state.day : 0
            };
        }

        /// <summary>6 symboles différents, tirés parmi les 38 constellations (le point d'origine n'en fait pas partie).</summary>
        private static int[] CreateGlyphs(Random random)
        {
            var pool = new List<int>(GateGlyphs.Count - 1);
            for (int glyph = 1; glyph <= GateGlyphs.Count; glyph++)
            {
                if (glyph != GateGlyphs.PointOfOrigin)
                {
                    pool.Add(glyph);
                }
            }
            var result = new int[GateGlyphs.AddressLength];
            for (int i = 0; i < result.Length; i++)
            {
                int index = random.Next(pool.Count);
                result[i] = pool[index];
                pool.RemoveAt(index);
            }
            return result;
        }

        private static bool IsKnownDesignation(CampaignState state, DiscoveryRules rules, string designation)
        {
            foreach (IGateDestination destination in rules.FixedDestinations)
            {
                if (destination != null && destination.Designation == designation)
                {
                    return true;
                }
            }
            return (state?.discoveredAddresses != null && state.discoveredAddresses.Exists(known => known.designation == designation))
                || CampaignDistress.IsDistress(state, designation) || CampaignCaptivity.Find(state, designation) != null
                || CampaignOperations.IsTarget(state, designation) || CampaignTrails.IsTarget(state, designation)
                || CampaignShips.IsShip(state, designation) || CampaignAirspace.IsWreck(state, designation) || CampaignTrust.IsTarget(state, designation)
                || CampaignOutpost.IsTarget(state, designation) || CampaignReplicators.IsTarget(state, designation);
        }

        private static bool IsKnownAddress(CampaignState state, DiscoveryRules rules, int[] glyphs)
        {
            foreach (IGateDestination destination in rules.FixedDestinations)
            {
                if (destination != null && SameAddress(destination.Address, glyphs))
                {
                    return true;
                }
            }
            return state?.discoveredAddresses != null && state.discoveredAddresses.Exists(known => SameAddress(known.address, glyphs));
        }

        private static bool SameAddress(int[] first, int[] second)
        {
            if (first == null || second == null || first.Length != second.Length)
            {
                return false;
            }
            for (int i = 0; i < first.Length; i++)
            {
                if (first[i] != second[i])
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Destinations proposées par la fenêtre de la porte : les destinations fixes, puis les adresses découvertes.</summary>
        public static void GetAvailableDestinations(IReadOnlyList<IGateDestination> fixedDestinations, CampaignState state, List<IGateDestination> result)
        {
            result.Clear();
            if (fixedDestinations != null)
            {
                foreach (IGateDestination destination in fixedDestinations)
                {
                    if (destination != null)
                    {
                        result.Add(destination);
                    }
                }
            }
            if (state?.discoveredAddresses != null)
            {
                foreach (DiscoveredAddress address in state.discoveredAddresses)
                {
                    if (address != null)
                    {
                        result.Add(address);
                    }
                }
            }
        }

        /// <summary>
        /// Ligne de la liste des chantiers : « Recherche d'adresse — 4 j 6 h », « Recherche d'adresse (2 super-ordinateurs) — 2 j »,
        /// « Recherche d'adresse : arrêtée (super-ordinateur désactivé) », ou vide sans super-ordinateur construit.
        /// </summary>
        public static string FormatProgressLine(CampaignState state, DiscoveryRules rules)
        {
            int built = CountComputers(state);
            if (built == 0 || rules == null)
            {
                return string.Empty;
            }
            int active = CountActiveComputers(state, rules);
            if (active == 0)
            {
                return built > 1 ? "Recherche d'adresse : arrêtée (super-ordinateurs désactivés)" : "Recherche d'adresse : arrêtée (super-ordinateur désactivé)";
            }
            string computers = active > 1 ? $" ({active} super-ordinateurs)" : string.Empty;
            return $"Recherche d'adresse{computers} — {CampaignMedical.FormatDuration(GetRemainingHours(state, rules))}";
        }

        /// <summary>Ajout à la fiche d'un super-ordinateur : prochaine adresse, super-ordinateurs actifs, adresses trouvées.</summary>
        public static string FormatRoomStatus(CampaignState state, DiscoveryRules rules)
        {
            if (state == null || rules == null)
            {
                return string.Empty;
            }
            int active = CountActiveComputers(state, rules);
            var builder = new StringBuilder();
            builder.Append(active > 0
                ? $"Prochaine adresse : dans {CampaignMedical.FormatDuration(GetRemainingHours(state, rules))}"
                : "Prochaine adresse : calcul arrêté");
            builder.Append($"\nSuper-ordinateurs actifs : {active}");
            int help = GetHelpPercent(state, rules);
            if (active > 0 && help > 0)
            {
                builder.Append($"\nAide des scientifiques : +{help} %"); // étape 75
            }
            int found = state.discoveredAddresses != null ? state.discoveredAddresses.Count : 0;
            builder.Append($"\nAdresses découvertes : {found}");
            return builder.ToString();
        }

        /// <summary>Message de découverte : « Nouvelle adresse : G4K-731 » (ou plusieurs, séparées par des virgules).</summary>
        public static string FormatFound(IReadOnlyList<DiscoveredAddress> found)
        {
            if (found == null || found.Count == 0)
            {
                return string.Empty;
            }
            var builder = new StringBuilder(found.Count > 1 ? "Nouvelles adresses : " : "Nouvelle adresse : ");
            for (int i = 0; i < found.Count; i++)
            {
                builder.Append(i > 0 ? ", " : string.Empty).Append(found[i].designation);
            }
            return builder.ToString();
        }
    }
}
