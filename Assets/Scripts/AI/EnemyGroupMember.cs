using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Groupe d'un ennemi (GameDesign, « Intelligence artificielle ennemie », groupes) : les membres d'un même groupe
    /// passent en alerte ensemble et partagent ce qu'ils savent de la position des soldats.
    /// Le numéro vient du plan de la carte (section [GROUPS]). Sans ce composant, l'ennemi forme un groupe à lui seul.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyGroupMember : MonoBehaviour
    {
        [Tooltip("Numéro du groupe (section [GROUPS] du plan de la carte).")]
        [SerializeField] private int groupId = 1;

        [Tooltip("Comportement du groupe (étape 41).")]
        [SerializeField] private EnemyGroupBehavior behavior = EnemyGroupBehavior.Assault;

        public int GroupId => groupId;
        public EnemyGroupBehavior Behavior => behavior;
        /// <summary>Case de départ : un groupe « Poste » n'en sort pas de plus de EnemyGroupRules.PostRadius cases.</summary>
        public GridPosition Home { get; private set; }

        /// <summary>Groupe, comportement et case de départ (carte de la mission au lancement, tests).</summary>
        public void Configure(int group, EnemyGroupBehavior groupBehavior = EnemyGroupBehavior.Assault, GridPosition home = default)
        {
            groupId = group;
            behavior = groupBehavior;
            Home = home;
        }
    }
}
