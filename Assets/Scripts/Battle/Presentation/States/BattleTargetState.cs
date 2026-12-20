using System;
using ChangingCard.CameraControl;

namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Выбор карты-цели на столе (способность при розыгрыше, расходник, активный предмет).
    /// Допустимые цели подсвечены; недопустимый выбор объясняется. Отмена ничего не тратит.
    /// </summary>
    public sealed class BattleTargetState : BattleState
    {
        private readonly string prompt;
        private readonly Func<CardInstance, ActionResult> validate;
        private readonly Func<CardInstance, ActionResult> execute;
        private readonly Action onCancel;
        private readonly Action onSuccess;

        /// <summary>
        /// Создаёт состояние выбора цели.
        /// </summary>
        /// <param name="controller">Контроллер боя.</param>
        /// <param name="prompt">Что нужно выбрать.</param>
        /// <param name="validate">Проверка цели без изменения состояния.</param>
        /// <param name="execute">Действие с выбранной целью.</param>
        /// <param name="onCancel">Что делать при отмене.</param>
        /// <param name="onSuccess">Что делать после успешного действия.</param>
        public BattleTargetState(BattleController controller, string prompt, Func<CardInstance, ActionResult> validate,
                                 Func<CardInstance, ActionResult> execute, Action onCancel, Action onSuccess) : base(controller)
        {
            this.prompt = prompt;
            this.validate = validate;
            this.execute = execute;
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
            foreach (CardInstance card in Controller.BoardCards())
            {
                if (validate(card).Success && Controller.Board.TryGetView(card, out BattleCardView view))
                {
                    view.SetHighlight(BattleCardView.Highlight.Target);
                }
            }

            Controller.Hud.SetCancelVisible(true);
        }

        /// <inheritdoc />
        public override void Exit()
        {
            Controller.Board.ClearCardHighlights();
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
        public override void OnCardClicked(BattleCardView card)
        {
            if (!card.Card.IsOnBoard)
            {
                Controller.Refuse("Цель — карта на столе", card);
                return;
            }

            ActionResult check = validate(card.Card);
            if (!check.Success)
            {
                Controller.Refuse(check.Reason, card);
                return;
            }

            ActionResult result = execute(card.Card);
            if (result.Success)
            {
                onSuccess();
            }
            else
            {
                Controller.Refuse(result.Reason, card);
            }
        }
    }
}
