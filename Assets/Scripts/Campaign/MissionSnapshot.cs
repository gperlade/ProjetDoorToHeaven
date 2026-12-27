using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// État d'une mission en plein combat (étape 55), rangé dans la sauvegarde avec la partie.
    /// La carte et les personnages ne sont pas enregistrés : ils sont recréés à l'identique d'après la graine de la mission
    /// (MissionPlan). Seul ce qui a changé depuis le départ est noté ici : positions, points de vie, munitions, alertes, portes
    /// ouvertes, décor détruit, objectif, renforts, et l'état des dés (recharger ne change pas les tirages, comme dans XCOM 2).
    /// MissionRecorder l'écrit et le relit. Champs publics pour JsonUtility.
    /// </summary>
    [Serializable]
    public sealed class MissionSnapshot
    {
        /// <summary>À augmenter si le contenu change de sens : une ancienne photo fait alors reprendre la mission depuis son départ.</summary>
        public const int CurrentVersion = 1;

        public int version;

        /// <summary>Tour du joueur en cours (0 : pas de combat enregistré, la mission reprend au déploiement).</summary>
        public int turn;

        /// <summary>Graine et taille de la carte : une carte différente (jeu modifié depuis) ne peut pas recevoir cet état.</summary>
        public int mapSeed;
        public int mapWidth;
        public int mapDepth;

        /// <summary>Nom de l'objet du soldat sélectionné.</summary>
        public string selected = string.Empty;

        public bool objectiveDone;
        public bool objectiveFailed;
        public bool gateOpen;

        /// <summary>Dés des tirs, du corps à corps et des décisions ennemies (0 : non enregistré).</summary>
        public uint shotRandom;
        public uint meleeRandom;
        public uint enemyRandom;

        public List<UnitSnapshot> units = new List<UnitSnapshot>();
        public List<GroupSnapshot> groups = new List<GroupSnapshot>();
        public List<PatrolSnapshot> patrols = new List<PatrolSnapshot>();
        public ObjectiveSnapshot objective = new ObjectiveSnapshot();
        public ReinforcementSnapshot reinforcements = new ReinforcementSnapshot();
        public GliderSnapshot glider = new GliderSnapshot();
        public AirSupportSnapshot airSupport = new AirSupportSnapshot(); // étape 140
        public List<CacheSnapshot> caches = new List<CacheSnapshot>();
        public List<LootSnapshot> loot = new List<LootSnapshot>();
        public List<DeviceSnapshot> devices = new List<DeviceSnapshot>();
        public RingSnapshot rings = new RingSnapshot();
        public InhabitantSnapshot inhabitants = new InhabitantSnapshot(); // étape 149
        /// <summary>Faits d'armes déjà réussis (étape 114).</summary>
        public TacticalFeat feats;

        /// <summary>Décor détruit et portes ouvertes, repérés par leur position (en centimètres).</summary>
        public List<Vector3Int> destroyedCovers = new List<Vector3Int>();
        public List<Vector3Int> openDoors = new List<Vector3Int>();

        /// <summary>Vrai si un combat est enregistré et lisible par cette version du jeu.</summary>
        public bool IsSet => turn > 0 && version == CurrentVersion;

        /// <summary>Vrai si une sauvegarde contient un état (null ou vide : non).</summary>
        public static bool HasCombat(MissionSnapshot snapshot) => snapshot != null && snapshot.IsSet;

        /// <summary>Position d'un élément du décor, en centimètres : la même à chaque construction de la carte.</summary>
        public static Vector3Int GetKey(Vector3 position) => Vector3Int.RoundToInt(position * 100f);
    }

    /// <summary>Case de la grille, sous une forme que JsonUtility sait écrire.</summary>
    [Serializable]
    public struct SavedCell
    {
        public int x;
        public int z;
        public int level;

        public SavedCell(GridPosition position)
        {
            x = position.X;
            z = position.Z;
            level = position.Level;
        }

        public GridPosition ToPosition() => new GridPosition(x, z, level);
    }

    /// <summary>Un personnage de la mission, soldat ou ennemi. Les autres personnages sont désignés par le nom de leur objet.</summary>
    [Serializable]
    public sealed class UnitSnapshot
    {
        public string name = string.Empty;

        // Place sur la carte
        public SavedCell cell;
        public bool placed;
        public bool eliminated;
        /// <summary>Ennemi capturé (étape 80), et le soldat qui l'a pris.</summary>
        public bool detained;
        public string captor = string.Empty;
        public bool hacked; // étape 94
        public bool downed;
        public bool captive;
        public bool evacuated;
        /// <summary>Ramené par le rayon des Asgard (étape 83), et non par la porte.</summary>
        public bool beamedHome;
        public bool inReserve;
        public bool incoming;
        public bool arrivalCancelled;
        public string carried = string.Empty;
        public float yaw;

        // Santé. Les valeurs à -1 veulent dire « encore au maximum », comme dans les composants.
        public int health;
        public string lastAttacker = string.Empty;
        public bool wasDowned;
        /// <summary>Il a relevé un camarade (étape 144).</summary>
        public bool savedComrade;
        /// <summary>Tirs, dégâts et cases parcourues (étape 156) ; vide pour un ennemi.</summary>
        public CombatRecord record = new CombatRecord();
        public int bleedOutTurns;
        public int armor = -1;
        public int armorWear;
        public int shield = -1;
        /// <summary>Points du bouclier plein ; pour un soldat, il a été reçu pendant la mission (étape 91).</summary>
        public int shieldMax;

        // Équipement et points d'action
        public int actionPoints;
        public int ammo = -1;
        public bool sidearmInHand;
        /// <summary>Rechargements gratuits déjà faits avec sa pièce d'arme (étape 100).</summary>
        public int moduleUses;
        public int stowedAmmo = -1;
        public int grenadesThrown = -1;
        /// <summary>Réparations déjà faites sur ce véhicule (étape 106).</summary>
        public int repairs;

        // États
        public bool hunkered;
        public bool overwatch;
        public Vector3 overwatchDirection;
        public bool stunPending;
        public bool stunSkipping;
        public bool shakenPending;
        public bool shakenActive;
        public int suppression;
        public string suppressedBy = string.Empty;
        /// <summary>Camouflage de l'Ashrak (étape 89) : allumé, déréglé par un tir.</summary>
        public bool cloaked;
        public bool cloakJammed;
        /// <summary>Voile allumé par ce soldat (étape 118) : dernier tour où il fonctionne (0 : éteint).</summary>
        public int veilLastTurn;
        /// <summary>Nish'ta (étape 119) : dernier tour où ce soldat joue pour l'ennemi (0 : libre), le prêtre qui le contrôle, et soldat déjà libéré.</summary>
        public int nishtaLastTurn;
        public string nishtaPriest = string.Empty;
        public bool nishtaRecovered;
        /// <summary>Soldat que ce tireur d'élite vise (étape 137) : son tir partira au prochain tour ennemi.</summary>
        public string aimsAt = string.Empty;
        /// <summary>Cet ennemi a refusé de se rendre (étape 139).</summary>
        public bool refusedSurrender;
        public List<BuffSnapshot> buffs = new List<BuffSnapshot>();

        // Compétences
        public int[] skillTurns = new int[0];
        public int[] skillUses = new int[0];
        public List<EnemySkillSnapshot> enemySkills = new List<EnemySkillSnapshot>();

        // Ce que le joueur sait de cet ennemi (brouillard de guerre)
        public bool visible;
        public bool seenBefore;
        public bool ghost;
        public SavedCell ghostCell;
        public float ghostYaw;
    }

    /// <summary>Bonus ou malus temporaire (UnitBuffs).</summary>
    [Serializable]
    public sealed class BuffSnapshot
    {
        public int type;
        public int value;
        public int secondary;
        public int expiresAtTurn;
        public string label = string.Empty;
    }

    /// <summary>Compétence d'ennemi déjà utilisée (EnemySkills).</summary>
    [Serializable]
    public sealed class EnemySkillSnapshot
    {
        public string skill = string.Empty;
        public int lastTurn;
        public int uses;
    }

    /// <summary>Alerte d'un groupe d'ennemis et dernières positions connues des soldats (EnemyAwareness).</summary>
    [Serializable]
    public sealed class GroupSnapshot
    {
        public int id;
        public bool alerted;
        public bool called;
        /// <summary>Tours sans aucune trace de l'escouade, et groupe parti à sa recherche (étape 109).</summary>
        public int lostTurns;
        public bool searching;
        public List<KnownSoldierSnapshot> known = new List<KnownSoldierSnapshot>();
    }

    [Serializable]
    public sealed class KnownSoldierSnapshot
    {
        public string soldier = string.Empty;
        public SavedCell cell;
    }

    /// <summary>Boucle d'une patrouille et prochain point (EnemyPatrolController).</summary>
    [Serializable]
    public sealed class PatrolSnapshot
    {
        public int group;
        public int next;
        public List<SavedCell> route = new List<SavedCell>();
    }

    /// <summary>État de l'objectif : chaque type de mission n'utilise que ses champs.</summary>
    [Serializable]
    public sealed class ObjectiveSnapshot
    {
        /// <summary>Case de l'objectif (un artefact lâché change de case).</summary>
        public SavedCell cell;

        /// <summary>Porteur de l'artefact, ou soldat qui a posé la charge.</summary>
        public string holder = string.Empty;

        /// <summary>Artefact ou prisonnier rentré par la porte.</summary>
        public bool safe;

        /// <summary>Prisonnier libéré, prisonnier transféré.</summary>
        public bool freed;
        public bool transferred;

        /// <summary>Tour de la pose de la charge (0 : pas posée), générateur détruit, générateur évacué.</summary>
        public int chargeTurn;
        public bool destroyed;
        public bool removed;
        /// <summary>Dégâts d'explosion reçus par le générateur à saboter (étape 76).</summary>
        public int blastDamage;

        /// <summary>Ce que chaque villageois est devenu (étape 105, VillagerState), dans l'ordre de la carte.</summary>
        public List<int> villagers = new List<int>();
        /// <summary>Numéros des villageois qui sont des Goa'uld (étape 112), et de ceux que l'escouade a repérés.</summary>
        public List<int> infiltrators = new List<int>();
        public List<int> suspects = new List<int>();

        /// <summary>Travail fait sur chaque dalle des Anciens (étape 125), dans l'ordre de la carte.</summary>
        public List<int> slabs = new List<int>();

        /// <summary>Générateur à défendre.</summary>
        public int health;
        public int repairsLeft;
        public bool shieldUp;
    }

    /// <summary>Une cache ennemie (CacheController, étape 71), dans l'ordre de la carte.</summary>
    [Serializable]
    public sealed class CacheSnapshot
    {
        public bool taken;
        public bool lost;
    }

    /// <summary>Un butin laissé par un ennemi (LootController, étape 167).</summary>
    [Serializable]
    public sealed class LootSnapshot
    {
        public int kind;
        public int naquadah;
        public int trinium;
        public int tactics;
        public int money;
        public SavedCell cell;
        public int lastTurn;
        public bool taken;
        public bool lost;
    }

    /// <summary>Fumée, leurre ou balise en place (FieldDevices, étape 90).</summary>
    [Serializable]
    public sealed class DeviceSnapshot
    {
        public int kind;
        public SavedCell cell;
        public int radius;
        public int power;
        public int lastTurn;
        public string owner = string.Empty;
    }

    /// <summary>Anneaux de transport de la carte (TransportRings, étape 97).</summary>
    [Serializable]
    public sealed class RingSnapshot
    {
        public bool placed;
        public SavedCell first;
        public SavedCell second;
        public int readyTurn;
    }

    /// <summary>Habitants cachés (InhabitantController, étape 149) : leur état (VillagerState), s'ils sont trouvés, et l'aide déjà reçue.</summary>
    [Serializable]
    public sealed class InhabitantSnapshot
    {
        public List<int> states = new List<int>();
        public List<bool> found = new List<bool>();
        public Objectives.InhabitantHelp given;
        public int naquadah;
        public int trinium;
        public int victims;
    }

    /// <summary>Planeur de la mort (GliderController, étape 68). random à 0 : non enregistré.</summary>
    [Serializable]
    public sealed class GliderSnapshot
    {
        public int passCount;
        public int nextPass;
        public bool incoming;
        public int restLeft;
        public RectInt strip;
        public uint random;
        /// <summary>Dégâts déjà reçus par sa coque, et vrai s'il a été abattu (étape 99).</summary>
        public int hullDamage;
        public bool shotDown;
    }

    /// <summary>Appui aérien d'un F-302 (AirSupportController, étape 140).</summary>
    [Serializable]
    public sealed class AirSupportSnapshot
    {
        public DoorToHeaven.AI.AirSupportPhase phase;
        public RectInt strip;
        /// <summary>Soldat qui a désigné la bande.</summary>
        public string caller = string.Empty;
    }

    /// <summary>Renforts par les anneaux (ReinforcementController).</summary>
    [Serializable]
    public sealed class ReinforcementSnapshot
    {
        public bool triggered;
        public int waveCount;
        public int nextWave;
        public bool incoming;
        public int restLeft;
        public SavedCell site;
        public uint random;
        public bool irisUsed; // étape 72
    }
}
