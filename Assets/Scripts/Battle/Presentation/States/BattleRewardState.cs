using ChangingCard.CameraControl;

namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Бой выигран впервые и показан экран награды (<see cref="BossRewardScreen"/>): игровые действия и смена ракурса
    /// недоступны, остаётся только кнопка возврата к главному столу на самом экране.
    /// </summary>
    public sealed class BattleRewardState : BattleState
    {
        /// <summary>
        /// Создаёт состояние экрана награды.
        /// </summary>
        /// <param name="controller">Контроллер, управляющий операцией.</param>
        public BattleRewardState(BattleController controller) : base(controller)
        {
        }

        /// <inheritdoc />
        public override string Hint => string.Empty;

        /// <inheritdoc />
        public override void Enter()
        {
            Controller.Hand.Lower();
            Controller.SetCameraView(CameraViewController.CameraView.Normal);
        }
    }
}
