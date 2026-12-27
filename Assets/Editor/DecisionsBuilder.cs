using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur des décisions (étape 65) : crée les situations (Assets/Data/Decisions) et les ajoute aux réglages.
    /// Un fichier existant est gardé, et une liste déjà remplie n'est pas touchée. Situations inventées pour ce jeu.
    /// </summary>
    internal static class DecisionsBuilder
    {
        private const string LogPrefix = "[DecisionsBuilder] ";
        internal const string Folder = "Assets/Data/Decisions";

        internal static void EnsureDecisions(CampaignSettings settings)
        {
            if (settings.Decisions != null && settings.Decisions.Length > 0)
            {
                return; // liste peut-être modifiée à la main
            }
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/Data", "Decisions");
            }
            var zat = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapons/Weapon_Zat.asset");
            var staff = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapons/Weapon_JaffaStaff.asset");
            var decisions = new List<CampaignDecisionData>
            {
                Create("Decision_Refugees", "Des réfugiés à la porte", 0,
                    "Une soixantaine de villageois ont franchi la porte sans prévenir. Leur monde vient d'être moissonné par un Goa'uld : ils ont tout "
                    + "perdu. Ils demandent l'asile. Le gouvernement, lui, demande où nous comptons les loger.",
                    new DecisionOption
                    {
                        label = "LES ACCUEILLIR", costBudget = 50000, success = new DecisionEffects { confidence = 5, volunteers = 1, freeJaffa = 1 },
                        successText = "Un hangar est aménagé en deux jours. Les images d'enfants qui découvrent la neige font le tour des ministères. "
                            + "L'un des villageois demande à se battre à nos côtés."
                    },
                    new DecisionOption
                    {
                        label = "LES RENVOYER", success = new DecisionEffects { confidence = -4, freeJaffa = -1 },
                        successText = "Ils repartent vers un monde voisin, sans un mot. Personne, dans la salle de la porte, n'ose croiser votre regard."
                    }),
                Create("Decision_Deserter", "Un déserteur jaffa", 5,
                    "Un guerrier jaffa s'est présenté devant nos sentinelles, sans arme. Il dit avoir refusé de tirer sur des civils. Rien ne prouve qu'il "
                    + "dise vrai : l'ennemi a déjà envoyé des espions de cette façon.",
                    new DecisionOption
                    {
                        label = "LUI FAIRE CONFIANCE", riskPercent = 25,
                        success = new DecisionEffects { volunteers = 1, volunteerClassId = "Class_Jaffa", freeJaffa = 2 },
                        successText = "Il a donné sa lance au premier soldat qui lui a tendu la main. Il rejoindra nos rangs.",
                        failure = new DecisionEffects { invasion = 1 },
                        failureText = "Il a disparu pendant la nuit, avec des plans de la base. C'était un espion."
                    },
                    new DecisionOption
                    {
                        label = "REFUSER", success = new DecisionEffects { confidence = 1, freeJaffa = -1 },
                        successText = "Il hoche la tête et repasse la porte. Le gouvernement apprécie votre prudence."
                    }),
                Create("Decision_Prisoner", "Un Goa'uld dans une cage", 15,
                    "Une patrouille a capturé un petit chef goa'uld et son hôte. Il connaît une partie des plans de Montu, et il propose de parler. "
                    + "Les Tok'ra, eux, proposent de sauver l'hôte et réclament le prisonnier.",
                    new DecisionOption
                    {
                        label = "L'INTERROGER", riskPercent = 40, success = new DecisionEffects { invasion = -1 },
                        successText = "Il a parlé, entre deux insultes. Un convoi entier de la flotte ne partira jamais.",
                        failure = new DecisionEffects { wounded = 1 },
                        failureText = "Il a pris le contrôle d'un garde et a forcé le passage vers la porte. Il a fallu l'abattre."
                    },
                    new DecisionOption
                    {
                        label = "LE LIVRER AUX TOK'RA", success = new DecisionEffects { confidence = 2, naquadah = 6, tokra = 3 },
                        successText = "L'hôte est libre après des siècles de silence. Les Tok'ra n'oublient pas leurs dettes : une caisse nous attendait devant la porte."
                    }),
                Create("Decision_Smuggler", "Le contrebandier", 10,
                    "Un marchand sans drapeau attend dans la salle de la porte, une caisse à ses pieds. Des zat'nik'tel, dit-il, tombés d'un chargement "
                    + "goa'uld. Le prix est bon. Le reste, il vaut mieux ne pas le demander.",
                    new DecisionOption
                    {
                        label = "ACHETER LA CAISSE", costBudget = 40000, riskPercent = 20, success = new DecisionEffects { weapon = zat, weaponCount = 2 },
                        successText = "Les armes fonctionnent. Le marchand est reparti en sifflotant.",
                        failureText = "Les armes étaient vides, et le marchand est déjà loin. L'argent aussi."
                    },
                    new DecisionOption
                    {
                        label = "LE RACCOMPAGNER", success = new DecisionEffects { confidence = 1 },
                        successText = "Il hausse les épaules et reprend sa caisse. L'officier de sécurité vous remercie."
                    }),
                Create("Decision_Inspection", "Une visite officielle", 10,
                    "Un élu influent veut voir de ses yeux ce que coûte le programme. Il exige une visite complète, porte ouverte. Un refus serait mal pris. "
                    + "Un incident devant lui serait pire.",
                    new DecisionOption
                    {
                        label = "OUVRIR LA BASE", riskPercent = 30, success = new DecisionEffects { confidence = 8 },
                        successText = "Il est resté dix minutes devant la porte, sans parler. En partant, il a promis de défendre votre budget.",
                        failure = new DecisionEffects { confidence = -6 },
                        failureText = "Une activation non programmée, des sirènes, et un élu couché sous une table. Son rapport sera sévère."
                    },
                    new DecisionOption
                    {
                        label = "REPORTER LA VISITE", success = new DecisionEffects { confidence = -2 },
                        successText = "« Je m'en souviendrai », a-t-il dit avant de raccrocher."
                    }),
                Create("Decision_Journalist", "Une journaliste trop curieuse", 12,
                    "Une journaliste a recoupé des factures d'électricité, des témoignages et des photos de camions. Son article sort demain. Elle n'a pas "
                    + "tout compris, mais elle en sait trop.",
                    new DecisionOption
                    {
                        label = "ACHETER SON SILENCE", costBudget = 35000,
                        successText = "L'article ne paraîtra pas. Elle a gardé une copie : il faudra s'en souvenir."
                    },
                    new DecisionOption
                    {
                        label = "LA LAISSER PUBLIER", riskPercent = 50,
                        successText = "Un anneau qui mène aux étoiles, sous une montagne ? Ses lecteurs ont bien ri.",
                        failure = new DecisionEffects { confidence = -7 },
                        failureText = "L'article a été repris partout. Le gouvernement a nié toute la journée, et il vous en veut."
                    }),
                Create("Decision_Fever", "La fièvre", 15,
                    "Un monde allié est frappé par une fièvre inconnue. Nos médecins pensent pouvoir la soigner, à condition d'emporter une bonne partie de "
                    + "la pharmacie. Le chef du village n'a rien promis en échange.",
                    new DecisionOption
                    {
                        label = "ENVOYER DES MÉDECINS", costBudget = 30000, success = new DecisionEffects { confidence = 3, naquadah = 8, asgard = 1 },
                        successText = "La fièvre recule. Le village tient à payer : une mine abandonnée contenait encore du naquadah."
                    },
                    new DecisionOption
                    {
                        label = "FERMER LA PORTE", success = new DecisionEffects { confidence = -3 },
                        successText = "La quarantaine a protégé la Terre. On ne sait pas ce qu'est devenu le village."
                    }),
                Create("Decision_Signal", "Un signal ancien", 8,
                    "Une sonde a capté un signal qui se répète depuis des milliers d'années. Il vient de ruines à demi enfouies, sur un monde désert. "
                    + "Les archéologues veulent partir ce soir. L'endroit n'est pas stable.",
                    new DecisionOption
                    {
                        label = "EXPLORER LES RUINES", riskPercent = 35, success = new DecisionEffects { addresses = 1, trinium = 6 },
                        successText = "Le signal indiquait une adresse. Les murs, eux, étaient renforcés au trinium.",
                        failure = new DecisionEffects { wounded = 1, trinium = 2 },
                        failureText = "Le plafond a cédé avant la salle principale. L'équipe est sortie de justesse."
                    },
                    new DecisionOption
                    {
                        label = "LAISSER DORMIR", successText = "Le signal se répétera encore quelques milliers d'années."
                    }),
                Create("Decision_Shrine", "Le trésor du sanctuaire", 20,
                    "Sous l'autel d'un village allié, nos détecteurs s'affolent : du naquadah raffiné. Pour les habitants, c'est une offrande sacrée. "
                    + "Pour notre laboratoire, c'est un mois de travail.",
                    new DecisionOption
                    {
                        label = "PRENDRE LE MÉTAL", success = new DecisionEffects { naquadah = 16, confidence = -5, asgard = -2 },
                        successText = "Les caisses sont pleines. Les villageois ont regardé en silence. La nouvelle s'est répandue de monde en monde."
                    },
                    new DecisionOption
                    {
                        label = "RESPECTER LE LIEU", success = new DecisionEffects { confidence = 3, asgard = 2 },
                        successText = "Le prêtre a posé la main sur votre rapport comme sur un livre saint. Nos alliés sauront qu'on peut nous faire confiance."
                    }),
                Create("Decision_Reactor", "L'expérience", 25,
                    "Les ingénieurs veulent pousser un générateur au naquadah au-delà de ses limites. Si l'essai réussit, l'armée paiera cher les résultats. "
                    + "S'il échoue, il faudra refaire une salle entière.",
                    new DecisionOption
                    {
                        label = "AUTORISER L'ESSAI", costNaquadah = 5, riskPercent = 40, success = new DecisionEffects { budget = 140000 },
                        successText = "Trois secondes de lumière blanche, puis des applaudissements. L'armée a signé le chèque le soir même.",
                        failure = new DecisionEffects { budget = -60000, wounded = 1 },
                        failureText = "L'explosion a soufflé la salle d'essai. Quelqu'un était resté trop près."
                    },
                    new DecisionOption
                    {
                        label = "TROP DANGEREUX", successText = "Les ingénieurs rangent leurs plans. Ils reviendront."
                    }),
                Create("Decision_Truce", "Une trêve secrète", 30,
                    "Un Goa'uld rival de Montu nous contacte en secret. Il attaquera ses convois si nous fermons les yeux sur trois mondes qu'il convoite. "
                    + "Personne ne le saura, promet-il. Personne ne promet mieux qu'un Goa'uld.",
                    new DecisionOption
                    {
                        label = "ACCEPTER LA TRÊVE", success = new DecisionEffects { invasion = -2, confidence = -8, tokra = -2, freeJaffa = -2 },
                        successText = "Les convois de Montu brûlent. Trois mondes aussi. Le secret n'a pas tenu une semaine."
                    },
                    new DecisionOption
                    {
                        label = "REFUSER", success = new DecisionEffects { confidence = 3, tokra = 1, freeJaffa = 1 },
                        successText = "« On ne marchande pas avec eux. » La phrase a fait le tour de la base."
                    }),
                Create("Decision_BlackBudget", "Le budget noir", 20,
                    "Un homme en costume, sans badge, propose de financer le programme. Il veut seulement une part de nos échantillons, et aucune trace écrite. "
                    + "Il n'a pas dit pour qui il travaille.",
                    new DecisionOption
                    {
                        label = "ACCEPTER L'ARGENT", costNaquadah = 4, success = new DecisionEffects { budget = 150000, confidence = -6 },
                        successText = "L'argent est arrivé avant la fin de la journée. Les questions du gouvernement aussi."
                    },
                    new DecisionOption
                    {
                        label = "LE FAIRE SORTIR", success = new DecisionEffects { confidence = 2 },
                        successText = "Il a souri en remettant ses lunettes. Votre rapport a rassuré le gouvernement."
                    }),
                Create("Decision_JointTraining", "Un entraînement commun", 12,
                    "Des Jaffas libres proposent une semaine d'entraînement à leur manière : sans arme à feu, sans horaire et sans pitié. "
                    + "Il faudra payer le voyage, la nourriture et les pansements.",
                    new DecisionOption
                    {
                        label = "RELEVER LE DÉFI", costBudget = 25000, success = new DecisionEffects { experience = 10, freeJaffa = 2 },
                        successText = "Personne n'a gagné un seul combat le premier jour. Le dernier soir, les Jaffas ont partagé leur feu."
                    },
                    new DecisionOption
                    {
                        label = "DÉCLINER", successText = "Leur maître d'armes s'incline. L'invitation tient toujours, dit-il."
                    }),
                Create("Decision_LostTeam", "Une équipe ne répond plus", 18,
                    "Une équipe scientifique étudiait un temple abandonné. Elle a manqué trois contacts radio. La tempête qui couvre la région "
                    + "doit durer encore deux semaines.",
                    new DecisionOption
                    {
                        label = "PARTIR LES CHERCHER", riskPercent = 35, success = new DecisionEffects { confidence = 4, weapon = staff, weaponCount = 1 },
                        successText = "Ils étaient vivants, enfermés derrière une porte qui ne s'ouvrait que de l'extérieur. Ils n'ont pas perdu leur temps : le temple cachait une lance intacte.",
                        failure = new DecisionEffects { confidence = 2, wounded = 2 },
                        failureText = "Ils sont tous rentrés. Mais la tempête a coûté cher à ceux qui sont allés les chercher."
                    },
                    new DecisionOption
                    {
                        label = "ATTENDRE", success = new DecisionEffects { confidence = -4 },
                        successText = "Ils sont rentrés seuls, douze jours plus tard, à bout de forces. Ils n'ont pas compris pourquoi personne n'était venu."
                    }),
                Create("Decision_Observer", "L'observateur", 10,
                    "Depuis trois nuits, une silhouette grise apparaît dans un couloir de la base, regarde nos soldats dormir, et disparaît. C'est "
                    + "un Asgard. Cette fois, il a parlé : son vaisseau manque de trinium, et il n'aime pas demander.",
                    new DecisionOption
                    {
                        label = "LUI EN DONNER", costTrinium = 8, success = new DecisionEffects { asgard = 3 },
                        successText = "Le métal a disparu dans un éclair blanc. À sa place, sur le sol, un caillou parfaitement rond. Personne ne sait ce que c'est. "
                            + "C'était sans doute un merci."
                    },
                    new DecisionOption
                    {
                        label = "REFUSER", success = new DecisionEffects { confidence = 1, asgard = -1 },
                        successText = "« Votre espèce est très jeune », a-t-il dit. On ne l'a plus revu dans les couloirs. Le gouvernement, lui, dort mieux."
                    }),
                Create("Decision_Agent", "L'agent en fuite", 14,
                    "Un espion des Tok'ra a passé notre porte, blessé et poursuivi. Il demande une chambre et du silence pendant deux semaines. Si "
                    + "l'ennemi apprend qu'il est ici, il avancera ses plans.",
                    new DecisionOption
                    {
                        label = "LE CACHER", riskPercent = 20, success = new DecisionEffects { addresses = 1, tokra = 3 },
                        successText = "Il est reparti un matin, guéri, sans dire au revoir. Sur son lit, plié en quatre, l'adresse d'un monde.",
                        failure = new DecisionEffects { invasion = 1, tokra = 2 },
                        failureText = "Il est reparti vivant, mais l'ennemi a compris où il se cachait. Ses chantiers tournent maintenant la nuit."
                    },
                    new DecisionOption
                    {
                        label = "LE SOIGNER, PAS PLUS", success = new DecisionEffects { tokra = 1 },
                        successText = "Deux jours d'infirmerie, puis la porte. Il a compris. Il n'a pas souri."
                    })
            };
            decisions.AddRange(SoldierDecisionsBuilder.CreateAll()); // étape 161
            decisions.AddRange(RequestDecisionsBuilder.CreateAll()); // étape 170
            settings.SetDecisions(decisions.ToArray());
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + $"Décisions ajoutées aux réglages de campagne : {decisions.Count}.");
        }

        private static CampaignDecisionData Create(string file, string title, int minDay, string text, params DecisionOption[] options)
        {
            string path = $"{Folder}/{file}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<CampaignDecisionData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CampaignDecisionData>();
                asset.Configure(title, text, minDay, options);
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }
    }
}
