using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using UnityEditor;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Décisions de l'étape 170 : on vient nous demander des armes prises à l'ennemi, comme le Conseil de XCOM réclame des objets. Elles ne sortent
    /// que de l'armurerie, et la décision n'arrive que si la base en a assez. Comme les autres outils, celui-ci ne crée que les fichiers qui manquent.
    /// </summary>
    internal static class RequestDecisionsBuilder
    {
        internal static List<CampaignDecisionData> CreateAll()
        {
            var zat = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapons/Weapon_Zat.asset");
            var staff = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapons/Weapon_JaffaStaff.asset");
            return new List<CampaignDecisionData>
            {
                SoldierDecisionsBuilder.Create("Decision_Area51", "La Zone 51 s'impatiente", 12, DecisionSubject.None,
                    "Les ingénieurs de la Zone 51 démontent la même arme depuis des années, et il n'en reste plus grand-chose. Ils réclament deux "
                    + "zat'nik'tel en état de marche. Ils paieront, disent-ils, et ils partageront ce qu'ils découvrent.",
                    new DecisionOption
                    {
                        label = "ENVOYER LES ARMES", costWeapon = zat, costWeaponCount = 2, success = new DecisionEffects { budget = 45000, labDays = 3 },
                        successText = "Le premier rapport tient en une page. Le second en fait deux cents, avec des dessins. Notre laboratoire les lit déjà."
                    },
                    new DecisionOption
                    {
                        label = "LES FAIRE ATTENDRE", successText = "La Zone 51 répond qu'elle comprend. Elle redemandera la semaine prochaine, et la suivante."
                    }),
                SoldierDecisionsBuilder.Create("Decision_Village", "Des lances pour un village", 15, DecisionSubject.None,
                    "Un village libéré attend le retour de ses anciens maîtres. Ses habitants savent se battre, mais ils n'ont que des fourches. Leur chef "
                    + "regarde longuement nos râteliers : trois lances jaffas suffiraient à garder la route.",
                    new DecisionOption
                    {
                        label = "DONNER TROIS LANCES", costWeapon = staff, costWeaponCount = 3, success = new DecisionEffects { naquadah = 10, freeJaffa = 2 },
                        successText = "Une patrouille ennemie a fait demi-tour devant la route gardée. Le village nous envoie ce que ses maîtres faisaient extraire."
                    },
                    new DecisionOption
                    {
                        label = "GARDER NOS ARMES", success = new DecisionEffects { confidence = -1 },
                        successText = "Le chef hoche la tête et repart à pied. Un membre du gouvernement a demandé pourquoi nos réserves dormaient."
                    }),
                SoldierDecisionsBuilder.Create("Decision_Disguise", "Une panoplie complète", 20, DecisionSubject.None,
                    "Deux agents de la Tok'ra doivent se mêler aux gardes d'un temple. Les armures, ils les ont. Les tatouages aussi. Il leur manque deux "
                    + "lances jaffas dont personne ne remarquera l'absence : les nôtres, par exemple.",
                    new DecisionOption
                    {
                        label = "LES ÉQUIPER", costWeapon = staff, costWeaponCount = 2, riskPercent = 25, success = new DecisionEffects { tokra = 2, invasion = -1 },
                        successText = "Une cale entière de pièces de vaisseau a disparu pendant la relève. Les deux gardes aussi.",
                        failure = new DecisionEffects { tokra = 1 },
                        failureText = "Ils sont revenus sans les lances, et sans avoir trouvé la cale. Au moins, ils sont revenus."
                    },
                    new DecisionOption
                    {
                        label = "DÉCLINER", successText = "« Nous ferons autrement », dit la Tok'ra. Elle le dit toujours, et elle le fait toujours."
                    }),
                SoldierDecisionsBuilder.Create("Decision_OtherTeam", "L'autre équipe", 24, DecisionSubject.None,
                    "Un pays allié forme sa propre équipe d'exploration. Ses soldats sont excellents, mais ils n'ont jamais tenu une arme venue d'ailleurs. "
                    + "On nous demande un zat'nik'tel pour l'entraînement, et un peu de confiance.",
                    new DecisionOption
                    {
                        label = "OFFRIR UN ZAT", costWeapon = zat, costWeaponCount = 1, success = new DecisionEffects { confidence = 3, volunteers = 1 },
                        successText = "Ils ont remercié à leur façon : leur meilleur élément arrive avec sa valise et une boîte de chocolats."
                    },
                    new DecisionOption
                    {
                        label = "GARDER LE SECRET", success = new DecisionEffects { confidence = -2 },
                        successText = "L'ambassadeur a souri tout au long de la réunion. Le ministre, lui, a reçu un appel dans la soirée."
                    }),
                SoldierDecisionsBuilder.Create("Decision_Smith", "La forge du vieux Jaffa", 28, DecisionSubject.None,
                    "Un forgeron jaffa a passé sa vie à fabriquer des lances. Il voudrait finir en les défaisant. Donnez-lui quatre lances, et il en tirera "
                    + "tout le naquadah et tout le trinium, sans en perdre une goutte.",
                    new DecisionOption
                    {
                        label = "LUI EN CONFIER QUATRE", costWeapon = staff, costWeaponCount = 4,
                        success = new DecisionEffects { naquadah = 12, trinium = 8, freeJaffa = 1 },
                        successText = "Quatre lingots, deux petits, deux gros, encore tièdes. Il a gravé sur chacun le nom d'un guerrier qui ne se battra plus."
                    },
                    new DecisionOption
                    {
                        label = "LE REMERCIER", successText = "Il a allumé sa forge quand même. Des charrues, dit-il, c'est un bon début."
                    })
            };
        }
    }
}
