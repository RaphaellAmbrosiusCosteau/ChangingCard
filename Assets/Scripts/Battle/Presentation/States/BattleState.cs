namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Состояние взаимодействия в бою (по образцу состояний главного меню). Каждое состояние само решает,
    /// что означают W и S, отмена, наведение и нажатия на карты и линии, поэтому одно нажатие
    /// никогда не запускает несколько несовместимых действий. По умолчанию все реакции пустые.
    /// </summary>
    public abstract class BattleState
    {
        /// <summary>
        /// Создаёт состояние для контроллера боя.
        /// </summary>
        /// <param name="controller">Контроллер, управляющий операцией.</param>
        protected BattleState(BattleController controller)
        {
            Controller = controller;
        }

        /// <summary>Контроллер боя.</summary>
        protected BattleController Controller { get; }

        /// <summary>
        /// Разрешены ли общие команды хода: расходники, активный предмет, завершение хода.
        /// </summary>
        public virtual bool AllowsCommands => false;

        /// <summary>Подсказка управления для этого состояния.</summary>
        public abstract string Hint { get; }

        /// <summary>Вход в состояние.</summary>
        public virtual void Enter()
        {
        }

        /// <summary>Выход из состояния.</summary>
        public virtual void Exit()
        {
        }

        /// <summary>W — взгляд вверх / к столу.</summary>
        public virtual void OnViewUp()
        {
        }

        /// <summary>S — взгляд вниз / назад.</summary>
        public virtual void OnViewDown()
        {
        }

        /// <summary>Отмена (правая кнопка мыши или кнопка «Отмена»).</summary>
        public virtual void OnCancel()
        {
        }

        /// <summary>Указатель перешёл на другую линию стола (null — ни на какую).</summary>
        /// <param name="lane">Индекс линии боя.</param>
        public virtual void OnLaneHovered(BattleLaneView lane)
        {
        }

        /// <summary>Нажатие на карту (в руке или на столе).</summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public virtual void OnCardClicked(BattleCardView card)
        {
        }

        /// <summary>Нажатие на линию стола.</summary>
        /// <param name="lane">Индекс линии боя.</param>
        public virtual void OnLaneClicked(BattleLaneView lane)
        {
        }
    }
}
