using System.Collections;
using System.Linq;
using ChangingCard.Battle.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChangingCard.Battle.Tests
{
    /// <summary>Проверяет начало боя, ввод, состояние интерфейса и повторную партию.</summary>
    public sealed class BattleSceneTests
    {
        /// <summary>Выбирает и размещает карты, проводит бой до победы и восстанавливает начальное состояние.</summary>
        [UnityTest]
        public IEnumerator MousePlacesCardsAndEndTurnButtonResolvesBattle()
        {
            yield return SceneManager.LoadSceneAsync("Battle", LoadSceneMode.Single);
            yield return null;

            var controller = Object.FindAnyObjectByType<BattleController>();
            Assert.That(controller, Is.Not.Null);
            Assert.That(Camera.main, Is.Not.Null);
            Assert.That(Object.FindObjectsByType<BattleLaneView>(), Has.Length.EqualTo(10));
            BattleEngine engine = controller.Engine;
            Assert.That(engine.Round, Is.EqualTo(1));
            Assert.That(engine.Boss.GetLane(2).Definition.Id, Is.EqualTo("wr_recruit"));
            Assert.That(engine.Player.Reserve, Has.Count.EqualTo(2));

            var settings = InputSystem.settings;
            var previousBackground = settings.backgroundBehavior;
            var previousMode = settings.updateMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
#if UNITY_EDITOR
            var previousEditorMode = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();

            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                Assert.That(keyboard.tabKey.wasPressedThisFrame, Is.False);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
                InputSystem.Update();
                controller.SendMessage("Update");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());

                ClickLane(controller, mouse, -2f, 1f);
                Assert.That(engine.Player.Reserve, Has.Count.EqualTo(2));

                ClickLane(controller, mouse, -2f, -1f);
                CardInstance swordsman = engine.Player.GetLane(0);
                Assert.That(swordsman.Definition.Id, Is.EqualTo("wr_swordsman"));
                var view = Object.FindObjectsByType<BattleCardView>().Single(card => card.Card == swordsman);
                Assert.That(view.transform.Find("Name").GetComponent<TMP_Text>().text, Is.EqualTo("Мечник"));
                Assert.That(view.transform.Find("Health").GetComponent<TMP_Text>().text, Is.EqualTo("4"));

                ClickLane(controller, mouse, -2f, -1f);
                Assert.That(engine.Player.Reserve, Has.Count.EqualTo(1));
                Assert.That(GameObject.Find("Статус карты").GetComponent<Text>().text, Does.Contain("занята"));

                ClickLane(controller, mouse, -1f, -1f);
                Assert.That(engine.Player.GetLane(1).Definition.Id, Is.EqualTo("wr_recruit"));
                Assert.That(engine.Player.Reserve, Is.Empty);

                Button endTurn = GameObject.Find("EndTurn").GetComponent<Button>();
                ClickButton(endTurn);
                Assert.That(engine.Round, Is.EqualTo(2));
                Assert.That(engine.Player.Health, Is.EqualTo(18));
                Assert.That(engine.Boss.Health, Is.EqualTo(10));
                ClickButton(endTurn);
                Assert.That(engine.Boss.Health, Is.EqualTo(5));
                ClickButton(endTurn);
                Assert.That(engine.Outcome, Is.EqualTo(BattleOutcome.Victory));
                Assert.That(endTurn.interactable, Is.False);
                Assert.That(GameObject.Find("Статус карты").GetComponent<Text>().text, Does.Contain("Победа"));

                ClickButton(GameObject.Find("RestartBattle").GetComponent<Button>());
                Assert.That(controller.Engine, Is.Not.SameAs(engine));
                Assert.That(controller.Engine.Round, Is.EqualTo(1));
                Assert.That(controller.Engine.Player.Reserve, Has.Count.EqualTo(2));
                Assert.That(controller.Engine.Player.GetLane(0), Is.Null);
                Assert.That(endTurn.interactable, Is.True);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
#if UNITY_EDITOR
                settings.editorInputBehaviorInPlayMode = previousEditorMode;
#endif
                settings.updateMode = previousMode;
                settings.backgroundBehavior = previousBackground;
            }
        }

        /// <summary>Передаёт контроллеру нажатие мышью в центре указанной линии.</summary>
        /// <param name="controller">Контроллер активной сцены.</param>
        /// <param name="mouse">Виртуальная мышь теста.</param>
        /// <param name="x">Координата столбца.</param>
        /// <param name="z">Координата ряда.</param>
        private static void ClickLane(BattleController controller, Mouse mouse, float x, float z)
        {
            Vector2 point = Camera.main.WorldToScreenPoint(new Vector3(x, 0.08f, z));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            InputSystem.Update();
            Assert.That(mouse.leftButton.wasPressedThisFrame, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            InputSystem.Update();
            Assert.That(mouse.leftButton.wasPressedThisFrame, Is.True);
            controller.SendMessage("Update");
        }

        /// <summary>Передаёт кнопке стандартное событие клика пользовательского интерфейса.</summary>
        /// <param name="button">Кнопка сцены.</param>
        private static void ClickButton(Button button)
        {
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }
    }
}
