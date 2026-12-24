using UnityEngine;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Compétence active d'une classe, enregistrée dans un fichier de données (Assets/Data/Skills/), modifiable dans l'Inspector.
    /// Création d'une nouvelle compétence : clic droit dans la fenêtre Project > Create > Door to Heaven > Skill.
    /// </summary>
    [CreateAssetMenu(fileName = "Skill_New", menuName = "Door to Heaven/Skill")]
    public sealed class SkillData : ScriptableObject
    {
        [Tooltip("Nom affiché (bouton, panneau d'aide).")]
        [SerializeField] private string displayName = "Compétence";
        [Tooltip("Effet de la compétence.")]
        [SerializeField] private SkillKind kind = SkillKind.Heal;
        [Tooltip("Coût en points d'action (0 = gratuite).")]
        [SerializeField, Range(0, 2)] private int actionPointCost = 1;
        [Tooltip("Temps de repos : nombre de tours du joueur pendant lesquels la compétence est indisponible après usage.")]
        [SerializeField, Min(0)] private int cooldownTurns;
        [Tooltip("Nombre d'utilisations par mission (0 = illimité).")]
        [SerializeField, Min(0)] private int usesPerMission;
        [Tooltip("Puissance de l'effet : points de vie rendus (Soins), malus pour toucher (Suppression), points d'action rendus (Coordination).")]
        [SerializeField, Min(0)] private int power;
        [Tooltip("Distance maximale en cases pour choisir un allié (Coordination, Bouclier, Analyse) ou pour l'effet de zone (Soins d'urgence, Cri de guerre).")]
        [SerializeField, Min(0f)] private float rangeInCells;
        [Tooltip("Deuxième valeur de l'effet (étape 37) : critique en plus (Tir ajusté, Analyse tactique), défense (Kel'no'reem).")]
        [SerializeField, Min(0)] private int secondaryPower;
        [Tooltip("Durée de l'effet en tours du joueur (Bouclier, Kel'no'reem, Cri de guerre, Analyse tactique). 1 = jusqu'au début du prochain tour.")]
        [SerializeField, Min(0)] private int durationTurns;
        [Tooltip("Phrase courte qui décrit l'effet, affichée dans le panneau d'aide.")]
        [SerializeField, TextArea] private string description;

        public string DisplayName => displayName;
        public SkillKind Kind => kind;
        public int ActionPointCost => actionPointCost;
        public int CooldownTurns => cooldownTurns;
        public int UsesPerMission => usesPerMission;
        public bool HasLimitedUses => usesPerMission > 0;
        public int Power => power;
        public float RangeInCells => rangeInCells;
        public int SecondaryPower => secondaryPower;
        public int DurationTurns => durationTurns;
        public string Description => description;

        /// <summary>Réglages appliqués par les outils d'éditeur (création automatique des compétences) et les tests.</summary>
        public void Configure(string skillName, SkillKind skillKind, int cost, int cooldown, int uses, int effectPower, float range,
            string skillDescription)
        {
            displayName = skillName;
            kind = skillKind;
            actionPointCost = Mathf.Clamp(cost, 0, 2);
            cooldownTurns = Mathf.Max(0, cooldown);
            usesPerMission = Mathf.Max(0, uses);
            power = Mathf.Max(0, effectPower);
            rangeInCells = Mathf.Max(0f, range);
            description = skillDescription;
        }

        /// <summary>Deuxième valeur et durée de l'effet (étape 37), appliquées par les outils d'éditeur et les tests.</summary>
        public void ConfigureEffect(int secondary, int duration)
        {
            secondaryPower = Mathf.Max(0, secondary);
            durationTurns = Mathf.Max(0, duration);
        }
    }
}
