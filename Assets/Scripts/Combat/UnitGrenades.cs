using System;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Grenades d'un personnage (soldat ou garde), GameDesign, section « Arsenal ».
    /// Le nombre de départ vient du fichier de la grenade (GrenadeData.GrenadesPerUnit).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitGrenades : MonoBehaviour
    {
        [Tooltip("Caractéristiques de la grenade. Si vide, valeurs par défaut.")]
        [SerializeField] private GrenadeData grenade;

        // -1 : aucune grenade lancée, le personnage a encore toutes celles du départ.
        private int thrown = -1;

        /// <summary>Prévient que le nombre de grenades a changé.</summary>
        public event Action<UnitGrenades> Changed;

        /// <summary>Caractéristiques de la grenade (jamais null).</summary>
        public GrenadeData Data => GrenadeData.OrDefault(grenade);

        /// <summary>Fichier branché (null : valeurs par défaut).</summary>
        public GrenadeData Grenade => grenade;

        /// <summary>Grenades restantes.</summary>
        public int Remaining => Mathf.Max(0, Data.GrenadesPerUnit - Mathf.Max(0, thrown));

        public bool HasGrenade => Remaining > 0;

        /// <summary>Réglage appliqué par les outils d'éditeur (prefabs).</summary>
        public void Configure(GrenadeData grenadeData)
        {
            grenade = grenadeData;
        }

        /// <summary>Retire une grenade. Retourne false, sans rien changer, s'il n'en reste plus.</summary>
        public bool TrySpend()
        {
            if (!HasGrenade)
            {
                return false;
            }

            thrown = Mathf.Max(0, thrown) + 1;
            Changed?.Invoke(this);
            return true;
        }
    }
}
