using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Caractéristiques de la grenade, enregistrées dans un fichier de données (Assets/Data/Weapons/Grenade.asset).
    /// Modifiable dans l'Inspector, même pendant le jeu. Règles : GameDesign, section « Arsenal ».
    /// Création d'un nouveau fichier : clic droit dans la fenêtre Project > Create > Door to Heaven > Grenade.
    /// </summary>
    [CreateAssetMenu(fileName = "Grenade", menuName = "Door to Heaven/Grenade")]
    public sealed class GrenadeData : ItemData
    {
        private static GrenadeData defaultData;

        [Tooltip("Dégâts infligés à chaque personnage dans la zone (la grenade touche toujours et ignore la couverture).")]
        [SerializeField, Min(0)] private int damage = 3;
        [Tooltip("Rayon de l'explosion en cases autour du point d'impact : 1 donne un carré de 3 × 3 cases.")]
        [SerializeField, Range(0, 3)] private int blastRadius = 1;
        [Tooltip("Portée maximale du lancer, en cases (distance à vol d'oiseau entre les centres des cases).")]
        [SerializeField, Min(1f)] private float throwRange = 10f;
        [Tooltip("Nombre de grenades de chaque personnage au début de la mission.")]
        [SerializeField, Min(0)] private int grenadesPerUnit = 1;
        [Tooltip("Grenade étourdissante (étape 47) : assomme les personnages de la zone, comme un tir de zat'nik'tel, au lieu de les blesser.")]
        [SerializeField] private bool stunsVictims;
        [Tooltip("Détruit les rochers, caisses et murets de la zone.")]
        [SerializeField] private bool destroysCovers = true;

        public int Damage => damage;
        public int BlastRadius => blastRadius;
        public float ThrowRange => throwRange;
        public int GrenadesPerUnit => grenadesPerUnit;
        public bool StunsVictims => stunsVictims;
        public bool DestroysCovers => destroysCovers;

        /// <summary>« 3 dégâts, zone 3 × 3 », « assomme, zone 3 × 3 ».</summary>
        public override string FormatStats()
        {
            int zone = blastRadius * 2 + 1;
            string effect = !stunsVictims ? $"{damage} dégâts" : damage > 0 ? $"{damage} dégâts et assomme" : "assomme";
            return $"{effect}, zone {zone} × {zone}";
        }

        /// <summary>Réglages appliqués par les outils d'éditeur et les tests.</summary>
        public void Configure(string grenadeName, int blastDamage, int radius, float rangeInCells, bool stuns, bool breaksCovers)
        {
            SetDisplayName(grenadeName);
            damage = Mathf.Max(0, blastDamage);
            blastRadius = Mathf.Clamp(radius, 0, 3);
            throwRange = Mathf.Max(1f, rangeInCells);
            stunsVictims = stuns;
            destroysCovers = breaksCovers;
        }

        /// <summary>Valeurs par défaut (validées), utilisées quand aucun fichier n'est branché.</summary>
        public static GrenadeData Default
        {
            get
            {
                if (defaultData == null)
                {
                    defaultData = CreateInstance<GrenadeData>();
                    defaultData.SetDisplayName("Grenade");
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
