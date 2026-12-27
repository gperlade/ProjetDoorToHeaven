using System.Collections.Generic;
using DoorToHeaven.Campaign;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Décisions de l'étape 161 : la vie de la base. Plusieurs parlent d'un soldat précis : « {soldat} » devient son nom.
    /// Comme les autres outils, celui-ci ne crée que les fichiers qui manquent.
    /// </summary>
    internal static class SoldierDecisionsBuilder
    {
        internal static List<CampaignDecisionData> CreateAll()
        {
            return new List<CampaignDecisionData>
            {
                Create("Decision_Letter", "Une lettre de la maison", 20, DecisionSubject.Tired,
                    "Cela fait des mois que {soldat} n'a pas revu sa famille, et la famille commence à poser des questions. Une permission de quelques "
                    + "jours ferait du bien à tout le monde. Il faudra payer le voyage, la surveillance, et une histoire crédible.",
                    new DecisionOption
                    {
                        label = "ACCORDER LA PERMISSION", costBudget = 10000, success = new DecisionEffects { soldierRestDays = -14 },
                        successText = "{soldat} est de retour, avec un gâteau trop grand pour la salle de repos. Personne n'a cru à l'histoire du stage en "
                            + "Alaska, mais personne n'a insisté."
                    },
                    new DecisionOption
                    {
                        label = "PAS MAINTENANT", success = new DecisionEffects { soldierRestDays = 3 },
                        successText = "« Compris. » {soldat} a replié la lettre et repris l'entraînement. Un peu trop fort, un peu trop longtemps."
                    }),
                Create("Decision_Nightmares", "Des nuits trop courtes", 30, DecisionSubject.Haunted,
                    "Le médecin de la base vous parle à voix basse : {soldat} ne dort plus. Toujours le même rêve, toujours la même porte qui ne s'ouvre "
                    + "pas. Un spécialiste de l'armée pourrait venir, à condition de tout lui expliquer et de payer son silence.",
                    new DecisionOption
                    {
                        label = "APPELER LE SPÉCIALISTE", costBudget = 20000, success = new DecisionEffects { soldierHardened = true },
                        successText = "Douze séances, porte fermée. Un matin, {soldat} a demandé un deuxième café et la date de la prochaine mission."
                    },
                    new DecisionOption
                    {
                        label = "LAISSER DU REPOS", success = new DecisionEffects { soldierRestDays = -6 },
                        successText = "Quelques nuits sans réveil, et une plante verte dans la chambre. Le rêve revient encore, mais moins souvent."
                    }),
                Create("Decision_Master", "Le maître d'armes", 18, DecisionSubject.Fighter,
                    "{soldat} demande à suivre l'enseignement d'un vieux maître d'armes jaffa. Le vieil homme accepte, mais il prévient : il ne connaît pas "
                    + "les entraînements sans risque, et il ne retient pas ses coups.",
                    new DecisionOption
                    {
                        label = "DONNER VOTRE ACCORD", riskPercent = 30, success = new DecisionEffects { soldierExperience = 40 },
                        successText = "Trois jours plus tard, le maître a salué le premier. C'est, paraît-il, la plus haute note.",
                        failure = new DecisionEffects { soldierExperience = 15, soldierWounded = true },
                        failureText = "Une épaule démise, deux côtes fêlées, et un sourire jusqu'aux oreilles : {soldat} veut recommencer."
                    },
                    new DecisionOption
                    {
                        label = "REFUSER", successText = "Le maître hausse les épaules. « Quand vos soldats seront prêts », dit-il. Il n'a pas précisé à quoi."
                    }),
                Create("Decision_Brother", "Le frère d'armes", 25, DecisionSubject.Jaffa,
                    "Un message est arrivé pour {soldat}. Son ancien frère d'armes sert toujours un Goa'uld, et veut partir. Il propose un rendez-vous, de "
                    + "nuit, sur un monde désert. C'est peut-être un homme qui cherche la liberté. C'est peut-être un piège.",
                    new DecisionOption
                    {
                        label = "ALLER AU RENDEZ-VOUS", riskPercent = 35,
                        success = new DecisionEffects { volunteers = 1, volunteerClassId = "Class_Jaffa", freeJaffa = 1 },
                        successText = "Il attendait dans le noir, sans arme, les mains ouvertes. {soldat} l'a délié de son serment d'un seul mot. Ils sont rentrés à deux.",
                        failure = new DecisionEffects { soldierWounded = true },
                        failureText = "Quatre lances attendaient dans le noir. {soldat} a repassé la porte de justesse, et n'a plus parlé de cette nuit."
                    },
                    new DecisionOption
                    {
                        label = "TROP RISQUÉ", success = new DecisionEffects { soldierRestDays = 2 },
                        successText = "Le message est resté sans réponse. {soldat} l'a gardé."
                    }),
                Create("Decision_Lessons", "Le cours du soir", 35, DecisionSubject.Veteran,
                    "Depuis une semaine, {soldat} réunit les plus jeunes après le dîner et raconte ses missions, erreurs comprises. La salle est pleine. On "
                    + "vous demande d'en faire un vrai cours : une semaine entière, du matin au soir.",
                    new DecisionOption
                    {
                        label = "OUVRIR LA CLASSE", success = new DecisionEffects { experience = 12, soldierRestDays = 8 },
                        successText = "Une seule phrase est restée au tableau toute la semaine : « Regardez d'abord qui est derrière vous. »"
                    },
                    new DecisionOption
                    {
                        label = "GARDER LES SOIRÉES", success = new DecisionEffects { restDays = -2 },
                        successText = "Les histoires continuent, sans note ni horaire. C'est sans doute pour cela qu'elles plaisent."
                    }),
                Create("Decision_Stowaway", "Le passager clandestin", 12, DecisionSubject.Fighter,
                    "On entend gratter dans la caserne. Au fond d'un sac, {soldat} cachait une petite bête à six pattes, ramenée d'un autre monde. Elle dort "
                    + "dans les casques et ronronne quand on lui parle. Le règlement est très clair. Les regards de vos soldats aussi.",
                    new DecisionOption
                    {
                        label = "LA GARDER", riskPercent = 25, success = new DecisionEffects { restDays = -4 },
                        successText = "Elle a un nom, un casier et un faux matricule. Même le médecin vient la voir entre deux visites.",
                        failure = new DecisionEffects { budget = -20000 },
                        failureText = "Elle mange les câbles. La moitié de l'étage est restée deux jours dans le noir, et la facture est longue."
                    },
                    new DecisionOption
                    {
                        label = "LA RAMENER CHEZ ELLE", success = new DecisionEffects { confidence = 1, soldierRestDays = 2 },
                        successText = "{soldat} l'a portée jusqu'à la porte. Elle s'est retournée une fois, puis elle a filé dans les fougères."
                    }),
                CreateHost(),
                Create("Decision_Dinner", "Un soir sans alerte", 22, DecisionSubject.None,
                    "Le cuisinier a une idée : un vrai repas, des nappes, de la musique, et personne de garde à part les caméras. La base n'a pas soufflé "
                    + "depuis des semaines. Le comptable, lui, a une autre idée.",
                    new DecisionOption
                    {
                        label = "OFFRIR LE REPAS", costBudget = 15000, success = new DecisionEffects { restDays = -4 },
                        successText = "Quelqu'un a chanté faux, quelqu'un a pleuré de rire, et la porte est restée muette toute la nuit."
                    },
                    new DecisionOption
                    {
                        label = "PAS CETTE ANNÉE", success = new DecisionEffects { confidence = 1 },
                        successText = "Le comptable vous a serré la main. Le cuisinier, non."
                    }),
                Create("Decision_TvShow", "Une série télévisée", 16, DecisionSubject.None,
                    "Un producteur prépare une série de science-fiction : des soldats, un anneau de pierre, des mondes lointains. C'est beaucoup trop proche "
                    + "de la vérité. Vos conseillers y voient une fuite. Ou la meilleure des couvertures : qui croirait encore au secret ?",
                    new DecisionOption
                    {
                        label = "LE LAISSER TOURNER", riskPercent = 30, success = new DecisionEffects { budget = 50000, confidence = 2 },
                        successText = "La série est assez mauvaise pour rassurer tout le monde. Et la chaîne paie un « conseiller militaire » qui n'existe pas.",
                        failure = new DecisionEffects { confidence = -5 },
                        failureText = "Au troisième épisode, un sénateur a reconnu l'ascenseur de la base. Il a des questions."
                    },
                    new DecisionOption
                    {
                        label = "BLOQUER LE TOURNAGE", success = new DecisionEffects { confidence = 1 },
                        successText = "Le producteur a reçu un contrat pour une émission de cuisine. Il a l'air content."
                    }),
                Create("Decision_Wells", "De l'eau contre du métal", 10, DecisionSubject.None,
                    "Un village de forgerons manque d'eau potable. Dans nos hangars, des pompes rouillent depuis dix ans. Nos ingénieurs pourraient en "
                    + "installer trois en une semaine, si quelqu'un paie le transport. Les forgerons n'ont pas d'argent, mais ils ont du métal.",
                    new DecisionOption
                    {
                        label = "INSTALLER LES POMPES", costBudget = 20000, success = new DecisionEffects { trinium = 9, confidence = 1 },
                        successText = "Les enfants ont donné le nom de l'ingénieur à la première pompe. Les chariots de minerai sont arrivés le lendemain."
                    },
                    new DecisionOption
                    {
                        label = "LES LAISSER REPARTIR", successText = "Ils remercient quand même, et repartent chercher un puits."
                    })
            };
        }

        /// <summary>Hôte de la Tok'ra (étape 162) : proposée par un allié, elle passe avant les autres.</summary>
        private static CampaignDecisionData CreateHost()
        {
            CampaignDecisionData decision = Create("Decision_Host", "Un corps pour deux", 0, DecisionSubject.Volunteer,
                "Un agent de la Tok'ra a passé la porte, porté par deux des siens. L'hôte ne verra pas le matin. Le symbiote, lui, peut vivre si quelqu'un "
                + "l'accueille : un seul corps, deux esprits, et aucun retour en arrière. {soldat} a déjà levé la main.",
                new DecisionOption
                {
                    label = "ACCEPTER L'UNION", success = new DecisionEffects { soldierHost = true, soldierRestDays = 10, confidence = -3, tokra = 2 },
                    successText = "La salle s'est tue. Quand {soldat} a rouvert les yeux, la voix était plus grave, et le sourire, le même. « Nous allons bien. »"
                },
                new DecisionOption
                {
                    label = "REFUSER", success = new DecisionEffects { tokra = -1 },
                    successText = "L'agent s'est éteint avant l'aube, et son symbiote avec lui. La Tok'ra dit comprendre. {soldat} ne dit rien."
                });
            if (decision.AllianceLevel == 0)
            {
                decision.ConfigureAlliance(AllyFaction.Tokra, 2);
                EditorUtility.SetDirty(decision);
            }
            return decision;
        }

        internal static CampaignDecisionData Create(string file, string title, int minDay, DecisionSubject subject, string text, params DecisionOption[] options)
        {
            string path = $"{DecisionsBuilder.Folder}/{file}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<CampaignDecisionData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CampaignDecisionData>();
                asset.Configure(title, text, minDay, options);
                asset.ConfigureSubject(subject);
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }
    }
}
