using UnityEngine;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Compétence passive d'une classe, enregistrée dans un fichier de données (Assets/Data/Skills/), modifiable dans l'Inspector.
    /// Création : clic droit dans la fenêtre Project > Create > Door to Heaven > Passive.
    /// </summary>
    [CreateAssetMenu(fileName = "Passive_New", menuName = "Door to Heaven/Passive")]
    public sealed class PassiveData : ScriptableObject
    {
        [Tooltip("Nom affiché (fenêtre de détail du soldat, touche F1).")]
        [SerializeField] private string displayName = "Passif";
        [Tooltip("Effet du passif.")]
        [SerializeField] private PassiveKind kind = PassiveKind.Symbiote;
        [Tooltip("Valeur de l'effet : malus de réaction (Discipline, 0 = aucun), nombre de grenades (Gadgets), "
            + "points de vie par tour (Symbiote), angle du cône en degrés (Observateur).")]
        [SerializeField] private float value;
        [Tooltip("Phrase courte qui décrit l'effet, affichée dans la fenêtre de détail.")]
        [SerializeField, TextArea] private string description;

        public string DisplayName => displayName;
        public PassiveKind Kind => kind;
        public float Value => value;
        public int IntValue => Mathf.RoundToInt(value);
        public string Description => description;

        /// <summary>Réglages appliqués par les outils d'éditeur (création automatique des passifs) et les tests.</summary>
        public void Configure(string passiveName, PassiveKind passiveKind, float effectValue, string passiveDescription)
        {
            displayName = passiveName;
            kind = passiveKind;
            value = Mathf.Max(0f, effectValue);
            description = passiveDescription;
        }
    }
}
