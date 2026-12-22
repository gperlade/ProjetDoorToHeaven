using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Caractéristiques de la grenade, enregistrées dans un fichier de données (Assets/Data/Weapons/Grenade.asset).
    /// Modifiable dans l'Inspector, même pendant le jeu. Règles : GameDesign, section « Arsenal ».
    /// Création d'un nouveau fichier : clic droit dans la fenêtre Project > Create > Door to Heaven > Grenade.
    /// </summary>
    [CreateAssetMenu(fileName = "Grenade", menuName = "Door to Heaven/Grenade")]
    public sealed class GrenadeData : ScriptableObject
    {
        private static GrenadeData defaultData;

        [SerializeField] private string displayName = "Grenade";
        [Tooltip("Dégâts infligés à chaque personnage dans la zone (la grenade touche toujours et ignore la couverture).")]
        [SerializeField, Min(0)] private int damage = 3;
        [Tooltip("Rayon de l'explosion en cases autour du point d'impact : 1 donne un carré de 3 × 3 cases.")]
        [SerializeField, Range(0, 3)] private int blastRadius = 1;
        [Tooltip("Portée maximale du lancer, en cases (distance à vol d'oiseau entre les centres des cases).")]
        [SerializeField, Min(1f)] private float throwRange = 10f;
        [Tooltip("Nombre de grenades de chaque personnage au début de la mission.")]
        [SerializeField, Min(0)] private int grenadesPerUnit = 1;

        public string DisplayName => displayName;
        public int Damage => damage;
        public int BlastRadius => blastRadius;
        public float ThrowRange => throwRange;
        public int GrenadesPerUnit => grenadesPerUnit;

        /// <summary>Valeurs par défaut (validées), utilisées quand aucun fichier n'est branché.</summary>
        public static GrenadeData Default
        {
            get
            {
                if (defaultData == null)
                {
                    defaultData = CreateInstance<GrenadeData>();
                    defaultData.hideFlags = HideFlags.HideAndDontSave;
                }
                return defaultData;
            }
        }

        /// <summary>Le fichier donné, ou les valeurs par défaut s'il est vide.</summary>
        public static GrenadeData OrDefault(GrenadeData data)
        {
            return data != null ? data : Default;
        }
    }
}
