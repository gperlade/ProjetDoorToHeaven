using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Réglages d'équilibrage des gardes, enregistrés dans un fichier de données (Assets/Data/Enemies/).
    /// Modifiable dans l'Inspector, même pendant le jeu : les nouvelles valeurs servent dès l'action suivante.
    /// Création d'un nouveau fichier : clic droit dans la fenêtre Project > Create > Door to Heaven > Enemy Behavior.
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyBehavior_New", menuName = "Door to Heaven/Enemy Behavior")]
    public sealed class EnemyBehaviorData : ScriptableObject
    {
        [Header("Combat")]
        [Tooltip("Précision de base des gardes (chance de toucher une cible à découvert). Remplace celle du prefab.")]
        [SerializeField, Range(0, 100)] private int aim = 65;
        [Tooltip("Distance à laquelle un garde repère un soldat (alerte), en cases.")]
        [SerializeField, Min(1f)] private float visionRangeInCells = 20f;
        [Tooltip("Distance à laquelle un soldat menace une case (portée de son arme), en cases.")]
        [SerializeField, Min(1f)] private float threatRangeInCells = 20f;

        [Header("Décisions")]
        [Tooltip("Deux cases dont la chance de toucher diffère d'au plus cet écart (points) sont choisies au hasard.")]
        [SerializeField, Min(0)] private int nearlyEqualHitChance = 5;
        [Tooltip("Pour avancer : deux cases dont le score diffère d'au plus cet écart (mètres) sont choisies au hasard.")]
        [SerializeField, Min(0f)] private float nearlyEqualAdvanceScore = 0.5f;
        [Tooltip("Pour avancer : une case sans couverture compte comme si elle était plus loin de cette distance (mètres).")]
        [SerializeField, Min(0f)] private float uncoveredAdvancePenalty = 3f;
        [Tooltip("Pour avancer : le garde doit se rapprocher d'au moins cette distance (mètres), sinon il attend.")]
        [SerializeField, Min(0f)] private float minAdvanceProgress = 1f;

        [Header("Grenade")]
        [Tooltip("Nombre de soldats touchés à partir duquel le garde lance sa grenade au lieu de tirer.")]
        [SerializeField, Min(1)] private int grenadeMinSoldiers = 2;
        [Tooltip("Un seul soldat touché suffit si la chance de le toucher au fusil est inférieure à cette valeur (%).")]
        [SerializeField, Range(0, 100)] private int grenadeLowHitChance = 40;

        [Header("Conteneurs explosifs (étape 102)")]
        [Tooltip("Chance (%) qu'un ennemi vise un fût ou un conteneur explosif quand c'est intéressant (mêmes conditions que la grenade). 0 : jamais.")]
        [SerializeField, Range(0, 100)] private int explosiveShotChance = 60;

        [Header("Réaction à l'alerte")]
        [Tooltip("Distance maximale, en cases, du déplacement gratuit vers une couverture quand le groupe passe en alerte pendant le tour du joueur.")]
        [SerializeField, Min(0)] private int alertMoveCells = 4;

        [Header("Approche discrète (étape 79)")]
        [Tooltip("Tant que l'escouade n'est pas repérée, les gardes au repos ne la remarquent qu'à cette fraction de leur vue. 1 : pas d'approche discrète.")]
        [SerializeField, Range(0.1f, 1f)] private float concealedVisionFactor = 0.5f;
        [Tooltip("Même chose pour un groupe de sentinelles : elles font plus attention.")]
        [SerializeField, Range(0.1f, 1f)] private float sentinelVisionFactor = 0.7f;
        [Tooltip("Embuscade : précision en plus contre un ennemi qui ne se doute de rien.")]
        [SerializeField, Range(0, 50)] private int ambushAim = 10;
        [Tooltip("Embuscade : chances de coup critique en plus (%).")]
        [SerializeField, Range(0, 100)] private int ambushCritical = 20;

        [Header("Postures et compétences (étape 42)")]
        [Tooltip("Chance (%) qu'un ennemi déjà déplacé et protégé se mette en vigilance au lieu d'avancer encore, sans soldat en vue.")]
        [SerializeField, Range(0, 100)] private int overwatchChance = 50;
        [Tooltip("Un ennemi à ce pourcentage de ses points de vie ou moins peut se mettre à l'abri.")]
        [SerializeField, Range(0, 100)] private int hunkerHealthPercent = 40;
        [Tooltip("Il ne se met à l'abri que si son meilleur tir a moins de cette chance de réussir (%).")]
        [SerializeField, Range(0, 100)] private int hunkerMaxHitChance = 45;
        [Tooltip("Le garde d'élite met sa cible sous suppression si son meilleur tir a moins de cette chance de réussir (%).")]
        [SerializeField, Range(0, 100)] private int suppressionMaxHitChance = 45;
        [Tooltip("Le Goa'uld utilise son onde de choc sur un seul soldat si son meilleur tir a moins de cette chance de réussir (%).")]
        [SerializeField, Range(0, 100)] private int shockwaveLowHitChance = 50;

        [Header("Rythme (secondes)")]
        [Tooltip("Durée du tour ennemi quand les gardes ne sont pas en alerte (le temps de lire « Tour ennemi »).")]
        [SerializeField, Min(0f)] private float idlePhaseDuration = 1f;
        [Tooltip("Pause après le recentrage de la caméra, avant la première action du garde.")]
        [SerializeField, Min(0f)] private float delayAfterFocus = 0.6f;
        [Tooltip("Durée d'affichage de l'annonce « Garde A tire sur Bravo (55 %) » avant le tir.")]
        [SerializeField, Min(0f)] private float delayAfterAnnouncement = 0.8f;
        [Tooltip("Pause après chaque tir (trait lumineux, texte flottant, chute éventuelle).")]
        [SerializeField, Min(0f)] private float delayAfterShot = 1.2f;
        [Tooltip("Pause après chaque déplacement.")]
        [SerializeField, Min(0f)] private float delayAfterMove = 0.3f;
        [Tooltip("Pause en fin de tour ennemi, avant de rendre la main au joueur.")]
        [SerializeField, Min(0f)] private float delayBeforeEnd = 0.4f;

        public int Aim => aim;
        public float VisionRangeInCells => visionRangeInCells;
        public float ThreatRangeInCells => threatRangeInCells;

        public EnemyDecisionSettings DecisionSettings =>
            new EnemyDecisionSettings(nearlyEqualHitChance, nearlyEqualAdvanceScore, uncoveredAdvancePenalty, minAdvanceProgress);

        public int GrenadeMinSoldiers => grenadeMinSoldiers;
        public int GrenadeLowHitChance => grenadeLowHitChance;
        public int ExplosiveShotChance => explosiveShotChance;
        public int AlertMoveCells => alertMoveCells;
        public float ConcealedVisionFactor => concealedVisionFactor;
        public float SentinelVisionFactor => sentinelVisionFactor;
        public int AmbushAim => ambushAim;
        public int AmbushCritical => ambushCritical;
        public int OverwatchChance => overwatchChance;
        public int HunkerHealthPercent => hunkerHealthPercent;
        public int HunkerMaxHitChance => hunkerMaxHitChance;
        public int SuppressionMaxHitChance => suppressionMaxHitChance;
        public int ShockwaveLowHitChance => shockwaveLowHitChance;
        public float IdlePhaseDuration => idlePhaseDuration;
        public float DelayAfterFocus => delayAfterFocus;
        public float DelayAfterAnnouncement => delayAfterAnnouncement;
        public float DelayAfterShot => delayAfterShot;
        public float DelayAfterMove => delayAfterMove;
        public float DelayBeforeEnd => delayBeforeEnd;
    }
}
