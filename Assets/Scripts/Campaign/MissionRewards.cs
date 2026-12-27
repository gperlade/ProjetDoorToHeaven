using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;

namespace DoorToHeaven.Campaign
{
    /// <summary>Réglages des récompenses d'objectif (étape 40d), créés par CampaignSettings.RewardRules.</summary>
    public sealed class MissionRewardRules
    {
        public static readonly MissionRewardRules Default = new MissionRewardRules(40000, 50000, 3);

        public MissionRewardRules(long recoveryMoney, long sabotageMoney, int sabotageConfidence, long captureMoney = 60000, int captureConfidence = 3,
            long garrisonMoney = 40000)
        {
            GarrisonMoney = garrisonMoney;
            CaptureMoney = captureMoney;
            CaptureConfidence = captureConfidence;
            RecoveryMoney = recoveryMoney;
            SabotageMoney = sabotageMoney;
            SabotageConfidence = sabotageConfidence;
        }

        /// <summary>Prime de recherche pour un artefact rapporté (en plus de l'adresse qu'il contient).</summary>
        public long RecoveryMoney { get; }
        /// <summary>Prime pour un générateur détruit, et confiance en plus de celle d'une victoire.</summary>
        public long SabotageMoney { get; }
        public int SabotageConfidence { get; }
        /// <summary>Chef ennemi ramené vivant (étape 81) : prime et confiance. Éliminé : la moitié de la prime, sans la confiance.</summary>
        public long CaptureMoney { get; }
        public int CaptureConfidence { get; }
        /// <summary>Prime en plus pour une victoire contre une garnison renforcée (étape 93).</summary>
        public long GarrisonMoney { get; }
        /// <summary>Prime pour un émissaire conduit aux anneaux (étape 154), en plus des points d'alliance ou du traité.</summary>
        public long EscortMoney { get; set; } = 60000;
        /// <summary>Ce que rapporte chaque dalle des Anciens déchiffrée (étape 125).</summary>
        public StudySettings Study { get; set; } = new StudySettings();
    }

    /// <summary>Prisonnier sauvé (étape 40d) : il rejoint la base.</summary>
    [Serializable]
    public sealed class RescuedPrisoner
    {
        public string name = string.Empty;
        /// <summary>Soldat de la base capturé plus tôt (étape 63) : CampaignCaptivity le ramène. 0 : un inconnu, qui rejoint la base.</summary>
        public int soldierId;
        public string classId = string.Empty;
        public string nationality = string.Empty;
        public string formerGod = string.Empty;

        /// <summary>JsonUtility recrée un objet vide à la place de null.</summary>
        public bool IsValid => !string.IsNullOrEmpty(name);
    }

    /// <summary>
    /// Récompenses d'une mission réussie selon son type (étape 40d, logique pure testée) :
    /// récupération — une nouvelle adresse de la porte et une prime ; sauvetage — le prisonnier devient un soldat de la base ;
    /// sabotage — une prime et plus de confiance ; capture (étape 81) — une prime, plus forte si le chef est vivant ; exploration (étape 125) — une
    /// prime et du travail offert au laboratoire par dalle. L'élimination garde les armes récupérées sur les ennemis (étape 38).
    /// </summary>
    public static class MissionRewards
    {
        public static void Apply(CampaignState state, MissionReport report, MissionRewardRules rules, DiscoveryRules discovery, Random random = null)
        {
            if (state == null || report == null)
            {
                return;
            }
            rules ??= MissionRewardRules.Default;
            if (report.missionType == MissionType.Study)
            {
                ApplyStudy(state, report, rules.Study);
            }
            if (!report.victory)
            {
                return;
            }
            switch (report.missionType)
            {
                case MissionType.Recovery:
                    report.rewardMoney = rules.RecoveryMoney;
                    if (discovery != null)
                    {
                        DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, discovery, random);
                        state.discoveredAddresses ??= new List<DiscoveredAddress>();
                        state.discoveredAddresses.Add(address);
                        report.rewardAddress = address.designation;
                    }
                    break;
                case MissionType.Rescue:
                    if (report.rescued != null && report.rescued.IsValid && report.rescued.soldierId == 0)
                    {
                        CampaignRules.AddSoldier(state, report.rescued.name, report.rescued.classId, report.rescued.nationality,
                            report.rescued.formerGod);
                    }
                    break;
                case MissionType.Sabotage:
                    report.rewardMoney = rules.SabotageMoney;
                    state.confidence = Math.Clamp(state.confidence + rules.SabotageConfidence, 0, 100);
                    break;
                case MissionType.Capture:
                    report.rewardMoney = report.leaderCaptured ? rules.CaptureMoney : rules.CaptureMoney / 2;
                    if (report.leaderCaptured)
                    {
                        state.confidence = Math.Clamp(state.confidence + rules.CaptureConfidence, 0, 100);
                    }
                    break;
            }
            if (report.missionType == MissionType.Escort)
            {
                report.rewardMoney = rules.EscortMoney;
            }
            report.conditionMoney = report.condition == MissionCondition.Garrison ? rules.GarrisonMoney : 0;
            state.budget += report.conditionMoney + (report.missionType == MissionType.Study ? 0 : report.rewardMoney);
        }

