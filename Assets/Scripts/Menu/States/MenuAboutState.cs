using UnityEngine;

namespace ChangingCard.Menu.States
{
    /// <summary>Модальное состояние меню со сведениями о курсовом проекте.</summary>
    internal sealed class MenuAboutState : IMenuState
    {
        private readonly MenuController menu;

        /// <summary>Создаёт состояние для главного меню.</summary>
        /// <param name="menu">Контроллер, владеющий окном и переходом к столу.</param>
        public MenuAboutState(MenuController menu)
        {
            this.menu = menu;
        }

        /// <inheritdoc />
        public string Hint => string.Empty;

        /// <inheritdoc />
        public void Enter() => menu.Hud.OpenProjectInfo(OnBack);

        /// <inheritdoc />
        public void Exit() => menu.Hud.CloseProjectInfo();

        /// <inheritdoc />
        public void Tick(float deltaTime) { }

        /// <inheritdoc />
        public void OnClicked(GameObject target) { }

        /// <inheritdoc />
        public void OnBack() => menu.EnterTable();
    }
}
