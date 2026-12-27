using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using UnityEditor;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Pistes de l'étape 171 : quatre histoires de plus, qui passent par les missions d'exploration, de capture, d'escorte, et par un vaisseau à la
    /// dérive. Comme les autres outils, celui-ci ne crée que les fichiers qui manquent.
    /// </summary>
    internal static class LateTrailsBuilder
    {
        internal static List<TrailData> CreateAll()
        {
            var zat = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapons/Weapon_Zat.asset");
            return new List<TrailData>
            {
                TrailsBuilder.Create("Trail_Library", "La bibliothèque engloutie", 18, new DecisionEffects { labDays = 10, asgard = 2, confidence = 2 },
                    "Les rayonnages descendent plus bas que nos lampes. Pas un livre : des pierres, tièdes au toucher, qui murmurent quand on s'approche. "
                    + "Notre laboratoire a demandé dix lits de camp et du café.",
                    TrailsBuilder.Step(MissionType.Study, "Toundra glacée. Un cercle de pierres que la neige ne recouvre jamais.",
                        "Une tablette mentionne une bibliothèque des Anciens, « là où la mer a gardé ce que la terre voulait oublier ». Un cercle de pierres "
                        + "en donnerait la direction, à qui sait le lire."),
                    TrailsBuilder.Step(MissionType.Capture, "Forêt dense. Le camp d'un chef goa'uld qui collectionne les ruines.",
                        "Les pierres sont lisibles, mais il en manque une : un chef ennemi l'a fait desceller pour l'offrir à son maître. Il sait où elle est. "
                        + "Vivant, il nous le dira."),
                    TrailsBuilder.Step(MissionType.Study, "Littoral battu par les vents. Des marches de pierre qui descendent dans la mer.",
                        "La pierre manquante parle d'un escalier, d'une marée, et d'une porte qui ne s'ouvre qu'une fois par an. C'est cette semaine. "
                        + "L'ennemi a lu la même chose.", 1)),
                TrailsBuilder.Create("Trail_Harvest", "La récolte noire", 14,
                    new DecisionEffects { confidence = 4, volunteers = 1, naquadah = 8, freeJaffa = 2 },
                    "Le grenier a brûlé toute la nuit, avec une odeur de sucre. Au matin, les paysans ont semé du blé ordinaire. L'un d'eux a rangé sa "
                    + "faux et demandé où l'on signait.",
                    TrailsBuilder.Step(MissionType.Rescue, "Plaine herbeuse. Des champs à perte de vue, et des gardes entre les rangs.",
                        "Un épi de maïs trop doré, dans la poche d'un prisonnier. Nos médecins sont formels : ceux qui en mangent ne peuvent plus s'en passer. "
                        + "Un paysan a tenté de prévenir les mondes voisins. Il est enfermé."),
                    TrailsBuilder.Step(MissionType.Escort, "Marais brumeux. Un sentier que seuls les passeurs connaissent.",
                        "Le paysan a donné un nom : un de nos alliés, infiltré parmi les passeurs, connaît toute la route des semences. L'ennemi vient de le "
                        + "comprendre. Il faut le conduire vivant jusqu'aux anneaux."),
                    TrailsBuilder.Step(MissionType.Sabotage, "Savane aride. Le grenier central, et la machine qui trafique le grain.",
                        "Tout part d'un seul grenier. Une machine y traite chaque semence avant l'envoi. Sans elle, ce n'est plus que du maïs.", 1)),
                TrailsBuilder.Create("Trail_Derelict", "Le vaisseau muet", 26,
                    new DecisionEffects { naquadah = 14, trinium = 14, weapon = zat, weaponCount = 2, invasion = -1 },
                    "Le journal du bord s'arrête au milieu d'un mot. Personne ne saura ce qui a vidé ce vaisseau. Nos équipes ont démonté tout ce qui "
                    + "pouvait l'être, vite, et sans jamais se séparer.",
                    TrailsBuilder.Step(MissionType.Recovery, "Canyon rocheux. Une balise de détresse que personne n'est venu couper.",
                        "Une balise ennemie répète le même appel depuis onze ans. Aucun vaisseau n'a répondu. Son enregistrement donnerait la position de "
                        + "celui qui l'a lancée."),
                    TrailsBuilder.Step(MissionType.Elimination, "Vaisseau goa'uld à la dérive. Aucune lumière, mais la porte du hangar répond.",
                        "Un ha'tak entier, intact, éteint. Il dérive autour d'une étoile morte. Montu vient de le retrouver aussi, et ses hommes sont "
                        + "déjà à bord.", 1)),
                TrailsBuilder.Create("Trail_Servant", "Le serviteur infidèle", 22, new DecisionEffects { tokra = 3, invasion = -2, addresses = 1 },
                    "Trente ans à verser le vin et à baisser les yeux. Il a tout retenu : les routes, les codes, les colères. Il a parlé deux jours, puis il a "
                    + "demandé à dormir sans qu'on le réveille.",
                    TrailsBuilder.Step(MissionType.Escort, "Forêt tempérée. Un pavillon de chasse, et des anneaux derrière la colline.",
                        "Un message plié dans la doublure d'un manteau : dans l'entourage d'un seigneur ennemi, quelqu'un veut changer de camp. L'allié qui a "
                        + "reçu ce message est poursuivi. Il faut le mettre à l'abri, avec ce qu'il sait."),
                    TrailsBuilder.Step(MissionType.Capture, "Désert de sable rouge. Le palais d'été, mal gardé pour une fois.",
                        "Notre allié est formel : le serviteur ne partira que si son maître tombe d'abord. Le palais d'été sera presque vide dans trois jours. "
                        + "Presque.", 1))
            };
        }
    }
}
