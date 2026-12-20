using System;
using ChangingCard.CameraControl;

namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Выбор линии стола для способности: шаг карты в соседнюю линию, ловушка на линию противника, линия для эффекта
    /// розыгрыша. Подсвечены только допустимые линии нужной стороны, линия под указателем — ярче; недопустимый выбор
    /// объясняется. Повторное нажатие на выбранную карту, S, правая кнопка мыши или «Отмена» отменяют выбор, ничего не тратя.
    /// </summary>
    public sealed class BattleLaneTargetState : BattleState
    {
        private readonly BattleSide side;
        private readonly string prompt;
        private readonly Func<int, ActionResult> validate;
        private readonly Func<int, ActionResult> execute;
        private readonly BattleCardView card;
        private readonly Action onCancel;
        private readonly Action onSuccess;
        private bool committed;

        /// <summary>
        /// Создаёт состояние выбора линии.
        /// </summary>
        /// <param name="controller">Контроллер боя.</param>
        /// <param name="side">Сторона, линию которой нужно выбрать.</param>
        /// <param name="prompt">Что нужно выбрать.</param>
        /// <param name="validate">Проверка линии без изменения состояния.</param>
        /// <param name="execute">Действие с выбранной линией.</param>
        /// <param name="card">Карта, чья способность применяется (подсвечивается).</param>
        /// <param name="onCancel">Что делать при отмене.</param>
        /// <param name="onSuccess">Что делать после успешного действия.</param>
        public BattleLaneTargetState(BattleController controller, BattleSide side, string prompt, Func<int, ActionResult> validate,
                                     Func<int, ActionResult> execute, BattleCardView card, Action onCancel, Action onSuccess) : base(controller)
        {
            this.side = side;
            this.prompt = prompt;
            this.validate = validate;
            this.execute = execute;
            this.card = card;
            this.onCancel = onCancel;
            this.onSuccess = onSuccess;
        }

        /// <inheritdoc />
        public override string Hint => $"{prompt} · ПКМ — отмена";

        /// <inheritdoc />
        public override void Enter()
        {
            Controller.Hand.Lower();
            Controller.SetCameraView(CameraViewController.CameraView.Overview);
            if (card != null)
            {
                card.SetHighlight(BattleCardView.Highlight.Selected);
            }

            HighlightLanes(-1);
            Controller.Hud.SetCancelVisible(true);
        }

        /// <inheritdoc />
        public override void Exit()
        {
            Controller.Board.ClearLaneHighlights();
            if (card != null)
            {
                card.SetHighlight(BattleCardView.Highlight.None);
            }

            Controller.Hud.SetCancelVisible(false);
        }

        /// <inheritdoc />
        public override void OnViewDown()
        {
            onCancel();
        }

        /// <inheritdoc />
        public override void OnCancel()
        {
            onCancel();
        }

        /// <inheritdoc />
        public override void OnLaneHovered(BattleLaneView lane)
        {
            HighlightLanes(lane != null && lane.Side == side ? lane.LaneIndex : -1);
        }

        /// <inheritdoc />
        public override void OnCardClicked(BattleCardView clicked)
        {
            if (clicked == card)
            {
                onCancel();
                return;
            }

            // Клик по карте на столе равносилен клику по её линии.
            if (clicked.Card != null && clicked.Card.IsOnBoard)
            {
                BattleLaneView lane = Controller.Board.GetLane(clicked.Card.Owner, clicked.Card.Lane);
                if (lane != null)
                {
                    OnLaneClicked(lane);
                }
            }
        }

        /// <inheritdoc />
        public override void OnLaneClicked(BattleLaneView lane)
        {
            if (committed)
            {
                return;
            }

            if (lane.Side != side)
            {
                Controller.Refuse(side == BattleSide.Player ? "Выберите линию на своей стороне стола (ближний ряд)" : "Выберите линию противника (дальний ряд)", card);
                return;
            }

            ActionResult check = validate(lane.LaneIndex);
            if (!check.Success)
            {
                Controller.Refuse(check.Reason, card);
                return;
            }

            ActionResult result = execute(lane.LaneIndex);
            if (!result.Success)
            {
                Controller.Refuse(result.Reason, card);
                return;
            }

            committed = true;
            onSuccess();
        }

        /// <summary>
        /// Подсвечивает допустимые линии нужной стороны; линия под указателем — ярче.
        /// </summary>
        /// <param name="hoveredLane">Линия под указателем.</param>
        private void HighlightLanes(int hoveredLane)
        {
            for (int lane = 0; lane < Controller.Engine.Rules.LaneCount; lane++)
            {
                BattleLaneView view = Controller.Board.GetLane(side, lane);
                if (view == null)
                {
                    continue;
                }

                BattleLaneView.Highlight highlight = !validate(lane).Success ? BattleLaneView.Highlight.None
                    : lane == hoveredLane ? BattleLaneView.Highlight.Selected : BattleLaneView.Highlight.Available;
                if (view.CurrentHighlight != highlight)
                {
                    view.SetHighlight(highlight);
                }
            }
        }
    }
}
