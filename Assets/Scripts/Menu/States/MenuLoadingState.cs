using UnityEngine;

namespace ChangingCard.Menu.States
{
    /// <summary>
    /// Загрузка сцены боя: ввод игнорируется, пока сцена загружается.
    /// Если сцену загрузить нельзя, меню возвращается к столу с сообщением.
    /// </summary>
    public sealed class MenuLoadingState : IMenuState
    {
        private readonly MenuController menu;
        private readonly string sceneName;

        /// <summary>
        /// Создаёт состояние загрузки указанной сцены.
        /// </summary>
        /// <param name="menu">Контроллер меню.</param>
        /// <param name="sceneName">Имя сцены из Build Settings.</param>
        public MenuLoadingState(MenuController menu, string sceneName)
        {
            this.menu = menu;
            this.sceneName = sceneName;
        }

        /// <inheritdoc />
        public string Hint => "Раздаём карты…";

        /// <inheritdoc />
        public void Enter()
        {
            menu.Table.SetMenuCardsAway(true);
            if (!menu.SceneLoader.TryLoad(sceneName))
            {
                menu.ShowToast($"Сцена боя «{sceneName}» недоступна", true);
                menu.EnterTable();
            }
        }

        /// <inheritdoc />
        public void Exit()
        {
        }

        /// <inheritdoc />
        public void Tick(float deltaTime)
        {
        }

        /// <inheritdoc />
        public void OnClicked(GameObject target)
        {
        }

        /// <inheritdoc />
        public void OnBack()
        {
        }
    }
}
