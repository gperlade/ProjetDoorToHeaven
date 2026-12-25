using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.Audio
{
    /// <summary>
    /// Bruit des boutons (étape 54) : à chaque clic gauche, cherche le bouton sous la souris. Tous les boutons du jeu ont ainsi leur
    /// son sans rien brancher ; un bouton grisé fait le son du refus.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiSoundListener : MonoBehaviour
    {
        private readonly List<RaycastResult> hits = new List<RaycastResult>();

        private void Update()
        {
            Mouse mouse = Mouse.current;
            EventSystem events = EventSystem.current;
            if (mouse == null || events == null || !mouse.leftButton.wasPressedThisFrame)
            {
                return;
            }
            hits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = mouse.position.ReadValue() }, hits);
            if (hits.Count == 0)
            {
                return;
            }
            Button button = hits[0].gameObject.GetComponentInParent<Button>();
            if (button != null)
            {
                SoundPlayer.Play(button.IsInteractable() ? SoundId.UiClick : SoundId.UiRefused);
            }
        }
    }
}
