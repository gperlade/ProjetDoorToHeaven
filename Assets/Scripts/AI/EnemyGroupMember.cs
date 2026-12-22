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

        public int GroupId => groupId;

        /// <summary>Réglage appliqué par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(int group)
        {
            groupId = group;
        }
    }
}
