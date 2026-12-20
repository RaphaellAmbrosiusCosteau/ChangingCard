using System.Collections;
using System.Linq;
using ChangingCard.Battle.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChangingCard.Battle.Tests
{
    /// <summary>Проверяет начало боя, ввод, состояние интерфейса и повторную партию.</summary>
    public sealed class BattleSceneTests
    {
        /// <summary>Выбирает карту из руки, расходует энергию, добирает карту и начинает новую партию.</summary>
        [UnityTest]
        public IEnumerator MousePlaysCardFromHandAndEndTurnDrawsNextCard()
        {
            yield return SceneManager.LoadSceneAsync("Saloon", LoadSceneMode.Single);
            yield return null;

            var controller = Object.FindAnyObjectByType<BattleController>();
            Assert.That(controller, Is.Not.Null);
            Assert.That(Camera.main, Is.Not.Null);
            Assert.That(Object.FindObjectsByType<BattleLaneView>(), Has.Length.EqualTo(10));
            Assert.That(GameObject.Find("BarCounter"), Is.Not.Null);
            Assert.That(GameObject.Find("BackBarDressing"), Is.Not.Null);
            Renderer bossPortrait = GameObject.Find("BossPortrait").GetComponent<Renderer>();
            Assert.That(bossPortrait.sharedMaterial.shader.name, Does.Contain("Ink Paper"));
            Assert.That(GraphicsSettings.currentRenderPipeline, Is.Not.Null);
            Assert.That(GraphicsSettings.currentRenderPipeline.GetType().Name, Is.EqualTo("UniversalRenderPipelineAsset"));
            BattleEngine engine = controller.Engine;
            Assert.That(engine.Round, Is.EqualTo(1));
            Assert.That(engine.BossPhases.Count, Is.EqualTo(3));
            Assert.That(engine.Boss.Health, Is.EqualTo(15));
            Assert.That(engine.Player.Hand, Has.Count.EqualTo(4));
            Assert.That(engine.Player.Deck.Count, Is.EqualTo(14));
            Assert.That(engine.Player.Energy, Is.EqualTo(engine.Rules.StartingEnergy));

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
                CardInstance selected = engine.Player.Hand.First(card =>
                    engine.CanPlayAt(card, 0).Success &&
                    (engine.GetPlayChoiceKind(card, 0) == AbilityChoiceKind.None || engine.CheckPlayChoice(card, 0, engine.SuggestPlayChoice(card, 0)).Success));
                int initialIndex = engine.Player.Hand.ToList().IndexOf(selected);
                int handCount = engine.Player.Hand.Count;
                int energy = engine.Player.Energy;
                int cost = engine.GetPlayCost(selected);
                for (int i = 0; i < initialIndex; i++)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    InputSystem.Update();
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
                    InputSystem.Update();
                    controller.SendMessage("Update");
                }

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                ClickLane(controller, mouse, BattleSide.Boss, 0);
                Assert.That(engine.Player.Hand, Has.Count.EqualTo(handCount));

                ClickLane(controller, mouse, BattleSide.Player, 0);
                Assert.That(engine.Player.GetLane(0), Is.SameAs(selected));
                CollectionAssert.DoesNotContain(engine.Player.Hand.ToList(), selected);
                Assert.That(engine.Player.Energy, Is.LessThanOrEqualTo(energy - cost));
                var view = Object.FindObjectsByType<BattleCardView>().Single(card => card.Card == selected);
                Assert.That(view.transform.Find("Name").GetComponent<TMP_Text>().text, Is.EqualTo(selected.Definition.DisplayName));
                Assert.That(view.transform.Find("Health").GetComponent<TMP_Text>().text, Is.EqualTo(selected.Health.ToString()));
                var lane = Object.FindObjectsByType<BattleLaneView>()
                    .Single(item => item.Side == BattleSide.Player && item.LaneIndex == 0);
                Assert.That(Vector3.Distance(view.transform.position, lane.CardPosition), Is.LessThan(0.001f));
                var portraitProperties = new MaterialPropertyBlock();
                view.transform.Find("Portrait").GetComponent<Renderer>().GetPropertyBlock(portraitProperties);
                Assert.That(portraitProperties.GetTexture("_BaseMap"), Is.SameAs(selected.Definition.Portrait));

                int countAfterPlay = engine.Player.Hand.Count;
                ClickLane(controller, mouse, BattleSide.Player, 0);
                Assert.That(engine.Player.Hand, Has.Count.EqualTo(countAfterPlay));

                Button endTurn = GameObject.Find("EndTurn").GetComponent<Button>();
                int deckBefore = engine.Player.Deck.Count;
                ClickButton(endTurn);
                Assert.That(engine.Round, Is.EqualTo(2));
                Assert.That(engine.Player.Deck.Count, Is.LessThan(deckBefore));

                ClickButton(GameObject.Find("RestartBattle").GetComponent<Button>());
                Assert.That(controller.Engine, Is.Not.SameAs(engine));
                Assert.That(controller.Engine.Round, Is.EqualTo(1));
                Assert.That(controller.Engine.Player.Hand, Has.Count.EqualTo(4));
                Assert.That(controller.Engine.Player.GetLane(0), Is.Null);
                Assert.That(endTurn.interactable, Is.True);
                GameObject rig = GameObject.Find("CameraRig");
                Transform overview = rig.transform.Find("ViewPoint_Overview");
                Transform normal = rig.transform.Find("ViewPoint_Normal");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                InputSystem.Update();
                rig.SendMessage("Update");
                yield return WaitForCamera(overview);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                InputSystem.Update();
                rig.SendMessage("Update");
                yield return WaitForCamera(normal);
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
        /// <param name="side">Сторона выбранной линии.</param>
        /// <param name="index">Индекс линии в ряду.</param>
        private static void ClickLane(BattleController controller, Mouse mouse, BattleSide side, int index)
        {
            var lane = Object.FindObjectsByType<BattleLaneView>()
                .Single(item => item.Side == side && item.LaneIndex == index);
            Bounds bounds = lane.GetComponent<BoxCollider>().bounds;
            var target = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            Vector3 projected = Camera.main.WorldToScreenPoint(target);
            Assert.That(projected.z, Is.GreaterThan(0f));
            Vector2 point = projected;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            InputSystem.Update();
            Assert.That(mouse.leftButton.wasPressedThisFrame, Is.False);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            InputSystem.Update();
            Assert.That(mouse.leftButton.wasPressedThisFrame, Is.True);
            controller.SendMessage("Update");
        }

        /// <summary>Проверяет, что камера доходит до исходной точки ракурса.</summary>
        /// <param name="view">Точка ракурса в салуне.</param>
        private static IEnumerator WaitForCamera(Transform view)
        {
            float deadline = Time.realtimeSinceStartup + 4f;
            while (Vector3.Distance(Camera.main.transform.position, view.position) > 0.02f
                   && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(Vector3.Distance(Camera.main.transform.position, view.position), Is.LessThanOrEqualTo(0.02f));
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
