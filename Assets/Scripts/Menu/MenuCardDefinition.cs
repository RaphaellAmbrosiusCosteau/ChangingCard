using System;
using UnityEngine;

namespace ChangingCard.Menu
{
    /// <summary>
    /// Что открывает карта на столе главного меню.
    /// </summary>
    public enum MenuCardAction
    {
        /// <summary>Функция пока недоступна: карта покачивается, показывается сообщение.</summary>
        Unavailable = 0,

        /// <summary>Начать бой с выбранными противником, колодой и предметом.</summary>
        StartBattle = 1,

        /// <summary>Выбор противника.</summary>
        ChooseBoss = 2,

        /// <summary>Редактирование личной колоды.</summary>
        EditDeck = 3,

        /// <summary>Выбор активного предмета.</summary>
        ChooseItem = 4,

        /// <summary>Сброс прогресса (с подтверждением).</summary>
        ResetProgress = 5,

        /// <summary>Выход из игры.</summary>
        Quit = 6
    }

    /// <summary>
    /// Описание одной карты на столе главного меню: надпись и действие.
    /// </summary>
    [Serializable]
    public sealed class MenuCardDefinition
    {
        [Tooltip("Текст на карте.")]
        [SerializeField] private string label;

        [Tooltip("Что открывает карта.")]
        [SerializeField] private MenuCardAction action;

        /// <summary>
        /// Создаёт описание карты (для настройки сцены).
        /// </summary>
        /// <param name="label">Текстовая подпись.</param>
        /// <param name="action">Действие, которое необходимо выполнить или показать.</param>
        public MenuCardDefinition(string label, MenuCardAction action)
        {
            this.label = label;
            this.action = action;
        }

        /// <summary>Текст на карте.</summary>
        public string Label => label;

        /// <summary>Что открывает карта.</summary>
        public MenuCardAction Action => action;

        /// <summary>Доступна ли функция карты.</summary>
        public bool IsPlayable => action != MenuCardAction.Unavailable;
    }
}
