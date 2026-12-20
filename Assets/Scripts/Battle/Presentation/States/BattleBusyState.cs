using ChangingCard.CameraControl;

namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Проигрывание событий (раздача, ход босса, бой): игровые команды недоступны,
    /// но игрок может переключать ракурс W/S, чтобы следить за столом. Выход выполняет контроллер
    /// по окончании проигрывания.
    /// </summary>
    public sealed class BattleBusyState : BattleState
    {
        private readonly string hint;

        /// <summary>
        /// Создаёт состояние ожидания с подсказкой.
        /// </summary>
        /// <param name="controller">Контроллер, управляющий операцией.</param>
        /// <param name="hint">Краткая подсказка для пользователя.</param>
        public BattleBusyState(BattleController controller, string hint) : base(controller)
        {
            this.hint = hint;
        }

        /// <inheritdoc />
        public override string Hint => hint;

        /// <inheritdoc />
        public override void Enter()
        {
            Controller.Hand.Lower();
        }

        /// <inheritdoc />
        public override void OnViewUp()
        {
            Controller.SetCameraView(CameraViewController.CameraView.Overview);
        }

        /// <inheritdoc />
        public override void OnViewDown()
        {
            Controller.SetCameraView(CameraViewController.CameraView.Normal);
        }

    }
}
