using ChangingCard.CameraControl;

namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Взгляд на стол с опущенной рукой — обычный ракурс или обзор стола.
    /// Сохраняет привычное управление салуна: W — обзор стола, S — обратно к обычному ракурсу;
    /// S из обычного ракурса — взгляд вниз, на руку (как в главном меню).
    /// Нажатие на свою карту с активируемой способностью (шаг, ловушка, возврат из сброса…) предлагает её применить
    /// или объясняет, почему сейчас нельзя.
    /// </summary>
    public sealed class BattleTableState : BattleState
    {
        private readonly CameraViewController.CameraView view;

        /// <summary>
        /// Создаёт состояние для указанного ракурса (Normal или Overview).
        /// </summary>
        /// <param name="controller">Контроллер, управляющий операцией.</param>
        /// <param name="view">Запрошенный ракурс или объект представления.</param>
        public BattleTableState(BattleController controller, CameraViewController.CameraView view) : base(controller)
        {
            this.view = view == CameraViewController.CameraView.Overview ? view : CameraViewController.CameraView.Normal;
        }

        /// <inheritdoc />
        public override bool AllowsCommands => true;

        /// <inheritdoc />
        public override string Hint => view == CameraViewController.CameraView.Overview
            ? "S — назад"
            : "W — обзор · S — рука";

        /// <inheritdoc />
        public override void Enter()
        {
            Controller.SetCameraView(view);
            Controller.Hand.Lower();
        }

        /// <inheritdoc />
        public override void OnViewUp()
        {
            if (view == CameraViewController.CameraView.Normal)
            {
                Controller.EnterTable(CameraViewController.CameraView.Overview);
            }
        }

        /// <inheritdoc />
        public override void OnViewDown()
        {
            if (view == CameraViewController.CameraView.Overview)
            {
                Controller.EnterTable(CameraViewController.CameraView.Normal);
            }
            else
            {
                Controller.EnterHand();
            }
        }

        /// <inheritdoc />
        public override void OnCardClicked(BattleCardView card)
        {
            CardInstance instance = card.Card;
            if (instance.Owner == BattleSide.Player && instance.IsOnBoard && instance.FindActivated() >= 0
                && Controller.Engine.Phase == BattlePhase.PlayerTurn)
            {
                Controller.TryActivate(card);
            }
        }
    }
}
