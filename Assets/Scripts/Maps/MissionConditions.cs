using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Condition de la mission en cours (étape 93), posée par MissionMapBuilder avant la création des personnages. Les déplacements, les tirs et
    /// les lancers la lisent ici ; elle disparaît avec la scène.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionConditions : MonoBehaviour
    {
        private static MissionConditions active;

        private MissionCondition condition;

        /// <summary>Condition de la mission affichée (None : aucune, ou aucune mission).</summary>
        public static MissionCondition Current => active != null ? active.condition : MissionCondition.None;

        public static void Set(GameObject owner, MissionCondition missionCondition)
        {
            if (!owner.TryGetComponent(out MissionConditions conditions))
            {
                conditions = owner.AddComponent<MissionConditions>();
            }
            conditions.condition = missionCondition;
            active = conditions;
        }

        private void OnDestroy()
        {
            if (active == this)
            {
                active = null;
            }
        }
    }
}
