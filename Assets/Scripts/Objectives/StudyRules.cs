using System;
using DoorToHeaven.Campaign;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>Réglages de la mission d'exploration (étape 125), dans CampaignSettings.</summary>
    [Serializable]
    public sealed class StudySettings
    {
        [Tooltip("Prime par dalle déchiffrée, en dollars.")]
        [Min(0)] public int moneyPerSlab = 15000;
        [Tooltip("Jours de travail offerts au laboratoire par dalle déchiffrée. Ils attendent un projet s'il n'y en a pas en cours.")]
        [Range(0, 10)] public int labDaysPerSlab = 2;
    }

    /// <summary>
    /// Mission d'exploration (étape 125), logique pure testée : trois dalles gravées par les Anciens, dispersées sur la carte. Deux suffisent, la
    /// troisième rapporte plus. Un Archéologue en déchiffre une en une action, un autre soldat en deux.
    /// </summary>
    public static class StudyRules
    {
        public const int SlabCount = 3;
        public const int Needed = 2;

        /// <summary>Travail demandé par une dalle, et travail fourni par une action.</summary>
        public const int WorkPerSlab = 2;
        public const int ExpertWork = 2;
        public const int OrdinaryWork = 1;

        /// <summary>Distance de marche entre l'arrivée et les deux dalles isolées (la première est dans le site), puis les écarts à garder, en cases.</summary>
        public static readonly Vector2Int[] Distances = { new Vector2Int(12, 26), new Vector2Int(22, 60) };
        public const int MinGap = 9;
        /// <summary>Écart accepté en dernier recours, sur une carte où la place manque.</summary>
        public const int SmallestGap = 5;

        /// <summary>Une carte trop petite pour trois dalles demande seulement celles qui existent.</summary>
        public static int GetNeeded(int slabs) => Math.Max(1, Math.Min(Needed, slabs));

        public static int GetWork(bool expert) => expert ? ExpertWork : OrdinaryWork;

        /// <summary>« DÉCHIFFRER LA DALLE », ou « ÉTUDIER LA DALLE (1/2) » pour un soldat qui n'est pas archéologue.</summary>
        public static string FormatAction(bool expert, int done)
        {
            return expert || done + OrdinaryWork >= WorkPerSlab ? "DÉCHIFFRER LA DALLE" : $"ÉTUDIER LA DALLE ({done + 1}/{WorkPerSlab})";
        }

        /// <summary>Repère au-dessus d'une dalle ; vide une fois déchiffrée.</summary>
        public static string FormatMarker(int done) => done >= WorkPerSlab ? string.Empty : done > 0 ? $"DALLE {done}/{WorkPerSlab}" : "DALLE";

        /// <summary>Consigne du panneau OBJECTIF.</summary>
        public static string FormatProgress(int read, int total)
        {
            int needed = GetNeeded(total);
            if (read >= total)
            {
                return "Toutes les dalles sont déchiffrées : rentrer par la porte.";
            }
            return read >= needed ? $"Dalles déchiffrées : {read} sur {total}. Rentrer par la porte, ou tenter la dernière."
                : $"Déchiffrer les dalles des Anciens : {read} sur {needed} ({total} sur la carte).";
        }

        /// <summary>Ligne du rapport de mission : « Dalles déchiffrées : 3. Prime de 45 000 $, 6 jours d'avance au laboratoire ».</summary>
        public static string FormatReport(int slabs, long money, int labDays)
        {
            if (slabs <= 0)
            {
                return string.Empty;
            }
            string text = $"Dalles déchiffrées : {slabs}. ";
            string bonus = money > 0 ? $"Prime de {CampaignRules.FormatBudget(money)}" : string.Empty;
            string days = labDays > 0 ? $"{labDays} jours d'avance au laboratoire" : string.Empty;
            return (text + bonus + (bonus.Length > 0 && days.Length > 0 ? ", " : string.Empty) + days).TrimEnd();
        }
    }
}
