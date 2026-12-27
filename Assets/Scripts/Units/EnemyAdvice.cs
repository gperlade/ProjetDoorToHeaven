using System.Collections.Generic;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Conseil de combat contre chaque type d'ennemi (étape 116), montré dans la fenêtre F1 et dans les fiches du JOURNAL.
    /// Rangé par clé (EnemyTypeData.Key), comme les astuces de TipCatalog : un nouveau type d'ennemi doit avoir le sien (test).
    /// </summary>
    public static class EnemyAdvice
    {
        private static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        {
            ["jaffa"] = "Il s'abrite bien : contournez-le ou délogez-le à la grenade. Au contact, il frappe de sa lance : gardez vos distances.",
            ["zat"] = "Son tir assomme : éliminez-le tôt, et ne laissez pas un soldat seul à sa portée. Une doublure isolante en protège.",
            ["elite"] = "Son armure absorbe une partie de chaque coup. Concentrez les tirs sur lui, ou usez-la : grenades, lances, munitions perforantes.",
            ["officier"] = "Visez-le en premier : sa chute retire aux siens leur bonus de visée, et peut les secouer.",
            ["unas"] = "Il doit vous rejoindre pour frapper. Mettez deux soldats en vigilance sur son chemin, et abattez-le avant le contact.",
            ["kull"] = "Le zat ne lui fait rien et son armure est épaisse. Tirez à plusieurs ; le perturbateur est fait pour lui, et le feu ne s'arrête pas à son armure.",
            ["goauld"] = "Videz son bouclier à plusieurs, ou frappez-le au contact. Il laisse des matériaux précieux, et un prisonnier de ce rang parle.",
            ["montu"] = "Éliminez d'abord ses gardes. Videz ensuite son bouclier à plusieurs, ou frappez-le au contact.",
            ["ashrak"] = "Il vise votre soldat le plus gradé. Gardez l'équipe groupée autour de lui, en vigilance. Une fois touché, tirez tous : il ne peut pas "
                + "disparaître au tour suivant.",
            ["canon"] = "Restez hors de sa portée, ou venez à côté pour le saboter. Piraté par un Scientifique, il tire pour vous.",
            ["infiltre"] = "Un soldat jaffa ou une balise le sent parmi les villageois. Démasqué, abattez-le vite et de loin : il guérit à chaque tour.",
            ["pretre"] = "Abattez-le en premier : sa mort libère le soldat qu'il contrôle. Secouer ce soldat ou lui tirer dessus au zat le libère aussi. "
                + "Un Jaffa y est insensible, et l'antidote en protège.",
            ["tireur"] = "Il vise un tour, puis tire : mettez le soldat visé hors de sa vue, ou blessez le tireur. À moins de 7 cases, il ne vise plus. Un "
                + "tir de suppression ou un zat l'arrêtent aussi.",
            ["agent"] = "Il se bat comme nous : à couvert, une grenade en poche. Ne restez pas groupés et contournez-le. Blessé et seul, il se rend vite.",
            ["commando"] = "Ses tirs de couverture clouent un soldat sur place. Délogez-le à la grenade, ou prenez-le par le côté qu'il ne surveille pas.",
            ["cellule"] = "Il désigne une cible à ses hommes et les rend plus précis : visez-le d'abord. Pris vivant, il mènera à une autre base du Trust.",
            ["directeur"] = "Ses yeux brillent : un symbiote. Écartez ses gardes, puis videz son bouclier à plusieurs ou frappez-le au contact.",
            ["replicateur"] = "Prenez des armes à balles, à fragmentation si possible. Chaque tir qui en détruit un rend le point d'action : commencez par eux, rechargez à temps.",
            ["mere"] = "Tant qu'elle est debout, l'essaim grandit. Foncez sur elle avant de nettoyer le reste : balles et grenades, pas d'armes à énergie."
        };

        /// <summary>Conseil contre ce type (vide : type inconnu).</summary>
        public static string Get(string key)
        {
            return !string.IsNullOrEmpty(key) && Texts.TryGetValue(key, out string text) ? text : string.Empty;
        }
    }
}
