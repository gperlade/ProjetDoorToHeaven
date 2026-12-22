using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Marque un obstacle qu'une explosion peut détruire (les rochers : GameDesign, section « Arsenal »).
    /// Les arbres et le relief n'en ont pas : ils résistent.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DestructibleCover : MonoBehaviour
    {
        /// <summary>Retire l'obstacle de la scène tout de suite (ses colliders ne bloquent plus rien), puis le détruit.</summary>
        public void DestroyCover()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
