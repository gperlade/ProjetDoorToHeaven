using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>Salle affichée dans la base : relie l'objet 3D à la salle sauvegardée et à sa fiche (clic, sélection).</summary>
    [DisallowMultipleComponent]
    public sealed class BaseRoomView : MonoBehaviour
    {
        public BaseRoomRecord Room { get; private set; }
        public RoomData Data { get; private set; }

        public void Configure(BaseRoomRecord room, RoomData data)
        {
            Room = room;
            Data = data;
        }
    }
}
