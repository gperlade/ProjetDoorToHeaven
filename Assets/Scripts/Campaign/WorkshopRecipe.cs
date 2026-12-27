using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Une fabrication de l'atelier (étape 47, Assets/Data/Workshop/), modifiable dans l'Inspector : ce qui est produit
    /// (une arme, une armure ou un objet du catalogue de l'armurerie), le prix, les matériaux, la durée et les recherches demandées.
    /// Une sauvegarde la désigne par le nom de son fichier.
    /// </summary>
    [CreateAssetMenu(fileName = "Recipe_New", menuName = "Door to Heaven/Fabrication de l'atelier")]
    public sealed class WorkshopRecipe : ScriptableObject
    {
        [Header("Produit (un seul des quatre ; une arme, une armure ou un objet doit être au catalogue de l'armurerie)")]
        [SerializeField] private WeaponData weapon;
        [SerializeField] private ArmorData armor;
        [SerializeField] private ItemData item;
        [Tooltip("Véhicule qui part en mission avec l'équipe (étape 106) : sa fiche. Un seul à la fois, il ne va pas à l'armurerie.")]
        [SerializeField] private SoldierClassData vehicle;
        [Tooltip("Chasseur F-302 (étape 138) : il va au hangar de la base et sert à intercepter les al'kesh.")]
        [SerializeField] private bool fighter;
        [Tooltip("Étape de construction du Prométhée (étape 164) : 1 la coque, 2 les moteurs, 3 l'armement (0 : autre chose).")]
        [SerializeField, Range(0, 3)] private int shipStage;
        [Tooltip("Exemplaires fabriqués en une fois.")]
        [SerializeField, Min(1)] private int quantity = 1;
        [SerializeField, TextArea(2, 4)] private string description = string.Empty;

        [Header("Prix et durée")]
        [SerializeField, Min(0)] private long cost;
        [SerializeField, Min(0)] private int naquadah;
        [SerializeField, Min(0)] private int trinium;
        [Tooltip("Arme démontée pour la fabrication, prise dans le stock de l'armurerie (vide : aucune).")]
        [SerializeField] private WeaponData usedWeapon;
        [Tooltip("Durée en jours avec un seul atelier.")]
        [SerializeField, Min(1)] private int days = 3;

        [Header("Conditions")]
        [Tooltip("Recherches à terminer avant de pouvoir fabriquer.")]
        [SerializeField] private ResearchData[] requiredResearch = Array.Empty<ResearchData>();

        /// <summary>Identifiant dans les sauvegardes : le nom du fichier.</summary>
        public string Id => name;

        /// <summary>Identifiant du produit au catalogue de l'armurerie, ou de la fiche du véhicule (vide : fabrication mal remplie).</summary>
        public string ProductId => shipStage > 0 ? CampaignPrometheus.GetStageId(shipStage) : fighter ? CampaignAirspace.FighterId : ArmoryCatalog.GetId(weapon != null ? weapon : armor != null ? armor : item != null ? item : (UnityEngine.Object)vehicle);

        public string ProductName => weapon != null ? weapon.DisplayName : armor != null ? armor.DisplayName : item != null ? item.DisplayName
            : vehicle != null ? vehicle.DisplayName : fighter ? CampaignAirspace.FighterName : shipStage > 0 ? CampaignPrometheus.GetStageName(shipStage) : name;

        /// <summary>Fiche du véhicule fabriqué (null : autre chose).</summary>
        public SoldierClassData Vehicle => vehicle;
        public bool IsVehicle => vehicle != null;
        /// <summary>Chasseur F-302, pour le hangar (étape 138).</summary>
        public bool IsFighter => fighter;
        /// <summary>Étape du Prométhée (étape 164).</summary>
        public int ShipStage => shipStage;
        public bool IsShipStage => shipStage > 0;
        /// <summary>Où va le produit, pour les annonces : « M.A.L.P. armé (garage) ».</summary>
        public string DoneText => DisplayName + (IsVehicle ? " (garage)" : IsFighter ? " (hangar)" : IsShipStage ? " (terminé)" : " (armurerie)");

        /// <summary>« 2 × Grenade au naquadah », « Gilet au trinium ».</summary>
        public string DisplayName => quantity > 1 ? $"{quantity} × {ProductName}" : ProductName;
        public int Quantity => Mathf.Max(1, quantity);
        public string Description => description;
        public long Cost => cost;
        public int Naquadah => naquadah;
        public int Trinium => trinium;
        public WeaponData UsedWeapon => usedWeapon;
        public int Days => days;
        public IReadOnlyList<ResearchData> RequiredResearch => requiredResearch ?? Array.Empty<ResearchData>();

        /// <summary>Outils d'éditeur et tests : produit et texte.</summary>
        public void ConfigureProduct(ScriptableObject product, int count, string text)
        {
            weapon = product as WeaponData;
            armor = product as ArmorData;
            item = product as ItemData;
            vehicle = product as SoldierClassData;
            quantity = Mathf.Max(1, count);
            description = text ?? string.Empty;
        }

        /// <summary>Outils d'éditeur et tests : un chasseur F-302.</summary>
        public void ConfigureFighter(string text)
        {
            ConfigureProduct(null, 1, text);
            fighter = true;
        }

        /// <summary>Outils d'éditeur et tests : une étape du Prométhée.</summary>
        public void ConfigureShipStage(int stage, string text)
        {
            ConfigureProduct(null, 1, text);
            shipStage = Mathf.Clamp(stage, 1, CampaignPrometheus.Stages);
        }

        /// <summary>Outils d'éditeur et tests : prix, durée et conditions.</summary>
        public void ConfigureCost(long price, int naquadahCost, int triniumCost, WeaponData dismantledWeapon, int durationDays, params ResearchData[] research)
        {
            cost = Math.Max(0, price);
            naquadah = Mathf.Max(0, naquadahCost);
            trinium = Mathf.Max(0, triniumCost);
            usedWeapon = dismantledWeapon;
            days = Mathf.Max(1, durationDays);
            requiredResearch = research ?? Array.Empty<ResearchData>();
        }
    }
}
