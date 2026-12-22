using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>Salle affichée dans la base : relie l'objet 3D à la salle sauvegardée et à sa fiche (clic, sélection).</summary>
    [DisallowMultipleComponent]
    public sealed class BaseRoomView : MonoBehaviour
    {
        public BaseRoomRecord Room { get; private set; }
        public RoomData Data { get; private set; }

        /// <summary>Vrai si la salle est désactivée faute d'énergie (affichée grisée).</summary>
        public bool IsDisabled { get; private set; }

        public void Configure(BaseRoomRecord room, RoomData data, bool disabled)
        {
            Room = room;
            Data = data;
            IsDisabled = disabled;
        }
    }
}
