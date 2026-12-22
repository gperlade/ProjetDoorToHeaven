using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Réglages de l'action « Se mettre à l'abri », enregistrés dans un fichier de données
    /// (Assets/Data/Soldiers/HunkerSettings.asset). Modifiable dans l'Inspector, même pendant le jeu.
    /// Création d'un nouveau fichier : clic droit dans la fenêtre Project > Create > Door to Heaven > Hunker Settings.
    /// </summary>
    [CreateAssetMenu(fileName = "HunkerSettings", menuName = "Door to Heaven/Hunker Settings")]
    public sealed class HunkerSettings : ScriptableObject
    {
        [Tooltip("Malus supplémentaire pour les tireurs face auxquels le soldat à l'abri est couvert, en points.")]
        [SerializeField, Range(0, 100)] private int defenseBonus = HitChanceCalculator.HunkerBonus;

        public int DefenseBonus => defenseBonus;
    }
}
