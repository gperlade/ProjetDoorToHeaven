using System.Collections;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace DoorToHeaven.Tests
{
    /// <summary>Tests en mode Play qui se servent d'une souris et d'un clavier simulés (étape 77, partagé depuis l'étape 101).</summary>
    public abstract class PointerPlayModeTestBase : MissionPlayModeTestBase
    {
        private InputSettings.BackgroundBehavior background;
        private InputSettings.EditorInputBehaviorInPlayMode editorBehavior;
        private Mouse mouse;
        private Keyboard keyboard;
        protected UnitMoveController moves;
        protected Camera view;

        [SetUp]
        public void AcceptSimulatedInput()
        {
            // Sans fenêtre active, Unity ignore la souris et le clavier : les appuis simulés sont acceptés pendant ces tests.
            background = InputSystem.settings.backgroundBehavior;
            editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse = InputSystem.AddDevice<Mouse>();
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void RestoreInput()
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
        }

        /// <summary>Dernière case du trajet proposé sous la souris.</summary>
        protected GridPosition PreviewEnd()
        {
            Assert.Greater(moves.PreviewPath.Count, 1, "aucun trajet proposé sous la souris");
            return moves.PreviewPath[moves.PreviewPath.Count - 1];
        }

        /// <summary>La zone accessible suit la sélection : on en change pour qu'elle soit recalculée depuis la nouvelle case.</summary>
        protected IEnumerator RefreshArea(Unit soldier)
        {
            selection.Select(SquadUnits()[1]);
            yield return null;
            selection.Select(soldier);
            yield return Frames();
        }

        /// <summary>Caméra inclinée comme en jeu, ce point au centre de l'écran, et la souris dessus.</summary>
        protected IEnumerator PointAt(Vector3 point) => LookAt(point, new Vector3(0f, 1.2f, -1f));

        protected IEnumerator LookAt(Vector3 point, Vector3 from)
        {
            Vector3 eye = point + from.normalized * 12f;
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(point - eye));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = view.WorldToScreenPoint(point) });
            yield return Frames();
        }

        protected IEnumerator RightClick()
        {
            Vector2 position = mouse.position.ReadValue();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Right));
            yield return Frames();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return Frames();
        }

        protected void Press(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        }

        protected static IEnumerator Frames()
        {
            for (int i = 0; i < 4; i++)
            {
                yield return null;
            }
        }
    }
}
