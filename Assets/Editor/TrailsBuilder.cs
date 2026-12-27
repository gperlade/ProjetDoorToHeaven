using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur des pistes (étape 74) : crée les suites d'adresses (Assets/Data/Trails) et les ajoute aux réglages.
    /// Un fichier existant est gardé, et une liste déjà remplie n'est pas touchée. Histoires inventées pour ce jeu.
    /// </summary>
    internal static class TrailsBuilder
    {
        private const string LogPrefix = "[TrailsBuilder] ";
        private const string Folder = "Assets/Data/Trails";

        internal static void EnsureTrails(CampaignSettings settings)
        {
            if (settings.Trails != null && settings.Trails.Length > 0)
            {
                return; // liste peut-être modifiée à la main
            }
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/Data", "Trails");
            }
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapons/Weapon_NaquadahAssaultRifle.asset");
            var trails = new List<TrailData>
            {
                Create("Trail_Vault", "Le trésor du roi oublié", 0, new DecisionEffects { budget = 100000, naquadah = 14, trinium = 12 },
                    "La dernière porte du tombeau s'ouvre sur une salle pleine de lingots. Le roi avait tout prévu, sauf les siècles. "
                    + "Il a fallu quatre voyages pour tout ramener.",
                    Step(MissionType.Recovery, "Désert de sable rouge. Un temple à moitié enfoui sous les dunes.",
                        "Sous la poussière du butin, une tablette d'argile. Nos archéologues y lisent le nom d'un roi que personne ne connaît, "
                        + "et sept symboles gravés à la hâte. Son temple garderait un sceau."),
                    Step(MissionType.Elimination, "Canyon rocheux. Des pillards campent devant le tombeau.",
                        "Le sceau porte une seconde adresse. Quelqu'un l'a lue avant nous : un campement s'est installé devant le tombeau. "
                        + "Il faudra le vider avant de creuser."),
                    Step(MissionType.Recovery, "Savane aride. La chambre du roi, sous une colline.",
                        "Le tombeau était un leurre, avec une seule vraie salle. Sur son mur, la carte du ciel vu depuis la vraie sépulture. "
                        + "L'ennemi a compris, lui aussi, et il a envoyé ses meilleurs gardes.", 1)),
                Create("Trail_Prototype", "Le projet fantôme", 12, new DecisionEffects { weapon = rifle, weaponCount = 2 },
                    "Le laboratoire tournait encore, sans personne. Sur l'établi, deux fusils terminés, soigneusement huilés. "
                    + "Leurs inventeurs avaient laissé un mot : « Faites-en bon usage. »",
                    Step(MissionType.Recovery, "Toundra glacée. Un hangar terrien qui ne figure sur aucun plan.",
                        "Une caisse prise à l'ennemi porte un numéro de série terrien, et une adresse qui ne figure dans aucun de nos fichiers. "
                        + "Des gens de chez nous ont travaillé là-bas, en secret."),
                    Step(MissionType.Elimination, "Forêt dense. Un laboratoire caché sous les arbres.",
                        "Le hangar était vide, mais ses registres ne l'étaient pas. L'équipe avait déménagé ses prototypes sur un monde plus discret. "
                        + "Pas assez discret : l'ennemi le fouille déjà.", 1)),
                Create("Trail_Masters", "Le monastère des maîtres d'armes", 0, new DecisionEffects { experience = 30, confidence = 2, freeJaffa = 2 },
                    "Le plus âgé des maîtres a regardé nos soldats manger, puis marcher, puis tirer. Il n'a dit qu'un mot : « Demain. » "
                    + "Ils sont revenus dix jours plus tard, couverts de bleus, et bien meilleurs.",
                    Step(MissionType.Rescue, "Plaine herbeuse. Une prison ennemie au milieu des champs.",
                        "Un vieux chant jaffa parle d'un monastère où l'on apprend à se battre sans haine. Un prisonnier de l'ennemi en connaîtrait "
                        + "le chemin. Reste à le faire sortir."),
                    Step(MissionType.Elimination, "Toundra glacée. Le monastère, encerclé par la neige et par l'ennemi.",
                        "Le monastère existe. Ses portes sont fermées depuis un mois : une garnison ennemie attend en bas que la faim fasse le travail.", 1)),
                Create("Trail_Fleet", "Les plans de la flotte", 20, new DecisionEffects { invasion = -3, confidence = 4, tokra = 3 },
                    "Trois cales vides, des coques ouvertes en deux, et un silence que l'ennemi mettra des semaines à expliquer. "
                    + "Le gouvernement a demandé à voir les photos deux fois.",
                    Step(MissionType.Recovery, "Marais brumeux. L'épave d'un vaisseau ravitailleur.",
                        "Un ravitailleur ennemi s'est écrasé sans que personne ne vienne le chercher. Son journal de bord donnerait les "
                        + "escales de toute la flotte."),
                    Step(MissionType.Sabotage, "Plateau volcanique. Une fonderie qui coule des coques.",
                        "Toutes les escales mènent à la même fonderie, au pied d'un volcan. Sans elle, plus de coques neuves. "
                        + "Ses registres diront où partent les autres."),
                    Step(MissionType.Sabotage, "Littoral battu par les vents. Un chantier naval sous haute garde.",
                        "Le dernier registre donne un chantier dont nos informateurs ignoraient tout. C'est là que l'ennemi assemble ses plus "
                        + "gros vaisseaux.", 1)),
                Create("Trail_Exiles", "Le peuple sans porte", 8,
                    new DecisionEffects { volunteers = 2, volunteerClassId = "Class_Jaffa", confidence = 3, freeJaffa = 3 },
                    "Ils vivaient dans des grottes depuis trois générations, persuadés que la porte était maudite. Deux de leurs guerriers ont voulu "
                    + "la passer les premiers. Ils ont demandé s'ils pouvaient rester.",
                    Step(MissionType.Recovery, "Jungle humide. Un poste d'écoute goa'uld abandonné.",
                        "Au milieu des transmissions ennemies, une voix répète le même appel, dans un vieux dialecte jaffa. Un poste d'écoute "
                        + "abandonné en garderait l'origine."),
                    Step(MissionType.Rescue, "Canyon rocheux. Des grottes habitées, et une patrouille à l'entrée.",
                        "L'appel vient d'un clan oublié, réfugié dans des grottes. L'ennemi vient de capturer leur messager. "
                        + "Sans lui, ils n'ouvriront à personne.", 1)),
                Create("Trail_Atlas", "L'atlas de pierre", 0, new DecisionEffects { addresses = 3, naquadah = 6, budget = 60000, asgard = 3 },
                    "La salle est une sphère, et ses murs sont un ciel. Des milliers de points gravés, presque tous illisibles. "
                    + "Trois brillaient encore.",
                    Step(MissionType.Recovery, "Littoral battu par les vents. Des colonnes gravées, face à la mer.",
                        "Un fragment de pierre ramassé par l'équipe porte des symboles de porte que personne n'avait jamais vus alignés ainsi. "
                        + "Il manque les deux tiers de la phrase."),
                    Step(MissionType.Recovery, "Forêt tempérée. Un observatoire envahi par les racines.",
                        "Les colonnes parlent d'un observatoire bâti avant les Goa'uld, où l'on gravait la position de chaque monde. "
                        + "L'ennemi vient d'y envoyer des ouvriers, avec des masses."))
            };
            trails.AddRange(LateTrailsBuilder.CreateAll()); // étape 171
            settings.SetTrails(trails.ToArray());
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + $"Pistes ajoutées aux réglages de campagne : {trails.Count}.");
        }

        internal static TrailStep Step(MissionType mission, string place, string clue, int extraThreat = 0)
        {
            return new TrailStep { mission = mission, place = place, clue = clue, extraThreat = extraThreat };
        }

        internal static TrailData Create(string file, string title, int minDay, DecisionEffects reward, string ending, params TrailStep[] steps)
        {
            string path = $"{Folder}/{file}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<TrailData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<TrailData>();
                asset.Configure(title, minDay, reward, ending, steps);
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }
    }
}
