using System;
using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>Types de salles de la base.</summary>
    public enum RoomType
    {
        Barracks = 0,
        Armory = 1,
        Infirmary = 2,
        Generator = 3,
        GateRoom = 4,
        CommandCenter = 5,
        /// <summary>Super-ordinateur (étape 35) : calcule de nouvelles adresses de la porte.</summary>
        Supercomputer = 6,
        /// <summary>Laboratoire (étape 46) : recherches sur les matériaux et les armes ennemis.</summary>
        Laboratory = 7,
        /// <summary>Centre d'entraînement (étape 46) : programmes pour toute l'équipe (équipes plus grandes…).</summary>
        TrainingCenter = 8,
        /// <summary>Atelier (étape 47) : fabrication d'équipement avec les matériaux récupérés.</summary>
        Workshop = 9,
        /// <summary>Poste de sécurité (étape 72) : gardes en plus et commande de l'iris quand la base est attaquée.</summary>
        SecurityPost = 10
    }

    /// <summary>
    /// Fiche d'un type de salle (Assets/Data/Rooms/), modifiable dans l'Inspector : nom, rôle, capacité, énergie,
    /// couleur du sol et intérieur 3D. La taille de la salle (en emplacements) est fixée par BaseLayout.
    /// </summary>
    [CreateAssetMenu(fileName = "Room_New", menuName = "Door to Heaven/Salle de la base")]
    public sealed class RoomData : ScriptableObject
    {
        [SerializeField] private RoomType type;
        [SerializeField] private string displayName = "Salle";
        [Tooltip("Rôle de la salle, affiché dans sa fiche.")]
        [SerializeField, TextArea] private string description = string.Empty;
        [Tooltip("Capacité (lits de la caserne, lits de l'infirmerie…). 0 : pas de capacité affichée.")]
        [SerializeField, Min(0)] private int capacity;
        [Tooltip("Ce que la capacité compte (« lits »…).")]
        [SerializeField] private string capacityLabel = string.Empty;
        [Tooltip("Énergie : positive si la salle en produit (générateur), négative si elle en consomme.")]
        [SerializeField] private int energy;
        [Header("Construction")]
        [Tooltip("Prix de construction, en dollars (sur des emplacements déjà creusés).")]
        [SerializeField, Min(0)] private long buildCost;
        [Tooltip("Durée de construction, en jours.")]
        [SerializeField, Min(0)] private int buildDays;
        [Tooltip("Entretien payé à chaque bilan mensuel, en dollars (salle construite, même désactivée).")]
        [SerializeField, Min(0)] private long upkeep;

        [Header("Présentation")]
        [Tooltip("Couleur du sol de la salle.")]
        [SerializeField] private Color floorColor = Color.gray;
        [Tooltip("Intérieur de la salle (prefab posé par BaseView, origine au coin de la salle).")]
        [SerializeField] private GameObject interiorPrefab;

        public RoomType Type => type;
        public string DisplayName => displayName;
        public string Description => description;
        public int Capacity => capacity;
        public string CapacityLabel => capacityLabel;
        public int Energy => energy;
        public Color FloorColor => floorColor;
        public GameObject InteriorPrefab => interiorPrefab;
        public long BuildCost => buildCost;
        public int BuildDays => buildDays;
        public long Upkeep => upkeep;
        public bool IsUnique => BaseLayout.IsUnique(type);
        public Vector2Int Size => BaseLayout.GetRoomSize(type);

        /// <summary>Réglages appliqués par les outils d'éditeur (création automatique des salles).</summary>
        public void Configure(RoomType roomType, string roomName, string roomDescription, int roomCapacity, string roomCapacityLabel,
            int roomEnergy, Color color, GameObject interior)
        {
            type = roomType;
            displayName = roomName;
            description = roomDescription;
            capacity = Mathf.Max(0, roomCapacity);
            capacityLabel = roomCapacityLabel;
            energy = roomEnergy;
            floorColor = color;
            interiorPrefab = interior;
        }

        public void SetInteriorPrefab(GameObject interior)
        {
            interiorPrefab = interior;
        }

        /// <summary>Outils d'éditeur et tests : entretien mensuel.</summary>
        public void SetUpkeep(long monthlyUpkeep)
        {
            upkeep = Math.Max(0, monthlyUpkeep);
        }

        /// <summary>Outils d'éditeur et tests : prix et durée de construction.</summary>
        public void SetConstruction(long cost, int days)
        {
            buildCost = Math.Max(0, cost);
            buildDays = Math.Max(0, days);
        }
    }
}
