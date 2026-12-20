using System;
using ChangingCard.Battle.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChangingCard.Menu
{
    /// <summary>Модальные сведения о курсовом проекте в стиле главного меню.</summary>
    internal sealed class ProjectInfoWindow
    {
        private readonly GameObject overlay;
        private readonly Button closeButton;
        private Action closeRequested;

        /// <summary>Создаёт скрытое окно и перехватывающий указатель фон.</summary>
        /// <param name="kit">Общие примитивы интерфейса меню.</param>
        /// <param name="parent">Корневой холст меню.</param>
        public ProjectInfoWindow(HudKit kit, RectTransform parent)
        {
            RectTransform shade = kit.Fill(parent, "ProjectInfoWindow");
            overlay = shade.gameObject;
            shade.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.045f, 0.035f, 0.82f);

            var center = new Vector2(0.5f, 0.5f);
            RectTransform panel = kit.Rect(shade, "Panel", center, center, Vector2.zero, new Vector2(560f, 300f));
            panel.gameObject.AddComponent<Image>().color = new Color(0.15f, 0.105f, 0.075f, 1f);
            kit.Label(panel, "Title", 32, TextAnchor.MiddleCenter, FontStyle.Bold,
                      new Vector2(0f, 93f), new Vector2(500f, 48f), center, center).text = "О курсовом проекте";
            kit.Label(panel, "Topic", 26, TextAnchor.MiddleCenter, FontStyle.Normal,
                      new Vector2(0f, 30f), new Vector2(500f, 48f), center, center).text = "Карточная игра на Unity";
            kit.Label(panel, "Author", 22, TextAnchor.MiddleCenter, FontStyle.Normal,
                      new Vector2(0f, -20f), new Vector2(500f, 40f), center, center).text = "Исполнитель — Мусин";

            HudButton button = kit.TextButton(panel, "Close", center, center, new Vector2(0f, -92f),
                                              new Vector2(180f, 48f), 22, TextAnchor.MiddleCenter, true,
                                              () => closeRequested?.Invoke());
            button.Label.text = "Закрыть";
            closeButton = button.Button;
            Hide();
        }

        /// <summary>Показывает окно и переводит фокус на кнопку закрытия.</summary>
        /// <param name="close">Обработчик закрытия.</param>
        public void Show(Action close)
        {
            closeRequested = close;
            overlay.SetActive(true);
            closeButton.Select();
        }

        /// <summary>Скрывает окно и освобождает фокус, если он ещё принадлежит кнопке.</summary>
        public void Hide()
        {
            EventSystem events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject == closeButton.gameObject)
            {
                events.SetSelectedGameObject(null);
            }

            overlay.SetActive(false);
            closeRequested = null;
        }
    }
}
