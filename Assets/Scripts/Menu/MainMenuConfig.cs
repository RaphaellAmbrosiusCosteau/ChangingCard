using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Menu
{
    /// <summary>
    /// Конфигурация главного меню: карты, лежащие на столе, слева направо, и их действия.
    /// Позволяет менять надписи и порядок карт без изменения кода.
    /// </summary>
    [CreateAssetMenu(fileName = "MainMenuConfig", menuName = "ChangingCard/Main Menu Config")]
    public sealed class MainMenuConfig : ScriptableObject
    {
        [Tooltip("Карты на столе слева направо.")]
        [SerializeField] private List<MenuCardDefinition> tableCards = new List<MenuCardDefinition>();

        /// <summary>Карты на столе слева направо.</summary>
        public IReadOnlyList<MenuCardDefinition> TableCards => tableCards;

        /// <summary>
        /// Стандартный набор карт стола.
        /// </summary>
        public static List<MenuCardDefinition> DefaultCards()
        {
            return new List<MenuCardDefinition>
            {
                new MenuCardDefinition("Выбор босса", MenuCardAction.ChooseBoss),
                new MenuCardDefinition("Колода", MenuCardAction.EditDeck),
                new MenuCardDefinition("Активный предмет", MenuCardAction.ChooseItem),
                new MenuCardDefinition("Начать бой", MenuCardAction.StartBattle),
                new MenuCardDefinition("Сброс прогресса", MenuCardAction.ResetProgress),
                new MenuCardDefinition("Выход", MenuCardAction.Quit)
            };
        }

        /// <summary>
        /// Задаёт карты стола (для настройки сцены).
        /// </summary>
        /// <param name="cards">Карты, участвующие в операции.</param>
        public void Configure(IEnumerable<MenuCardDefinition> cards)
        {
            tableCards = new List<MenuCardDefinition>(cards);
        }
    }
}
