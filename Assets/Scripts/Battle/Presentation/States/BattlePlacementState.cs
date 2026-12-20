using ChangingCard.CameraControl;

namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Выбор линии для выбранной карты: карта в держателе, камера над столом, подсвечены только свободные линии,
    /// линия под указателем — чуть ярче. Клик по допустимой линии сразу разыгрывает карту (энергия списывается
    /// один раз движком), без отдельного подтверждения; карте со способностью розыгрыша, которой нужен выбор
    /// (карта, линия противника, карта сброса), затем предлагается выбрать. Подсказка называет способность карты.
    /// Клик по занятой или чужой линии объясняет отказ и ничего не тратит.
    /// S, правая кнопка мыши или «Отмена» возвращают карту в руку.
    /// </summary>
    public sealed class BattlePlacementState : BattleState
    {
        private readonly BattleCardView card;
        private bool committed;

        /// <summary>
        /// Создаёт состояние выбора линии.
        /// </summary>
        /// <param name="controller">Контроллер боя.</param>
        /// <param name="card">Выбранная карта из руки.</param>
        public BattlePlacementState(BattleController controller, BattleCardView card) : base(controller)
        {
            this.card = card;
        }

        /// <inheritdoc />
        public override string Hint => card.Definition != null && card.Definition.HasAbilities
            ? $"{card.Definition.ShortAbilityText} · выберите линию · ПКМ — вернуть в руку"
            : "Выберите линию · ПКМ — вернуть в руку";

        /// <inheritdoc />
        public override void Enter()
        {
            Controller.Hand.Hold(card);
            Controller.Hand.Lower();
            Controller.SetCameraView(CameraViewController.CameraView.Overview);
            card.SetHighlight(BattleCardView.Highlight.Selected);
            HighlightLanes(-1);
            Controller.Hud.SetCancelVisible(true);
        }

        /// <inheritdoc />
        public override void Exit()
        {
            Controller.Board.ClearLaneHighlights();
            Controller.Hud.SetCancelVisible(false);
            card.SetHighlight(BattleCardView.Highlight.None);
        }

        /// <inheritdoc />
        public override void OnViewDown()
        {
            Cancel();
        }

        /// <inheritdoc />
        public override void OnCancel()
        {
            Cancel();
        }

        /// <inheritdoc />
        public override void OnLaneHovered(BattleLaneView lane)
        {
            HighlightLanes(lane != null && lane.Side == BattleSide.Player ? lane.LaneIndex : -1);
        }

        /// <inheritdoc />
        public override void OnLaneClicked(BattleLaneView lane)
        {
            if (committed)
            {
                return;
            }

            if (lane.Side != BattleSide.Player)
            {
                Controller.Refuse("Карту можно положить только на свою сторону стола (ближний ряд)", card);
                return;
            }

            ActionResult result = Controller.Engine.CanPlayAt(card.Card, lane.LaneIndex);
            if (!result.Success)
            {
                Controller.Refuse(result.Reason, card);
                return;
            }

            if (Controller.Engine.GetPlayChoiceKind(card.Card, lane.LaneIndex) != AbilityChoiceKind.None)
            {
                committed = true;
                Controller.EnterPlayChoice(card, lane.LaneIndex);
                return;
            }

            committed = Controller.CommitPlay(card, lane.LaneIndex, null);
        }

        /// <inheritdoc />
        public override void OnCardClicked(BattleCardView clicked)
        {
            if (clicked == card || !clicked.Card.IsOnBoard)
            {
                return;
            }

            // Клик по карте на столе равносилен клику по её линии (занятая линия объяснит отказ).
            BattleLaneView lane = Controller.Board.GetLane(clicked.Card.Owner, clicked.Card.Lane);
            if (lane != null)
            {
                OnLaneClicked(lane);
            }
        }

        /// <summary>Отменяет выбор линии размещения.</summary>
        private void Cancel()
        {
            Controller.Hand.Return(card);
            Controller.EnterHand();
        }

        /// <summary>
        /// Подсвечивает свободные линии игрока; линия под указателем — ярче.
        /// </summary>
        /// <param name="hoveredLane">Линия под указателем.</param>
        private void HighlightLanes(int hoveredLane)
        {
            SideState player = Controller.Engine.Player;
            for (int lane = 0; lane < player.LaneCount; lane++)
            {
                BattleLaneView view = Controller.Board.GetLane(BattleSide.Player, lane);
                if (view == null)
                {
                    continue;
                }

                BattleLaneView.Highlight highlight = player.GetLane(lane) != null ? BattleLaneView.Highlight.None
                    : lane == hoveredLane ? BattleLaneView.Highlight.Selected : BattleLaneView.Highlight.Available;
                if (view.CurrentHighlight != highlight)
                {
                    view.SetHighlight(highlight);
                }
            }
        }
    }
}
