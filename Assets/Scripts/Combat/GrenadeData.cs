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
        [Tooltip("Rayon de l'explosion en cases autour du point d'impact : 1 donne un carré de 3 × 3 cases. Objet posé : rayon de son effet.")]
        [SerializeField, Range(0, 10)] private int blastRadius = 1;
        [Tooltip("Portée maximale du lancer, en cases (distance à vol d'oiseau entre les centres des cases).")]
        [SerializeField, Min(1f)] private float throwRange = 10f;
        [Tooltip("Nombre de grenades de chaque personnage au début de la mission.")]
        [SerializeField, Min(0)] private int grenadesPerUnit = 1;
        [Tooltip("Grenade étourdissante (étape 47) : assomme les personnages de la zone, comme un tir de zat'nik'tel, au lieu de les blesser.")]
        [SerializeField] private bool stunsVictims;
        [Tooltip("Détruit les rochers, caisses et murets de la zone.")]
        [SerializeField] private bool destroysCovers = true;
        [Tooltip("Lance-roquettes (étape 163) : le projectile part tout droit au lieu de monter en cloche. Aucun effet sur les règles.")]
        [SerializeField] private bool fliesStraight;

        [Header("Objet posé (étape 90)")]
        [Tooltip("Ce que l'objet laisse sur le terrain au lieu d'exploser : fumée, leurre holographique, balise de détection. Voile : le soldat devient invisible. Trousse : il soigne. Feu : la grenade explose, puis la zone brûle.")]
        [SerializeField] private FieldDeviceKind deploys = FieldDeviceKind.None;
        [Tooltip("Durée en tours, celui du lancer compris. Le tour ennemi qui suit compte avec le tour du joueur.")]
        [SerializeField, Min(1)] private int deviceTurns = 2;
        [Tooltip("Fumigène : malus pour toucher dans la fumée. Leurre : nombre de tirs supportés. Trousse : points de vie rendus. Feu : dégâts à chaque tour passé dans les flammes. Inutile pour la balise.")]
        [SerializeField, Min(0)] private int devicePower;

        public int Damage => damage;
        public int BlastRadius => blastRadius;
        public float ThrowRange => throwRange;
        public int GrenadesPerUnit => grenadesPerUnit;
        public bool StunsVictims => stunsVictims;
        public bool DestroysCovers => destroysCovers;
        public bool FliesStraight => fliesStraight;
        public FieldDeviceKind Deploys => deploys;
        public int DeviceTurns => Mathf.Max(1, deviceTurns);
        public int DevicePower => devicePower;

        /// <summary>Vrai pour un objet posé (fumigène, leurre, balise) : il n'explose pas et ne fait pas de bruit.</summary>
        public bool IsDevice => deploys != FieldDeviceKind.None && !LeavesFire;

        /// <summary>Vrai pour une grenade incendiaire (étape 124) : elle explose comme une autre, puis la zone brûle quelques tours.</summary>
        public bool LeavesFire => deploys == FieldDeviceKind.Fire;

        /// <summary>Vrai pour un objet que le soldat utilise sur lui-même, sans viser (voile, étape 118).</summary>
        public bool IsWorn => deploys == FieldDeviceKind.Veil;

        /// <summary>Vrai s'il sert tout de suite, sans rien viser : voile, trousse de secours (étape 120).</summary>
        public bool IsInstant => IsWorn || deploys == FieldDeviceKind.Medkit;

        /// <summary>Vrai s'il revient à l'armurerie même quand il a servi. Il ne sert alors qu'une fois par mission.</summary>
        public bool IsReusable => IsInstant;

        /// <summary>Vrai si son explosion ouvre les murs d'un bâtiment (étape 121).</summary>
        public bool OpensWalls => !IsDevice && destroysCovers && damage >= Grid.DestructibleCover.WallStrength;

        /// <summary>Portée d'une grenade ordinaire : les fiches n'écrivent la portée que si elle est différente (étape 163).</summary>
        public const float UsualRange = 10f;

        /// <summary>« 3 dégâts, zone 3 × 3 », « assomme, zone 3 × 3 ».</summary>
        public override string FormatStats()
        {
            if (IsDevice)
            {
                return FieldDeviceRules.FormatStats(deploys, blastRadius, devicePower, DeviceTurns);
            }
            int zone = blastRadius * 2 + 1;
            string effect = !stunsVictims ? $"{damage} dégâts" : damage > 0 ? $"{damage} dégâts et assomme" : "assomme";
            string range = Mathf.Approximately(throwRange, UsualRange) ? string.Empty : $", portée {Mathf.RoundToInt(throwRange)} cases"; // étape 163
            return $"{effect}, zone {zone} × {zone}{range}" + (OpensWalls ? ", ouvre les murs" : string.Empty) + (LeavesFire ? ", puis " + FormatFire() : string.Empty);
        }

        /// <summary>« feu 2 tours (2 dégâts par tour, armure ignorée) ».</summary>
        public string FormatFire() => $"feu {FieldDeviceRules.FormatTurns(DeviceTurns)} ({devicePower} dégâts par tour, armure ignorée)";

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

        /// <summary>Lance-roquettes (étape 163) : trajectoire tendue.</summary>
        public void SetFliesStraight(bool straight) => fliesStraight = straight;

        /// <summary>Objet posé (étape 90) : réglages appliqués par les outils d'éditeur et les tests.</summary>
        public void ConfigureDevice(string deviceName, FieldDeviceKind kind, int radius, float rangeInCells, int power, int turns)
        {
            Configure(deviceName, 0, 0, rangeInCells, false, false);
            deploys = kind;
            blastRadius = Mathf.Clamp(radius, 0, 10);
            devicePower = Mathf.Max(0, power);
            deviceTurns = Mathf.Max(1, turns);
        }

        /// <summary>Grenade incendiaire (étape 124) : l'explosion, puis les dégâts et la durée du feu.</summary>
        public void ConfigureIncendiary(string grenadeName, int blastDamage, int radius, float rangeInCells, int fireDamage, int turns)
        {
            ConfigureDevice(grenadeName, FieldDeviceKind.Fire, radius, rangeInCells, fireDamage, turns);
            damage = Mathf.Max(0, blastDamage);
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
