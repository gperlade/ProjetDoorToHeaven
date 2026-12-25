using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Objet de l'emplacement « Objet » d'un soldat (étape 47) : une grenade (GrenadeData, lancée puis consommée)
    /// ou un accessoire (GearData, porté pendant toute la mission et gardé ensuite).
    /// </summary>
    public abstract class ItemData : ScriptableObject
    {
        [Tooltip("Nom affiché.")]
        [SerializeField] private string displayName = "Objet";

        public string DisplayName => displayName;

        /// <summary>Caractéristiques en une ligne, pour l'armurerie et l'atelier.</summary>
        public abstract string FormatStats();

        /// <summary>Nom appliqué par les outils d'éditeur et les tests.</summary>
        public void SetDisplayName(string itemName)
        {
            displayName = itemName ?? string.Empty;
        }
    }
}