        /// <summary>
        /// Exploration (étape 125) : chaque dalle déchiffrée est payée et fait avancer le laboratoire, même après un repli, tant que quelqu'un est
        /// rentré pour raconter ce qu'il a lu.
        /// </summary>
        private static void ApplyStudy(CampaignState state, MissionReport report, StudySettings study)
        {
            if (study == null || report.slabsRead <= 0 || report.endReason == MissionEndReason.SquadLost)
            {
                return;
            }
            report.rewardMoney = (long)report.slabsRead * study.moneyPerSlab;
            report.studyDays = report.slabsRead * study.labDaysPerSlab;
            state.budget += report.rewardMoney;
            state.studyPoints += report.studyDays * BaseManagement.BaseConstruction.HoursPerDay * CampaignResearch.PointsPerHour;
        }

        /// <summary>« Garnison renforcée vaincue : prime de 40 000 $ » (étape 93) ; vide sans prime.</summary>
        public static string FormatCondition(MissionReport report)
        {
            return report != null && report.conditionMoney > 0
                ? $"{MissionConditionRules.GetName(report.condition)} vaincue : prime de {CampaignRules.FormatBudget(report.conditionMoney)}" : string.Empty;
        }

        /// <summary>Ligne du rapport : « Artefact rapporté : adresse G4K-731, prime de 40 000 $ ». Vide sans récompense d'objectif.</summary>
        public static string Format(MissionReport report)
        {
            if (report != null && report.missionType == MissionType.Study && report.rewardMoney + report.studyDays > 0)
            {
                return StudyRules.FormatReport(report.slabsRead, report.rewardMoney, report.studyDays); // même après un repli
            }
            if (report == null || !report.victory)
            {
                return string.Empty;
            }
            string money = report.rewardMoney > 0 ? $"prime de {CampaignRules.FormatBudget(report.rewardMoney)}" : string.Empty;
            switch (report.missionType)
            {
                case MissionType.Recovery:
                    string address = string.IsNullOrEmpty(report.rewardAddress) ? string.Empty : $"adresse {report.rewardAddress}";
                    return "Artefact étudié : " + string.Join(", ", Array.FindAll(new[] { address, money }, part => part.Length > 0));
                case MissionType.Rescue:
                    return report.rescued != null && report.rescued.IsValid && report.rescued.soldierId == 0 ? $"{report.rescued.name} rejoint la base." : string.Empty;
                case MissionType.Sabotage:
                    return money.Length > 0 ? "Générateur détruit : " + money : string.Empty;
                case MissionType.Capture:
                    return money.Length == 0 ? string.Empty : (report.leaderCaptured ? "Chef ennemi capturé : " : "Chef ennemi éliminé : ") + money;
                case MissionType.Escort:
                    return (string.IsNullOrEmpty(report.envoyName) ? "Émissaire" : report.envoyName) + " en sûreté" + (money.Length > 0 ? " : " + money : string.Empty);
                default:
                    return string.Empty;
            }
        }
    }
}
