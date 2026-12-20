using UnityEngine;

namespace ChangingCard.Menu.States
{
    /// <summary>
    /// Главный стол: карты меню лежат в ряд, нажатие на карту открывает её раздел.
    /// Недоступная функция отвечает покачиванием карты и сообщением.
    /// </summary>
    public sealed class MenuTableState : IMenuState
    {
        private readonly MenuController menu;

        /// <summary>
        /// Создаёт состояние стола.
        /// </summary>
        /// <param name="menu">Контроллер главного меню.</param>
        public MenuTableState(MenuController menu)
        {
            this.menu = menu;
        }

        /// <inheritdoc />
        public string Hint => "Выберите карту на столе";

        /// <inheritdoc />
        public void Enter()
        {
            menu.Table.SetMenuCardsAway(false);
            menu.RefreshTableInfo();
            menu.Hud.ShowAboutButton(true);
        }

        /// <inheritdoc />
        public void Exit()
        {
            menu.Hud.ShowAboutButton(false);
        }

        /// <inheritdoc />
        public void Tick(float deltaTime)
        {
        }

        /// <inheritdoc />
        public void OnClicked(GameObject target)
        {
            MenuCard card = target != null ? target.GetComponentInParent<MenuCard>() : null;
            if (card == null || card.Definition == null)
            {
                return;
            }

            if (!card.IsPlayable)
            {
                card.PlayUnavailableFeedback();
                menu.ShowToast("Пока недоступно", true);
                return;
            }

            menu.Open(card.Definition.Action);
        }

        /// <inheritdoc />
        public void OnBack()
        {
        }
    }
}
