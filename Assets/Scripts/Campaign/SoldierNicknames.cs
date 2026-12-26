using System;
using System.Collections.Generic;
using System.Text;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Surnoms des soldats (étape 61), comme dans XCOM : gagné au grade de Sergent (Maître d'armes pour un Jaffa), tiré selon la classe.
    /// Le joueur peut le changer ou l'enlever avec RENOMMER, en l'écrivant entre guillemets : Ren "Faucon" Nakamura.
    /// </summary>
    public static class SoldierNicknames
    {
        /// <summary>Grade auquel le surnom est gagné (0 = premier grade).</summary>
        public const int EarnRank = 3;
        public const int MaxLength = 14;

        private const string QuoteCharacters = "\"“”«»";
        private static readonly Random SharedRandom = new Random();

        private static readonly string[] AnyClass =
        {
            "Faucon", "Lynx", "Renard", "Corbeau", "Fantôme", "Éclair", "Orage", "Comète", "Météore", "Radar", "Zénith", "Mistral",
            "Phénix", "Domino", "Boomerang", "Cactus", "Silence", "Chance", "Écho", "Horizon"
        };

        private static readonly Dictionary<string, string[]> ByClass = new Dictionary<string, string[]>
        {
            { "Class_Soldat", new[] { "Rempart", "Bélier", "Tonnerre", "Rafale", "Muraille", "Grizzly", "Acier", "Obus" } },
            { "Class_Scientifique", new[] { "Neutrino", "Isotope", "Eurêka", "Volt", "Éprouvette", "Quanta", "Fusible", "Pixel" } },
            { "Class_Archeologue", new[] { "Boussole", "Papyrus", "Sphinx", "Rosette", "Relique", "Parchemin", "Pyramide", "Fossile" } },
            { "Class_Jaffa", new[] { "Lame", "Griffe", "Scorpion", "Foudre", "Cobra", "Braise", "Vieux Sage", "Sentinelle" } }
        };

        /// <summary>« Ren « Faucon » Nakamura », « Kel'dan « Lame » » ; le nom seul sans surnom.</summary>
        public static string Format(string name, string nickname)
        {
            return Insert(name, string.IsNullOrEmpty(nickname) ? null : $"« {nickname} »");
        }

        /// <summary>Texte à modifier dans la fenêtre RENOMMER : guillemets simples à taper.</summary>
        public static string FormatForInput(string name, string nickname)
        {
            return Insert(name, string.IsNullOrEmpty(nickname) ? null : $"\"{nickname}\"");
        }

        private static string Insert(string name, string quoted)
        {
            if (quoted == null)
            {
                return name;
            }
            int space = string.IsNullOrEmpty(name) ? -1 : name.LastIndexOf(' ');
            return space < 0 ? $"{name} {quoted}" : $"{name.Substring(0, space)} {quoted} {name.Substring(space + 1)}";
        }

        /// <summary>Sépare le nom et le surnom écrits par le joueur. Sans deux guillemets, il n'y a pas de surnom.</summary>
        public static void Split(string text, out string name, out string nickname)
        {
            nickname = string.Empty;
            text ??= string.Empty;
            int first = text.IndexOfAny(QuoteCharacters.ToCharArray());
            int last = text.LastIndexOfAny(QuoteCharacters.ToCharArray());
            if (first >= 0 && last > first)
            {
                nickname = Clean(text.Substring(first + 1, last - first - 1), MaxLength);
                text = text.Substring(0, first) + " " + text.Substring(last + 1);
            }
            name = Clean(text, CampaignRecruitment.MaxNameLength);
        }

        private static string Clean(string text, int maxLength)
        {
            var builder = new StringBuilder(text.Length);
            foreach (char character in text)
            {
                // Pas de guillemets dans un nom, ni de chevrons : ils changeraient la mise en forme des textes du jeu.
                if (QuoteCharacters.IndexOf(character) < 0 && character != '<' && character != '>')
                {
                    builder.Append(character);
                }
            }
            string clean = string.Join(" ", builder.ToString().Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            return clean.Length > maxLength ? clean.Substring(0, maxLength).TrimEnd() : clean;
        }

        /// <summary>
        /// Donne un surnom à chaque soldat vivant qui vient de le mériter. Une seule fois par soldat : un surnom enlevé par le joueur
        /// ne revient pas. results : bilans des soldats de la mission, où le nouveau surnom est noté pour le rapport.
        /// </summary>
        public static void GiveEarned(CampaignState state, Random random = null, IReadOnlyList<SoldierMissionResult> results = null)
        {
            if (state?.soldiers == null)
            {
                return;
            }
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (!soldier.IsAlive || soldier.nicknameGiven || soldier.rank < EarnRank)
                {
                    continue;
                }
                soldier.nicknameGiven = true;
                if (!string.IsNullOrEmpty(soldier.nickname))
                {
                    continue; // déjà choisi par le joueur
                }
                soldier.nickname = Draw(state, soldier.classId, random ?? SharedRandom);
                for (int i = 0; results != null && i < results.Count; i++)
                {
                    if (results[i].soldierId == soldier.id)
                    {
                        results[i].nickname = soldier.nickname;
                    }
                }
            }
        }

        /// <summary>Surnom au hasard, jamais déjà porté dans cette campagne (vide si tous le sont).</summary>
        internal static string Draw(CampaignState state, string classId, Random random)
        {
            var possible = new List<string>(AnyClass);
            if (classId != null && ByClass.TryGetValue(classId, out string[] own))
            {
                // Deux fois plus de chances pour ceux de la classe.
                possible.AddRange(own);
                possible.AddRange(own);
            }
            possible.RemoveAll(candidate => state.soldiers.Exists(soldier => soldier.nickname == candidate));
            return possible.Count > 0 ? possible[random.Next(possible.Count)] : string.Empty;
        }

        /// <summary>Tous les surnoms du jeu (pour les tests).</summary>
        internal static IEnumerable<string> All()
        {
            foreach (string nickname in AnyClass)
            {
                yield return nickname;
            }
            foreach (string[] list in ByClass.Values)
            {
                foreach (string nickname in list)
                {
                    yield return nickname;
                }
            }
        }
    }
}
