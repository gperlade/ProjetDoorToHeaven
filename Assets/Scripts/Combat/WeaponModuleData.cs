using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>Effet d'une pièce d'arme (étape 100). Enregistré dans les fichiers : ne pas changer les numéros.</summary>
    public enum ModuleEffect
    {
        /// <summary>Précision en plus de loin.</summary>
        LongRangeAim = 0,
        /// <summary>Chances de coup critique en plus.</summary>
        Critical = 1,
        /// <summary>Un tir raté blesse quand même.</summary>
        GrazeDamage = 2,
        /// <summary>Chances qu'un tir ne coûte pas de point d'action.</summary>
        FreeShot = 3,
        /// <summary>Rechargements gratuits.</summary>
        FreeReload = 4,
        /// <summary>Chances qu'un tir réussi élimine la cible.</summary>
        Execute = 5
    }

    /// <summary>
    /// Pièce d'arme (étape 100), montée sur l'arme principale d'un soldat comme les améliorations d'armes de XCOM 2. Elle n'est pas en vente :
    /// on la trouve en mission. Création d'un nouveau fichier : clic droit dans la fenêtre Project > Create > Door to Heaven > Pièce d'arme.
    /// </summary>
    [CreateAssetMenu(fileName = "Module_New", menuName = "Door to Heaven/Pièce d'arme")]
    public sealed class WeaponModuleData : ItemData
    {
        /// <summary>Distance, en cases, à partir de laquelle une lunette aide.</summary>
        public const int LongRangeCells = 10;

        [SerializeField] private ModuleEffect effect;
        [Tooltip("Force de l'effet : pourcentage, dégâts ou nombre d'utilisations.")]
        [SerializeField, Min(1)] private int value = 10;

        public ModuleEffect Effect => effect;
        public int Value => value;

        public override string FormatStats()
        {
            switch (effect)
            {
                case ModuleEffect.LongRangeAim: return $"+{value} % pour toucher à plus de {LongRangeCells} cases";
                case ModuleEffect.Critical: return $"+{value} % de coup critique";
                case ModuleEffect.GrazeDamage: return $"un tir raté blesse quand même ({value} dégât{(value > 1 ? "s" : string.Empty)})";
                case ModuleEffect.FreeShot: return $"{value} % de chances qu'un tir ne coûte pas de point d'action";
                case ModuleEffect.FreeReload: return $"{value} rechargement{(value > 1 ? "s gratuits" : " gratuit")} par mission";
                case ModuleEffect.Execute: return $"{value} % de chances qu'un tir réussi élimine la cible (ni chef, ni super-soldat)";
                default: return string.Empty;
            }
        }

        /// <summary>Réglages appliqués par les tests.</summary>
        public void Configure(string moduleName, ModuleEffect moduleEffect, int moduleValue)
        {
            SetDisplayName(moduleName);
            effect = moduleEffect;
            value = moduleValue;
        }
    }
}
