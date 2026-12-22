using System;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Réglages d'une nouvelle campagne (Assets/Data/Campaign/CampaignSettings.asset), modifiables dans l'Inspector :
    /// budget et date de départ, soldats de départ, classes connues, noms des scènes, nombre d'emplacements de sauvegarde.
    /// </summary>
    [CreateAssetMenu(fileName = "CampaignSettings", menuName = "Door to Heaven/Réglages de campagne")]
    public sealed class CampaignSettings : ScriptableObject
    {
        /// <summary>Un soldat présent au début de la campagne.</summary>
        [Serializable]
        public struct StartingSoldier
        {
            public string name;
            public SoldierClassData soldierClass;

            public StartingSoldier(string soldierName, SoldierClassData classData)
            {
                name = soldierName;
                soldierClass = classData;
            }
        }

        [Header("Départ")]
        [Tooltip("Budget au début de la campagne, en dollars.")]
        [SerializeField, Min(0)] private long startingBudget = 1000000;
        [SerializeField, Range(2000, 2100)] private int startYear = 2027;
        [SerializeField, Range(1, 12)] private int startMonth = 1;
        [SerializeField, Range(1, 28)] private int startDay = 1;
        [Tooltip("Soldats présents au début de la campagne, dans l'ordre de la liste.")]
        [SerializeField] private StartingSoldier[] startingSoldiers = Array.Empty<StartingSoldier>();

        [Header("Données")]
        [Tooltip("Toutes les classes de soldats : une sauvegarde désigne une classe par le nom de son fichier.")]
        [SerializeField] private SoldierClassData[] classes = Array.Empty<SoldierClassData>();

        [Tooltip("Fiches des salles de la base (une par type).")]
        [SerializeField] private RoomData[] rooms = Array.Empty<RoomData>();

        [Header("Construction")]
        [Tooltip("Prix du creusement d'un emplacement de roche, en dollars.")]
        [SerializeField, Min(0)] private long digCost = 50000;
        [Tooltip("Durée du creusement, en jours.")]
        [SerializeField, Min(0)] private int digDays = 2;
        [Tooltip("Prix d'un couloir (sur un emplacement creusé), en dollars.")]
        [SerializeField, Min(0)] private long corridorCost = 25000;
        [Tooltip("Durée de construction d'un couloir, en jours.")]
        [SerializeField, Min(0)] private int corridorDays = 1;
        [Tooltip("Part du prix d'une salle rendue quand on la démolit, en pourcentage.")]
        [SerializeField, Range(0, 100)] private int demolishRefundPercent = 50;
        [Tooltip("Durée d'une démolition, en heures. Le remboursement est versé à la fin.")]
        [SerializeField, Min(0)] private int demolishHours = 6;

        [Header("Missions")]
        [Tooltip("Jours qui passent pendant une mission.")]
        [SerializeField, Min(0)] private int missionDurationDays = 1;
        [Tooltip("Nombre de soldats envoyés en mission (positions de départ de la carte CombatTest). Plus tard : choisi par le joueur.")]
        [SerializeField, Range(1, 9)] private int missionSquadSize = 4;

        [Header("Scènes (elles doivent être dans la liste de build)")]
        [SerializeField] private string mainMenuScene = "MainMenu";
        [SerializeField] private string baseScene = "Base";
        [SerializeField] private string missionScene = "CombatTest";

        [Header("Sauvegarde")]
        [SerializeField, Range(1, 9)] private int saveSlotCount = 3;

        public long StartingBudget => startingBudget;
        public int StartYear => startYear;
        public int StartMonth => startMonth;
        public int StartDay => startDay;
        public StartingSoldier[] StartingSoldiers => startingSoldiers;
        public int MissionDurationDays => missionDurationDays;
        public int MissionSquadSize => missionSquadSize;
        public string MainMenuScene => mainMenuScene;
        public string BaseScene => baseScene;
        public string MissionScene => missionScene;
        public int SaveSlotCount => saveSlotCount;
        public RoomData[] Rooms => rooms;

        /// <summary>Prix et durées du creusement et des couloirs, remboursement et durée des démolitions.</summary>
        public ConstructionPrices ConstructionPrices => new ConstructionPrices(
            digCost, digDays * BaseConstruction.HoursPerDay, corridorCost, corridorDays * BaseConstruction.HoursPerDay, demolishRefundPercent, demolishHours);

        /// <summary>Fiche d'un type de salle (null si elle manque).</summary>
        public RoomData FindRoom(RoomType type)
        {
            foreach (RoomData room in rooms)
            {
                if (room != null && room.Type == type)
                {
                    return room;
                }
            }
            return null;
        }

        /// <summary>Outils d'éditeur : fiches des salles.</summary>
        public void SetRooms(RoomData[] roomData)
        {
            rooms = roomData ?? Array.Empty<RoomData>();
        }

        /// <summary>Identifiant d'une classe dans les sauvegardes : le nom de son fichier de données.</summary>
        public static string GetClassId(SoldierClassData classData)
        {
            return classData != null ? classData.name : string.Empty;
        }

        /// <summary>Fichier de classe correspondant à un identifiant de sauvegarde (null s'il est inconnu).</summary>
        public SoldierClassData FindClass(string classId)
        {
            foreach (SoldierClassData classData in classes)
            {
                if (classData != null && classData.name == classId)
                {
                    return classData;
                }
            }
            foreach (StartingSoldier soldier in startingSoldiers)
            {
                if (soldier.soldierClass != null && soldier.soldierClass.name == classId)
                {
                    return soldier.soldierClass;
                }
            }
            return null;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (création automatique du fichier).</summary>
        public void Configure(long budget, int year, int month, int dayOfMonth, StartingSoldier[] soldiers, SoldierClassData[] knownClasses, int squadSize)
        {
            missionSquadSize = Mathf.Clamp(squadSize, 1, 9);
            startingBudget = Math.Max(0, budget);
            startYear = year;
            startMonth = month;
            startDay = dayOfMonth;
            startingSoldiers = soldiers ?? Array.Empty<StartingSoldier>();
            classes = knownClasses ?? Array.Empty<SoldierClassData>();
        }
    }
}
