using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>Tourne l'objet (un nom de salle) face à la caméra, pour qu'il reste lisible quand la vue pivote.</summary>
    [DisallowMultipleComponent]
    public sealed class FaceCamera : MonoBehaviour
    {
        private Camera targetCamera;

        private void LateUpdate()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null)
                {
                    return;
                }
            }
            transform.rotation = targetCamera.transform.rotation;
        }
    }
}
