using System;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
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

        // Faux : le soldat n'emporte pas de grenade (objet choisi à la préparation de l'équipe, étape 31).
        private bool carried = true;

        // -1 : aucune grenade lancée, le personnage a encore toutes celles du départ.
        private int thrown = -1;

        /// <summary>Prévient que le nombre de grenades a changé.</summary>
        public event Action<UnitGrenades> Changed;

        /// <summary>Caractéristiques de la grenade (jamais null).</summary>
        public GrenadeData Data => GrenadeData.OrDefault(grenade);

        /// <summary>Fichier branché (null : valeurs par défaut).</summary>
        public GrenadeData Grenade => grenade;

        /// <summary>Grenades restantes.</summary>
        public int Remaining => Mathf.Max(0, StartingCount - Mathf.Max(0, thrown));

        /// <summary>Grenades au début de la mission : celles du fichier, ou celles du passif Gadgets (Scientifique).</summary>
        /// <remarks>Les compétences de l'arbre (étape 37) en ajoutent, sauf pour un objet unique et réutilisable (voile, étape 118).</remarks>
        public int StartingCount => carried
            ? Data.IsReusable ? Mathf.Max(0, Data.GrenadesPerUnit) : Mathf.Max(0, PassiveRules.GetStartingGrenades(OwnerUnit, Data.GrenadesPerUnit) + UnitPerks.Get(this, PerkType.Grenades))
            : 0;

        /// <summary>Vrai si au moins une grenade a été lancée pendant la mission.</summary>
        public bool HasThrown => thrown > 0;

        private Unit ownerUnit;
        private Unit OwnerUnit => ownerUnit != null ? ownerUnit : ownerUnit = GetComponent<Unit>();

        public bool HasGrenade => Remaining > 0;

        /// <summary>Réglage appliqué par les outils d'éditeur (prefabs).</summary>
        public void Configure(GrenadeData grenadeData)
        {
            grenade = grenadeData;
        }

        /// <summary>Objet choisi à la préparation de l'équipe : une grenade (son fichier), ou null pour ne rien emporter.</summary>
        public void SetLoadout(GrenadeData grenadeData)
        {
            carried = grenadeData != null;
            if (grenadeData != null)
            {
                grenade = grenadeData;
            }
            thrown = -1;
            Changed?.Invoke(this);
        }

        /// <summary>Grenades lancées, enregistrées avec la mission (étape 55) ; -1 : aucune.</summary>
        internal int SavedThrown => thrown;

        internal void RestoreState(int thrownGrenades)
        {
            thrown = thrownGrenades;
            Changed?.Invoke(this);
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
