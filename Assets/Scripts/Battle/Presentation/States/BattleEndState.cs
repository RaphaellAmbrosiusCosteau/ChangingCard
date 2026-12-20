using ChangingCard.CameraControl;

namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Бой окончен: показан итог, игровые действия недоступны. Можно осматривать стол (W/S)
    /// и выбрать «Сыграть снова» или «В главное меню».
    /// </summary>
    public sealed class BattleEndState : BattleState
    {
        /// <summary>
        /// Создаёт состояние окончания боя.
        /// </summary>
        /// <param name="controller">Контроллер, управляющий операцией.</param>
        public BattleEndState(BattleController controller) : base(controller)
        {
        }

        /// <inheritdoc />
        public override string Hint => "W / S — осмотреть стол";

        /// <inheritdoc />
        public override void Enter()
        {
            Controller.Hand.Lower();
            Controller.SetCameraView(CameraViewController.CameraView.Normal);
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
