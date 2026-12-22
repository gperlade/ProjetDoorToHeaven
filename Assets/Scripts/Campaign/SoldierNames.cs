using System;
using System.Collections.Generic;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Nom et origine d'un soldat, tirés au hasard : nationalité pour un Terrien, dieu servi autrefois pour un Jaffa.</summary>
    public readonly struct SoldierIdentity
    {
        public string Name { get; }
        /// <summary>Pays d'un Terrien (vide pour un Jaffa).</summary>
        public string Nationality { get; }
        /// <summary>Dieu qu'un Jaffa servait avant de rejoindre les forces de la Terre (vide pour un Terrien).</summary>
        public string FormerGod { get; }

        public SoldierIdentity(string name, string nationality, string formerGod = "")
        {
            Name = name;
            Nationality = nationality ?? string.Empty;
            FormerGod = formerGod ?? string.Empty;
        }
    }

    /// <summary>
    /// Noms et nationalités des soldats (étape 30) : une nationalité tirée au hasard, puis un prénom et un nom de ce pays.
    /// Un Jaffa reçoit un seul nom, de forme jaffa, et pas de nationalité : à la place, le dieu qu'il servait
    /// avant de rejoindre les forces de la Terre (validé le 2026-12-22).
    /// Tous les noms sont inventés ou courants : aucun nom de personnage de la série.
    /// </summary>
    public static class SoldierNames
    {
        private sealed class Country
        {
            public readonly string Name;
            public readonly string[] FirstNames;
            public readonly string[] LastNames;

            public Country(string name, string[] firstNames, string[] lastNames)
            {
                Name = name;
                FirstNames = firstNames;
                LastNames = lastNames;
            }
        }

        private static readonly Country[] Countries =
        {
            new Country("France",
                new[] { "Lucas", "Inès", "Hugo", "Camille", "Léa", "Mathis", "Manon", "Théo", "Jules", "Margaux" },
                new[] { "Moreau", "Dubois", "Laurent", "Girard", "Fontaine", "Leclerc", "Vidal", "Mercier", "Garnier", "Rousseau" }),
            new Country("États-Unis",
                new[] { "Ethan", "Olivia", "Mason", "Ava", "Logan", "Grace", "Tyler", "Madison", "Caleb", "Brooke" },
                new[] { "Brennan", "Parker", "Hughes", "Turner", "Collins", "Morgan", "Bennett", "Foster", "Walsh", "Russell" }),
            new Country("Japon",
                new[] { "Yuki", "Kenji", "Aiko", "Hana", "Haruto", "Ren", "Sakura", "Takumi", "Mio", "Daichi" },
                new[] { "Tanaka", "Nakamura", "Sato", "Suzuki", "Kobayashi", "Watanabe", "Ito", "Yamamoto", "Mori", "Fujita" }),
            new Country("Nigeria",
                new[] { "Amara", "Chidi", "Ngozi", "Emeka", "Kemi", "Tunde", "Ifeoma", "Obinna", "Zainab", "Femi" },
                new[] { "Okafor", "Achebe", "Adeyemi", "Okonkwo", "Balogun", "Eze", "Nwosu", "Abiodun", "Okeke", "Bello" }),
            new Country("Italie",
                new[] { "Sofia", "Marco", "Chiara", "Luca", "Giulia", "Matteo", "Francesca", "Alessandro", "Elena", "Davide" },
                new[] { "Rossi", "Romano", "Bianchi", "Ricci", "Marino", "Greco", "Bruno", "Gallo", "Conti", "Costa" }),
            new Country("Brésil",
                new[] { "Rafael", "Ana", "Pedro", "Beatriz", "Gabriel", "Larissa", "Thiago", "Camila", "Bruno", "Mariana" },
                new[] { "Silva", "Santos", "Oliveira", "Souza", "Mendes", "Duarte", "Pereira", "Almeida", "Barbosa", "Rocha" }),
            new Country("Allemagne",
                new[] { "Felix", "Lena", "Hannah", "Leon", "Mia", "Finn", "Clara", "Moritz", "Anna", "Niklas" },
                new[] { "Fischer", "Bauer", "Schneider", "Wagner", "Becker", "Hoffmann", "Krüger", "Schulz", "Weber", "Richter" }),
            new Country("Inde",
                new[] { "Priya", "Arjun", "Ananya", "Rohan", "Kavya", "Vikram", "Isha", "Aditya", "Meera", "Karan" },
                new[] { "Kaur", "Sharma", "Patel", "Iyer", "Reddy", "Singh", "Nair", "Gupta", "Mehta", "Rao" }),
            new Country("Mexique",
                new[] { "Mateo", "Diego", "Valeria", "Santiago", "Ximena", "Emiliano", "Lucía", "Sebastián", "Renata", "Carlos" },
                new[] { "Ortega", "Castillo", "Morales", "Hernández", "García", "Ramírez", "Cruz", "Flores", "Vargas", "Reyes" }),
            new Country("Suède",
                new[] { "Sven", "Astrid", "Erik", "Elsa", "Oskar", "Freja", "Nils", "Saga", "Axel", "Linnea" },
                new[] { "Lindqvist", "Andersson", "Nyberg", "Karlsson", "Eriksson", "Berg", "Holm", "Lund", "Sandberg", "Ekström" }),
            new Country("Turquie",
                new[] { "Aylin", "Emre", "Elif", "Can", "Zeynep", "Burak", "Defne", "Kerem", "Ece", "Mert" },
                new[] { "Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Aydın", "Arslan", "Doğan", "Kurt", "Öztürk" }),
            new Country("Ghana",
                new[] { "Kofi", "Ama", "Kwame", "Akosua", "Yaw", "Efua", "Kojo", "Abena", "Kwesi", "Adjoa" },
                new[] { "Asante", "Mensah", "Boateng", "Owusu", "Appiah", "Darko", "Agyeman", "Ofori", "Addo", "Quaye" }),
            new Country("Égypte",
                new[] { "Omar", "Leila", "Karim", "Nour", "Youssef", "Salma", "Tarek", "Mariam", "Hassan", "Dina" },
                new[] { "Mansour", "Farouk", "Saleh", "Nasser", "Fahmy", "Khalil", "Hamdy", "Sabry", "Rashed", "Zaki" })
        };

        /// <summary>Noms jaffa inventés pour le jeu (un seul nom).</summary>
        private static readonly string[] JaffaNames =
        {
            "Kel'dan", "Tor'vak", "Ash'ren", "Mor'tek", "Dal'run", "Ven'shar", "Hal'ket", "Sor'nak",
            "Jen'tar", "Bel'ruk", "Rho'kan", "Tal'vor", "Ush'kar", "Zen'tor", "Nar'esh", "Kor'val"
        };

        /// <summary>
        /// Dieux que servaient les Jaffa avant de rejoindre la Terre : divinités de la mythologie égyptienne
        /// qui ne sont pas, à notre connaissance, des personnages de la série. Liste à compléter ou modifier librement.
        /// </summary>
        private static readonly string[] JaffaGods =
        {
            "Sobek", "Montu", "Khnum", "Wadjet", "Nekhbet", "Sopdu", "Anhur", "Wepwawet", "Mafdet", "Hapi"
        };

        /// <summary>Nombre de dieux possibles pour un Jaffa.</summary>
        public static int GodCount => JaffaGods.Length;

        /// <summary>Dieu servi autrefois, au hasard (Jaffa des sauvegardes qui n'en ont pas).</summary>
        public static string RandomGod(Random random)
        {
            return JaffaGods[random.Next(JaffaGods.Length)];
        }

        /// <summary>Nombre de nationalités terriennes possibles.</summary>
        public static int CountryCount => Countries.Length;

        /// <summary>
        /// Nom et nationalité au hasard, avec un nom absent de taken (peut être null).
        /// Si tous les noms d'un pays sont pris, un autre pays est essayé ; en dernier recours, un numéro est ajouté.
        /// </summary>
        public static SoldierIdentity Generate(Random random, ICollection<string> taken, SoldierOrigin origin = SoldierOrigin.Earth)
        {
            if (origin == SoldierOrigin.Jaffa)
            {
                return new SoldierIdentity(PickFree(random, JaffaNames, null, taken), string.Empty, RandomGod(random));
            }

            int start = random.Next(Countries.Length);
            for (int i = 0; i < Countries.Length; i++)
            {
                Country country = Countries[(start + i) % Countries.Length];
                string name = PickFree(random, country.FirstNames, country.LastNames, taken);
                if (name != null)
                {
                    return new SoldierIdentity(name, country.Name);
                }
            }
            Country fallback = Countries[start];
            return new SoldierIdentity(fallback.FirstNames[0] + " " + fallback.LastNames[0] + " " + random.Next(2, 100), fallback.Name);
        }

        /// <summary>Nationalité terrienne au hasard (anciens soldats qui n'en ont pas).</summary>
        public static string RandomCountry(Random random)
        {
            return Countries[random.Next(Countries.Length)].Name;
        }

        /// <summary>Plus long nom terrien possible (prénom + espace + nom), pour vérifier la limite de longueur.</summary>
        public static int LongestEarthName()
        {
            int longest = 0;
            foreach (Country country in Countries)
            {
                int first = 0;
                int last = 0;
                foreach (string name in country.FirstNames)
                {
                    first = Math.Max(first, name.Length);
                }
                foreach (string name in country.LastNames)
                {
                    last = Math.Max(last, name.Length);
                }
                longest = Math.Max(longest, first + 1 + last);
            }
            return longest;
        }

        /// <summary>Un nom libre (prénom + nom, ou nom seul si lastNames est null) : essais au hasard puis recherche complète ; null si tout est pris.</summary>
        private static string PickFree(Random random, string[] firstNames, string[] lastNames, ICollection<string> taken)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                string name = Combine(firstNames[random.Next(firstNames.Length)], lastNames != null ? lastNames[random.Next(lastNames.Length)] : null);
                if (taken == null || !taken.Contains(name))
                {
                    return name;
                }
            }
            foreach (string first in firstNames)
            {
                if (lastNames == null)
                {
                    if (!taken.Contains(first))
                    {
                        return first;
                    }
                    continue;
                }
                foreach (string last in lastNames)
                {
                    string name = Combine(first, last);
                    if (!taken.Contains(name))
                    {
                        return name;
                    }
                }
            }
            return lastNames == null ? firstNames[random.Next(firstNames.Length)] + " " + random.Next(2, 100) : null;
        }

        private static string Combine(string first, string last)
        {
            return last != null ? first + " " + last : first;
        }
    }
}
