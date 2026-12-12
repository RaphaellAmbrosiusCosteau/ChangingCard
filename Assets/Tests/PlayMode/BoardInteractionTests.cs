using System.Collections;
using System.Linq;
using ChangingCard.Battle;
using ChangingCard.Battle.Presentation;
using ChangingCard.Prototype;
using NUnit.Framework;
using TMPro;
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
        /// <summary>Проверяет размещение, возврат, переключение и характеристики двух экземпляров.</summary>
        [UnityTest]
        public IEnumerator MousePlacesMovesAndReturnsCardAndTabChangesDefinition()
        {
            yield return SceneManager.LoadSceneAsync("BoardPrototype", LoadSceneMode.Single);
            yield return null;

            BoardInteraction board = Object.FindAnyObjectByType<BoardInteraction>();
            Camera camera = Camera.main;
            Assert.That(board, Is.Not.Null);
            Assert.That(camera, Is.Not.Null);
            Assert.That(Object.FindObjectsByType<BoxCollider>().Count(cell => cell.enabled), Is.EqualTo(25));
            BattleCardView card = Object.FindAnyObjectByType<BattleCardView>();
            Assert.That(card, Is.Not.Null);
            AssertCard(card, "wr_recruit", "Новобранец", 1, 2, 1);
            CardInstance recruit = card.Card;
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
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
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
                InputSystem.QueueStateEvent(mouse, new MouseState { position = firstCell }.WithButton(MouseButton.Left));
                InputSystem.Update();
                board.SendMessage("Update");
                Assert.That(board.OccupiedCell, Is.EqualTo(new Vector2Int(0, 0)));
                Assert.That(card.Card, Is.SameAs(recruit));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                Assert.That(keyboard.tabKey.wasPressedThisFrame, Is.False);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
                InputSystem.Update();
                Assert.That(keyboard.tabKey.wasPressedThisFrame, Is.True);
                board.SendMessage("Update");
                Assert.That(board.OccupiedCell, Is.Null);
                Assert.That(card.Card.Id, Is.Not.EqualTo(recruit.Id));
                AssertCard(card, "wr_swordsman", "Мечник", 3, 3, 4);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
                InputSystem.Update();
                board.SendMessage("Update");
                Assert.That(card.Card, Is.SameAs(recruit));
                AssertCard(card, "wr_recruit", "Новобранец", 1, 2, 1);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorMode;
#endif
                InputSystem.settings.updateMode = previousUpdateMode;
                InputSystem.settings.backgroundBehavior = previous;
            }
        }

        /// <summary>Сверяет исходные характеристики с надписями и портретом на префабе.</summary>
        /// <param name="view">Представление проверяемой карты.</param>
        /// <param name="id">Ожидаемый постоянный идентификатор.</param>
        /// <param name="cardName">Ожидаемое имя карты.</param>
        /// <param name="cost">Ожидаемая стоимость.</param>
        /// <param name="attack">Ожидаемая атака.</param>
        /// <param name="health">Ожидаемое здоровье.</param>
        private static void AssertCard(BattleCardView view, string id, string cardName, int cost, int attack, int health)
        {
            CardInstance card = view.Card;
            Assert.That(card.Definition.Id, Is.EqualTo(id));
            Assert.That(card.Definition.Cost, Is.EqualTo(cost));
            Assert.That(card.BaseAttack, Is.EqualTo(attack));
            Assert.That(card.Health, Is.EqualTo(health));
            Assert.That(card.MaxHealth, Is.EqualTo(health));

            Transform face = view.transform;
            TMP_Text nameText = face.Find("Name").GetComponent<TMP_Text>();
            Assert.That(nameText.text, Is.EqualTo(cardName));
            Assert.That(nameText.font.HasCharacters(cardName, out uint[] missing, true, true),
                        Is.True, () => $"Отсутствующие символы: {string.Join(", ", missing)}");
            Assert.That(face.Find("Status").GetComponent<TMP_Text>().text, Is.EqualTo(card.Definition.Role));
            Assert.That(face.Find("Cost").GetComponent<TMP_Text>().text, Is.EqualTo(cost.ToString()));
            Assert.That(face.Find("Attack").GetComponent<TMP_Text>().text, Is.EqualTo(attack.ToString()));
            Assert.That(face.Find("Health").GetComponent<TMP_Text>().text, Is.EqualTo(health.ToString()));

            Renderer portrait = face.Find("Portrait").GetComponent<Renderer>();
            var properties = new MaterialPropertyBlock();
            portrait.GetPropertyBlock(properties);
            Assert.That(card.Definition.Portrait, Is.Not.Null);
            Assert.That(properties.GetTexture("_MainTex"), Is.SameAs(card.Definition.Portrait));
        }
    }
}
