using System.Collections;
using ChangingCard.Prototype;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChangingCard.PrototypeTests
{
    /// <summary>Проверяет управление полем через сцену и события мыши.</summary>
    public sealed class BoardInteractionTests
    {
        /// <summary>Клик кладёт и перемещает карту, промах сохраняет позицию, правая кнопка возвращает карту.</summary>
        [UnityTest]
        public IEnumerator MousePlacesMovesAndReturnsCard()
        {
            yield return SceneManager.LoadSceneAsync("BoardPrototype", LoadSceneMode.Single);
            yield return null;

            BoardInteraction board = Object.FindAnyObjectByType<BoardInteraction>();
            Camera camera = Camera.main;
            Assert.That(board, Is.Not.Null);
            Assert.That(camera, Is.Not.Null);
            Assert.That(Object.FindObjectsByType<BoxCollider>(), Has.Length.EqualTo(25));
            Assert.That(board.OccupiedCell, Is.Null);

            InputSettings.BackgroundBehavior previous = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSettings.UpdateMode previousUpdateMode = InputSystem.settings.updateMode;
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
#if UNITY_EDITOR
            InputSettings.EditorInputBehaviorInPlayMode previousEditorMode = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                Vector2 firstCell = camera.WorldToScreenPoint(new Vector3(-2f, 0.08f, -2f));
                Assert.That(Physics.Raycast(camera.ScreenPointToRay(firstCell), out RaycastHit firstHit), Is.True);
                Assert.That(firstHit.collider.name, Is.EqualTo("Клетка 1,1"));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = firstCell });
                InputSystem.Update();
                Assert.That(mouse.leftButton.wasPressedThisFrame, Is.False);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = firstCell }.WithButton(MouseButton.Left));
                InputSystem.Update();
                Assert.That(mouse.leftButton.wasPressedThisFrame, Is.True);
                board.SendMessage("Update");
                Assert.That(board.OccupiedCell, Is.EqualTo(new Vector2Int(0, 0)));

                InputSystem.QueueStateEvent(mouse, new MouseState { position = firstCell });
                InputSystem.Update();
                Vector2 secondCell = camera.WorldToScreenPoint(new Vector3(2f, 0.08f, 2f));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = secondCell }.WithButton(MouseButton.Left));
                InputSystem.Update();
                board.SendMessage("Update");
                Assert.That(board.OccupiedCell, Is.EqualTo(new Vector2Int(4, 4)));

                InputSystem.QueueStateEvent(mouse, new MouseState { position = secondCell });
                InputSystem.Update();
                InputSystem.QueueStateEvent(mouse, new MouseState { position = Vector2.zero }.WithButton(MouseButton.Left));
                InputSystem.Update();
                board.SendMessage("Update");
                Assert.That(board.OccupiedCell, Is.EqualTo(new Vector2Int(4, 4)));

                InputSystem.QueueStateEvent(mouse, new MouseState { position = secondCell }.WithButton(MouseButton.Right));
                InputSystem.Update();
                board.SendMessage("Update");
                Assert.That(board.OccupiedCell, Is.Null);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorMode;
#endif
                InputSystem.settings.updateMode = previousUpdateMode;
                InputSystem.settings.backgroundBehavior = previous;
            }
        }
    }
}
