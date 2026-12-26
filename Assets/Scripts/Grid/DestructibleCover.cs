using UnityEngine;

namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Marque un obstacle qu'une explosion peut détruire (GameDesign, section « Arsenal ») : rochers, caisses et murets cèdent toujours ;
    /// un mur, une porte ou une fenêtre (étape 121) seulement si l'explosion est assez forte.
    /// Les arbres, le relief et les murs d'une base ou d'un vaisseau n'en ont pas : ils résistent.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DestructibleCover : MonoBehaviour
    {
        /// <summary>Dégâts qu'une explosion doit faire pour ouvrir un mur : grenade au naquadah, C4, conteneur de naquadah.</summary>
        public const int WallStrength = 4;

        /// <summary>Porte, fenêtre ou toile de tente : une grenade ordinaire suffit.</summary>
        public const int LightStrength = 3;

        [Tooltip("Dégâts minimum de l'explosion (0 : n'importe laquelle). Au-dessus de 0, c'est un morceau de bâtiment.")]
        [SerializeField, Min(0)] private int strength;

        public int Strength => strength;

        /// <summary>Morceau de bâtiment : mur, porte ou fenêtre.</summary>
        public bool IsBuildingPart => strength > 0;

        public void Configure(int neededDamage) => strength = Mathf.Max(0, neededDamage);

        /// <summary>Vrai si une explosion de ces dégâts n'y fait rien.</summary>
        public bool Resists(int damage) => damage < strength;

        /// <summary>Retire l'obstacle de la scène tout de suite (ses colliders ne bloquent plus rien), puis le détruit.</summary>
        public void DestroyCover()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
