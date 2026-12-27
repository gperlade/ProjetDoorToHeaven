using System.Collections.Generic;

namespace DoorToHeaven.UI
{
    /// <summary>Façon de parler d'un soldat : militaire terrien, savant (Scientifique, Archéologue) ou Jaffa.</summary>
    public enum SquadVoice { Military, Scholar, Jaffa }

    /// <summary>
    /// Répliques des soldats en mission (étape 135). Chaque moment a sa clé et plusieurs phrases ; « clé#scholar » et « clé#jaffa » remplacent
    /// les phrases communes pour ces voix. {0} : nom du camarade concerné. Aucune phrase n'accorde un mot avec celui qui parle ou celui dont on
    /// parle : le jeu ne connaît pas leur genre.
    /// </summary>
    public static class SquadLines
    {
        /// <summary>Longueur la plus grande d'une phrase, nom compris : deux lignes dans la bulle.</summary>
        public const int MaxLength = 78;

        private static readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>
        {
            // Arrivée : la fin de la clé est le nom de l'environnement (Environment_Forest).
            ["arrival.Forest"] = new[] { "Encore des arbres. Toujours des arbres.", "De la forêt. Quelle surprise.", "On avance, et on garde un œil sur les sous-bois." },
            ["arrival.Forest#scholar"] = new[] { "Des arbres, comme chez nous. Quelqu'un les a peut-être plantés.", "Air respirable, végétation familière. J'aime cette planète." },
            ["arrival.Forest#jaffa"] = new[] { "Ces bois peuvent cacher une patrouille. Restons sur nos gardes." },
            ["arrival.Desert"] = new[] { "Du sable. J'en aurai plein les bottes pendant un mois.", "Quelle chaleur… On ne traîne pas ici." },
            ["arrival.Desert#scholar"] = new[] { "Un désert, des ruines… Il y a forcément un temple quelque part.", "Le sable efface tout. Dépêchons-nous de regarder." },
            ["arrival.Desert#jaffa"] = new[] { "Le sable garde nos traces. Ne perdons pas de temps." },
            ["arrival.Snow"] = new[] { "Qui a choisi cette adresse ? On gèle !", "De la neige. Vérifiez vos armes, le froid les bloque." },
            ["arrival.Snow#scholar"] = new[] { "Moins vingt. Mes instruments n'aiment pas ça, et moi non plus." },
            ["arrival.Snow#jaffa"] = new[] { "Le froid ne m'atteint pas. L'ennemi non plus n'en souffrira pas." },
            ["arrival.Ship"] = new[] { "Nous sommes à bord. Couloir par couloir, sans bruit.", "Un ha'tak. Ils auraient pu mettre moins d'or." },
            ["arrival.Ship#scholar"] = new[] { "Ces parois sont couvertes de textes. Si on avait une heure…" },
            ["arrival.Ship#jaffa"] = new[] { "J'ai servi sur un vaisseau pareil. Je connais ces couloirs." },
            // En vue du lieu de la mission (étape 143).
            ["site.Village"] = new[] { "Un village devant nous. Attention aux habitants.", "Des maisons. Fouillez du regard chaque fenêtre." },
            ["site.Village#scholar"] = new[] { "Ces maisons sont anciennes. Leurs habitants viennent sûrement de la Terre." },
            ["site.RuinedTemple"] = new[] { "Des ruines droit devant. Beaucoup trop de cachettes.", "Ce temple a connu des jours meilleurs." },
            ["site.RuinedTemple#scholar"] = new[] { "Ce temple est à l'abandon depuis des siècles. Regardez où vous tirez !" },
            ["site.Temple"] = new[] { "Un temple goa'uld. Personne ne bâtit ça pour y habiter seul.", "De l'or partout. Ils n'ont peur de rien." },
            ["site.Temple#jaffa"] = new[] { "Un lieu de culte pour un faux dieu. Finissons-en." },
            ["site.JaffaCamp"] = new[] { "Un camp jaffa, palissade et braseros. Ils sont chez eux.", "Une palissade. Il y a toujours deux entrées." },
            ["site.JaffaCamp#jaffa"] = new[] { "Un camp de guerre. Je sais comment ils placent leurs sentinelles." },
            ["site.EarthOutpost"] = new[] { "Un de nos avant-postes. Ils se sont installés chez nous.", "Sacs de sable et préfabriqués : on dirait la maison." },
            ["site.Trust"] = new[] { "Des préfabriqués, une clôture, aucun drapeau. C'est bien eux.", "Le même matériel que chez nous. Volé chez nous." },
            ["site.Trust#jaffa"] = new[] { "Vos ennemis vous ressemblent. Je les reconnaîtrai à leurs armes." },
            ["site.CrashedShip"] = new[] { "Voilà l'épave. Prenons ce qui peut l'être.", "Elle fume encore. Il y a des survivants." },
            ["site.NaquadahMine"] = new[] { "Une mine de naquadah. Regardez où vous tirez, tout peut sauter.", "Une carrière. Celui qui tient le bord tient le fond." },
            ["site.NaquadahMine#scholar"] = new[] { "Du naquadah brut, des tonnes. Une étincelle, et la carrière s'envole." },
            ["site.NaquadahMine#jaffa"] = new[] { "J'ai vu des peuples entiers mourir dans des mines pareilles." },
            ["site.Pyramid"] = new[] { "Une pyramide. Bien sûr. Il va falloir monter.", "S'ils tiennent le sommet, ils nous verront venir." },
            ["site.Pyramid#scholar"] = new[] { "Une pyramide à degrés ! Un sanctuaire, tout en haut. Il faut que je voie ça." },
            ["site.Pyramid#jaffa"] = new[] { "Les grands vaisseaux se posent sur de telles pierres. Restons prudents." },
            ["site.Fortress"] = new[] { "Une forteresse. Par la porte, ou à l'explosif ?", "Des tours aux angles. Baissez la tête." },
            ["site.Fortress#jaffa"] = new[] { "Ces murs protègent un seigneur. Il y a toujours une poterne." },
            ["arrival.Base"] = new[] { "C'est chez nous ici. Personne ne passe.", "Tenez la salle ! Ils n'iront pas plus loin." },
            ["arrival.Base#jaffa"] = new[] { "Cette base est aussi la mienne. Qu'ils viennent." },

            // Rencontres : une fois par type d'ennemi et par mission. Certaines donnent un conseil.
            ["contact"] = new[] { "Contact ! Ennemis en vue.", "Je les vois. À couvert.", "On a de la compagnie." },
            ["contact#scholar"] = new[] { "Euh… il y a du monde, là-bas.", "Je les vois. Ils sont armés, évidemment." },
            ["contact#jaffa"] = new[] { "Des Jaffa. Je reconnais leur armure.", "L'ennemi est devant nous." },
            ["contact.hidden"] = new[] { "Contact. Personne ne tire, ils ne nous ont pas vus.", "Je les vois. Eux, non. Doucement…" },
            ["contact.hidden#jaffa"] = new[] { "Ils sont là, et ils ne savent rien. Choisissons le moment." },
            ["contact.elite"] = new[] { "Garde d'élite. Ceux-là ne ratent pas souvent." },
            ["contact.officier"] = new[] { "Celui-là donne les ordres. Sans lui, ils tireront moins bien." },
            ["contact.kull"] = new[] { "Un super-soldat ! Nos balles glissent sur son armure.", "Super-soldat ! Gardez vos distances et vos explosifs." },
            ["contact.unas"] = new[] { "Un Unas ! Ne le laissez pas approcher.", "C'est un Unas. Au corps à corps, on n'a aucune chance." },
            ["contact.goauld"] = new[] { "Un Goa'uld. Il faut d'abord user son bouclier." },
            ["contact.goauld#jaffa"] = new[] { "Un faux dieu. Il saigne comme les autres." },
            ["contact.montu"] = new[] { "C'est lui. C'est Montu. On le termine ici." },
            ["contact.montu#jaffa"] = new[] { "Montu. J'attends ce jour depuis longtemps." },
            ["contact.tireur"] = new[] { "Tireur d'élite ! S'il vous vise, changez de place.", "Un tireur d'élite. De près, il ne vaut plus rien." },
            ["contact.pretre"] = new[] { "Un prêtre… Ne le regardez pas dans les yeux.", "S'il prend l'un de nous, il faudra abattre ce prêtre." },
            ["contact.ashrak"] = new[] { "Un Ashrak ! Il était là depuis le début !", "Assassin ! Touchez-le, il ne pourra plus disparaître." },
            ["contact.infiltre"] = new[] { "C'était un piège ! Il a un symbiote !", "Un Goa'uld parmi les villageois. J'aurais dû m'en douter." },
            ["contact.agent"] = new[] { "Des humains. Le Trust. Ils ont nos armes et nos méthodes.", "Agents du Trust. Ceux-là savent se mettre à couvert." },
            ["contact.agent#jaffa"] = new[] { "Des Tau'ri, contre des Tau'ri. Je ne comprendrai jamais." },
            ["contact.commando"] = new[] { "Un commando ! Il va nous clouer sur place.", "Ancien des forces spéciales. Prenez-le de côté." },
            ["contact.cellule"] = new[] { "C'est lui qui commande. Vivant, il nous serait utile." },
            ["contact.directeur"] = new[] { "Le directeur… Vous avez vu ses yeux ? Un Goa'uld !", "Il a un bouclier. Il n'a jamais été des nôtres." },
            ["contact.canon"] = new[] { "Un canon de défense. On passe hors de sa vue, ou on le pirate." },
            ["contact.canon#scholar"] = new[] { "Un canon ! Amenez-moi à côté, et il tirera pour nous." },
            ["contact.replicateur"] = new[] { "Des Réplicateurs ! Des balles, seulement des balles !", "Réplicateurs ! L'énergie ne leur fait rien." },
            ["contact.replicateur#jaffa"] = new[] { "Ma lance ne peut rien contre ces machines." },
            ["contact.mere"] = new[] { "La grosse en fabrique d'autres. C'est elle qu'il faut détruire." },

            // L'approche discrète se termine.
            ["spotted"] = new[] { "On est repérés !", "Ils nous ont vus ! À couvert !", "Fini la discrétion." },
            ["spotted#jaffa"] = new[] { "Ils savent que nous sommes là. Au combat !" },
            ["ambush"] = new[] { "Maintenant ! Feu !", "On les tient. Allez-y !" },
            ["ambush#jaffa"] = new[] { "Jaffa, kree !" },

            // Tirs.
            ["kill"] = new[] { "Cible neutralisée.", "Un de moins.", "C'est réglé.", "Au suivant.", "Cible à terre, je couvre." },
            ["kill#scholar"] = new[] { "Je l'ai eu ? Je l'ai eu !", "Et dire que je voulais enseigner.", "Il ne se relèvera pas. Je crois." },
            ["kill#jaffa"] = new[] { "Il est tombé en guerrier.", "Il servait un faux dieu.", "Un ennemi de moins sur notre route." },
            ["kill.human"] = new[] { "Il avait notre uniforme, autrefois.", "Un de moins. Je n'aime pas ça.", "Un des leurs est tombé. Continuez." },
            ["miss"] = new[] { "Impossible ! Je l'avais dans le viseur !", "Comment j'ai pu rater ça ?", "Ne dites rien. Pas un mot." },
            ["miss#scholar"] = new[] { "Statistiquement, ça ne devait pas arriver.", "Le calcul était pourtant bon !" },
            ["miss#jaffa"] = new[] { "Mon bras a failli. Cela n'arrivera plus." },
            ["lucky"] = new[] { "Je n'y croyais pas moi-même !", "Un tir pareil, ça se raconte." },
            ["lucky#jaffa"] = new[] { "La chance n'y est pour rien." },
            ["empty"] = new[] { "Chargeur vide ! Couvrez-moi.", "Plus de munitions, je recharge dès que possible." },

            // Coups reçus.
            ["hurt"] = new[] { "Ça va ! Rien de cassé.", "J'ai pris un tir, je tiens debout.", "Il en faut plus que ça." },
            ["hurt#scholar"] = new[] { "Aïe ! Ça n'était pas dans le contrat !", "Ça brûle… Non, ça va. Continuez." },
            ["hurt#jaffa"] = new[] { "Une égratignure.", "Mon symbiote en a vu d'autres." },
            ["hurt.badly"] = new[] { "Je ne tiendrai pas un tir de plus…", "Il me faut des soins, et vite !" },
            ["hurt.badly#jaffa"] = new[] { "Si je tombe, continuez sans moi." },
            ["shaken"] = new[] { "On va tous y rester !", "Je… Je n'arrive plus à viser.", "Il faut partir d'ici !" },
            ["shaken#jaffa"] = new[] { "Le doute me gagne. Laissez-moi un instant." },

            // Sommation (étape 139) : la réponse de l'ennemi, dite par celui qui a parlé.
            ["surrender"] = new[] { "Il dépose son arme. On l'emmène.", "Bon choix. Les mains en l'air, et on rentre." },
            ["surrender#scholar"] = new[] { "Il m'a écouté ! J'ai dû bien prononcer.", "Il se rend. Les mots servent aussi, vous voyez ?" },
            ["surrender#jaffa"] = new[] { "Il a choisi la liberté. Traitez-le avec honneur.", "Son dieu l'a abandonné. Pas nous." },
            ["refused"] = new[] { "Il ne veut rien entendre. Tant pis pour lui.", "C'est non. On continue à l'ancienne." },
            ["refused#scholar"] = new[] { "Je crois qu'il a dit non. Et quelque chose sur ma mère." },
            ["refused#jaffa"] = new[] { "Il croit encore à son faux dieu. Qu'il meure debout." },

            // Habitants cachés (étape 149) : dit par le plus proche.
            ["inhabitant"] = new[] { "Civil en vue. On baisse les armes, et on va lui parler.", "Il y a quelqu'un, là. Un habitant. Il se cache." },
            ["inhabitant#scholar"] = new[] { "Un villageois ! Il a peur de nous. Laissez-moi lui parler.", "Doucement. Il connaît sûrement le coin mieux que nous." },
            ["inhabitant#jaffa"] = new[] { "Il tremble en voyant ma marque. Que l'un de vous s'avance.", "Un homme libre qui se cache dans sa maison. Quelle honte." },
            ["miner"] = new[] { "Un mineur, encore au travail. On ne le laisse pas ici.", "Des captifs. Ils les font creuser jusqu'à l'épuisement." },
            ["miner#scholar"] = new[] { "Un esclave… Il creuse pour un dieu qui n'en est pas un.", "Regardez ses mains. Il est là depuis des années." },
            ["miner#jaffa"] = new[] { "J'ai gardé une mine comme celle-ci. Aujourd'hui, je l'ouvre.", "Lève-toi, mineur. Tes chaînes tombent aujourd'hui." },

            // Vortex de la porte (étape 142) : dit par celui qui a composé l'adresse.
            ["vortex"] = new[] { "Porte ouverte. Et la place est nette.", "Le vortex a fait le ménage.", "Rappel : ne jamais se tenir devant l'anneau." },
            ["vortex#scholar"] = new[] { "Un vortex instable. Fascinant. Et définitif.", "Il ne reste rien. Pas même un bouton." },
            ["vortex#jaffa"] = new[] { "Le chappa'ai l'a pris. Il connaissait pourtant le danger.", "Même un Jaffa novice sait où ne pas se tenir." },

            // Camarades.
            ["down"] = new[] { "{0} est à terre !", "{0} ne se relève pas ! Il faut y aller !", "Couvrez-moi, je vais chercher {0} !" },
            ["down#jaffa"] = new[] { "{0} est à terre. Nous ne partirons pas sans ramener tout le monde." },
            ["dead"] = new[] { "{0}… Non !", "On a perdu {0}.", "{0} ne répond plus. C'est fini." },
            ["dead#jaffa"] = new[] { "Repose en paix, {0}. Nous finirons ce combat." },
            ["dead.vehicle"] = new[] { "Le M.A.L.P. est détruit. Ça va coûter cher.", "On a perdu l'engin !" },
            ["rescued"] = new[] { "Merci. Je te revaudrai ça.", "J'ai cru que c'était la fin. Merci.", "Toujours là. Où est mon arme ?" },
            ["rescued#jaffa"] = new[] { "Je te dois la vie. Je ne l'oublierai pas." },
            ["freed"] = new[] { "Vous en avez mis du temps !", "Je savais que vous viendriez.", "Donnez-moi une arme, et rentrons." },
            ["aimed"] = new[] { "Un point rouge… sur moi. Je ne reste pas là !", "On me vise de loin. Il me faut un mur, et vite." },
            ["aimed#scholar"] = new[] { "Il y a un point rouge sur mon gilet. C'est mauvais signe, non ?" },
            ["aimed#jaffa"] = new[] { "Un tireur me tient dans sa ligne. Il ne tirera pas deux fois." },
            ["nishta"] = new[] { "{0} nous tire dessus ! C'est le Nish'ta !", "{0} est sous leur emprise. Ne tirez pas, il faut un choc !" },

            // Le combat change.
            ["rings"] = new[] { "Les anneaux s'activent ! Ils envoient du renfort.", "Du renfort arrive par les anneaux !" },
            ["gate"] = new[] { "La porte s'ouvre ! Éloignez-vous de l'anneau !" },
            ["glider"] = new[] { "Planeur ! Sortez de la zone rouge !", "Un planeur de la mort ! Dispersez-vous !" },
            ["leave.rings"] = new[] { "Il est passé. À notre tour de prendre les anneaux.", "Colis livré. On prend les anneaux, nous aussi." },
            ["leave"] = new[] { "On n'a plus rien à faire ici. À la porte !", "On décroche. Tout le monde à la porte." },
            ["leave#jaffa"] = new[] { "Notre tâche est finie. Regagnons la porte." },
        };

        internal static IEnumerable<KeyValuePair<string, string[]>> All => Lines;

        public static bool Has(string key) => key != null && Lines.ContainsKey(key);

        /// <summary>Phrases de ce moment pour cette voix (celles de tous si la voix n'a pas les siennes) ; null si le moment n'existe pas.</summary>
        public static string[] Get(string key, SquadVoice voice)
        {
            if (key == null)
            {
                return null;
            }
            string suffix = voice == SquadVoice.Scholar ? "#scholar" : voice == SquadVoice.Jaffa ? "#jaffa" : null;
            return suffix != null && Lines.TryGetValue(key + suffix, out string[] own) ? own
                : Lines.TryGetValue(key, out string[] common) ? common : null;
        }
    }
}
