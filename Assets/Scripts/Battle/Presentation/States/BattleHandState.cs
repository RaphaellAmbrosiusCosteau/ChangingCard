using ChangingCard.CameraControl;

namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Просмотр руки (как в главном меню): рука поднята, карты держат кисти персонажа, камера смотрит на карты.
    /// Наведение выдвигает карту; выбор карты, которую можно сыграть, переводит к выбору линии,
    /// а при невозможности розыгрыша объясняет причину. W — взгляд вверх, на стол. Просмотр ничего не тратит.
    /// </summary>
    public sealed class BattleHandState : BattleState
    {
        /// <summary>
        /// Создаёт состояние просмотра руки.
        /// </summary>
        /// <param name="controller">Контроллер, управляющий операцией.</param>
        public BattleHandState(BattleController controller) : base(controller)
        {
        }

        /// <inheritdoc />
        public override bool AllowsCommands => true;

        /// <inheritdoc />
        public override string Hint => "Выберите карту · ПКМ по значку — описание · W — стол";

        /// <inheritdoc />
        public override void Enter()
        {
            Controller.SetCameraView(CameraViewController.CameraView.Hand);
            Controller.Hand.Raise();
        }

        /// <inheritdoc />
        public override void OnViewUp()
        {
            Controller.EnterTable(CameraViewController.CameraView.Normal);
        }

        /// <inheritdoc />
        public override void OnCardClicked(BattleCardView card)
        {
            if (card.Card.Owner != BattleSide.Player || card.Card.IsOnBoard)
            {
                return;
            }

            ActionResult result = Controller.Engine.CanPlay(card.Card);
            if (result.Success)
            {
                Controller.EnterPlacement(card);
            }
            else
            {
                Controller.Refuse(result.Reason, card);
            }
        }
    }
}
