using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Fichier de réglages d'une armure (GameDesign, « Armures ») : nom, points d'armure et description.
    /// Donnée aujourd'hui par la classe du soldat (SoldierClassData) ou par le prefab des gardes ;
    /// plus tard par l'équipement choisi avant la mission.
    /// </summary>
    [CreateAssetMenu(fileName = "Armor_New", menuName = "Door to Heaven/Armure")]
    public sealed class ArmorData : ScriptableObject
    {
        [SerializeField] private string displayName = "Armure";
        [Tooltip("Points d'armure au début de la mission. Ils encaissent les dégâts avant les points de vie.")]
        [SerializeField, Min(0)] private int armorPoints = 1;
        [SerializeField, TextArea] private string description = string.Empty;

        public string DisplayName => displayName;
        public int ArmorPoints => armorPoints;
        public string Description => description;

        /// <summary>Réglages appliqués par les outils d'éditeur et les tests.</summary>
        public void Configure(string armorName, int points, string armorDescription)
        {
            displayName = armorName;
            armorPoints = Mathf.Max(0, points);
            description = armorDescription ?? string.Empty;
        }
    }
}
