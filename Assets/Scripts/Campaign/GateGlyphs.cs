using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace DoorToHeaven.Campaign
{
    /// <summary>Résultat de la vérification d'une adresse de porte.</summary>
    public enum GateAddressCheck
    {
        Ok,
        /// <summary>Une adresse compte 6 symboles (le 7e, le point d'origine, est ajouté à la composition).</summary>
        WrongLength,
        /// <summary>Numéro de symbole hors de 1 à 39.</summary>
        InvalidGlyph,
        /// <summary>Le point d'origine de la Terre ne fait pas partie d'une destination.</summary>
        OriginInAddress,
        /// <summary>Le même symbole deux fois.</summary>
        DuplicateGlyph
    }

    /// <summary>
    /// Les 39 symboles de la porte des étoiles de la Voie lactée (étape 32, validé le 2026-12-23), numérotés comme dans la série :
    /// le 1 est le point d'origine de la Terre, les autres sont des constellations. Une adresse compte 6 symboles de destination ;
    /// la composition ajoute le point d'origine en 7e position. Le joueur ne compose pas lui-même : il choisit une destination.
    /// </summary>
    public static class GateGlyphs
    {
        public const int Count = 39;
        public const int PointOfOrigin = 1;
        public const int AddressLength = 6;

        private static readonly Regex DesignationPattern = new Regex(@"^G\d[A-Z]-\d{3}$");

        // Index 0 inutilisé : les symboles sont numérotés de 1 à 39.
        private static readonly string[] Names =
        {
            string.Empty,
            "Terre", "Coupe", "Vierge", "Bouvier", "Centaure", "Balance", "Tête du Serpent", "Règle", "Scorpion", "Couronne australe",
            "Écu de Sobieski", "Sagittaire", "Aigle", "Microscope", "Capricorne", "Poisson austral", "Petit Cheval", "Verseau", "Pégase", "Sculpteur",
            "Poissons", "Andromède", "Triangle", "Bélier", "Persée", "Baleine", "Taureau", "Cocher", "Éridan", "Orion",
            "Petit Chien", "Licorne", "Gémeaux", "Hydre", "Lynx", "Cancer", "Sextant", "Petit Lion", "Lion"
        };

        public static bool IsValid(int glyph) => glyph >= 1 && glyph <= Count;

        /// <summary>Nom du symbole (« Orion ») ; « ? » pour un numéro invalide.</summary>
        public static string GetName(int glyph) => IsValid(glyph) ? Names[glyph] : "?";

        /// <summary>Vérifie une adresse de destination : 6 symboles différents, sans le point d'origine.</summary>
        public static GateAddressCheck CheckAddress(IReadOnlyList<int> address)
        {
            if (address == null || address.Count != AddressLength)
            {
                return GateAddressCheck.WrongLength;
            }
            for (int i = 0; i < address.Count; i++)
            {
                if (!IsValid(address[i]))
                {
                    return GateAddressCheck.InvalidGlyph;
                }
                if (address[i] == PointOfOrigin)
                {
                    return GateAddressCheck.OriginInAddress;
                }
                for (int j = 0; j < i; j++)
                {
                    if (address[j] == address[i])
                    {
                        return GateAddressCheck.DuplicateGlyph;
                    }
                }
            }
            return GateAddressCheck.Ok;
        }

        /// <summary>Les 7 symboles composés : les 6 de la destination, puis le point d'origine.</summary>
        public static void GetDialSequence(IReadOnlyList<int> address, List<int> result)
        {
            result.Clear();
            if (address != null)
            {
                result.AddRange(address);
            }
            result.Add(PointOfOrigin);
        }

        /// <summary>« Orion · Sagittaire · … · Terre » (avec le point d'origine).</summary>
        public static string FormatDialSequence(IReadOnlyList<int> address)
        {
            var builder = new StringBuilder();
            if (address != null)
            {
                foreach (int glyph in address)
                {
                    builder.Append(GetName(glyph)).Append(" · ");
                }
            }
            return builder.Append(GetName(PointOfOrigin)).ToString();
        }

        /// <summary>Désignation d'une planète, sur le modèle de la série avec un G : « G3X-219 ».</summary>
        public static bool IsValidDesignation(string designation)
        {
            return !string.IsNullOrEmpty(designation) && DesignationPattern.IsMatch(designation);
        }

        public static string FormatCheck(GateAddressCheck check)
        {
            switch (check)
            {
                case GateAddressCheck.Ok: return string.Empty;
                case GateAddressCheck.WrongLength: return "Une adresse compte 6 symboles.";
                case GateAddressCheck.InvalidGlyph: return "Symbole inconnu (de 1 à 39).";
                case GateAddressCheck.OriginInAddress: return "Le point d'origine est ajouté à la composition, pas dans l'adresse.";
                case GateAddressCheck.DuplicateGlyph: return "Le même symbole deux fois.";
                default: return check.ToString();
            }
        }
    }
}
