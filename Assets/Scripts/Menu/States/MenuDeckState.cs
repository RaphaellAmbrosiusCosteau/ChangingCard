using ChangingCard.Battle.Presentation;
using ChangingCard.CameraControl;
using ChangingCard.Menu.Deck;
using UnityEngine;

namespace ChangingCard.Menu.States
{
    /// <summary>
    /// Экран колоды: карты коллекции разложены на столе, нажатие на карту выбирает её (описание и увеличенное изображение),
    /// правый клик или Esc снимают выбор, а без выбора — возвращают к столу (с предупреждением о несохранённых изменениях).
    /// Добавление, удаление и сохранение — кнопки экрана (<see cref="DeckBuilderScreen"/>).
    /// </summary>
    public sealed class MenuDeckState : IMenuState
    {
        private readonly MenuController menu;
        private readonly DeckBuilderScreen screen;

        /// <summary>
        /// Создаёт экран колоды.
        /// </summary>
        /// <param name="menu">Контроллер главного меню.</param>
        public MenuDeckState(MenuController menu)
        {
            this.menu = menu;
            screen = new DeckBuilderScreen(menu.Config, menu.Progress, menu.Collection, menu.Hud.Deck, menu.ShowToast, menu.EnterTable);
        }

        /// <summary>Экран колоды (для проверки состояния).</summary>
        internal DeckBuilderScreen Screen => screen;

        /// <inheritdoc />
        public string Hint => "Клик по карте — выбрать · правый клик или Esc — снять выбор / к столу";

        /// <inheritdoc />
        public void Enter()
        {
            menu.Table.SetMenuCardsAway(true);
            menu.SetCameraView(CameraViewController.CameraView.Overview);
            screen.Open();
        }

        /// <inheritdoc />
        public void Exit()
        {
            screen.Hide();
            menu.SetCameraView(CameraViewController.CameraView.Normal);
        }

        /// <inheritdoc />
        public void Tick(float deltaTime)
        {
        }

        /// <inheritdoc />
        public void OnClicked(GameObject target)
        {
            BattleCardView card = target != null ? target.GetComponentInParent<BattleCardView>() : null;
            if (card != null && card.Card == null && card.Definition != null)
            {
                screen.Select(card.Definition);
            }
        }

        /// <inheritdoc />
        public void OnBack()
        {
            if (screen.Selected != null)
            {
                screen.Select(null);
                return;
            }

            screen.Leave();
        }
    }
}
