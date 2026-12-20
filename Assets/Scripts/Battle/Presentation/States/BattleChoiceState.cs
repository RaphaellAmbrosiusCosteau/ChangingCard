using System;
using System.Collections.Generic;
using ChangingCard.CameraControl;

namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Выбор варианта из списка на небольшой панели над подсказкой: карта своего сброса для способности
    /// или одна из нескольких способностей карты. Карты противника и отсутствующие карты в список не попадают;
    /// недоступный вариант приглушён и при нажатии объясняет причину. ПКМ, S или «Отмена» отменяют выбор, ничего не тратя.
    /// </summary>
    public sealed class BattleChoiceState : BattleState
    {
        private readonly string prompt;
        private readonly IReadOnlyList<(string Label, bool Enabled)> options;
        private readonly Func<int, bool> onPick;
        private readonly BattleCardView card;
        private readonly Action onCancel;
        private bool committed;

        /// <summary>
        /// Создаёт состояние выбора из списка.
        /// </summary>
        /// <param name="controller">Контроллер боя.</param>
        /// <param name="prompt">Что нужно выбрать.</param>
        /// <param name="options">Варианты и их доступность.</param>
        /// <param name="onPick">Обработка выбранного варианта; true — выбор принят (дальше действует обработчик).</param>
        /// <param name="card">Карта, чья способность применяется (подсвечивается).</param>
        /// <param name="onCancel">Что делать при отмене.</param>
        public BattleChoiceState(BattleController controller, string prompt, IReadOnlyList<(string Label, bool Enabled)> options, Func<int, bool> onPick,
                                 BattleCardView card, Action onCancel) : base(controller)
        {
            this.prompt = prompt;
            this.options = options;
            this.onPick = onPick;
            this.card = card;
            this.onCancel = onCancel;
        }

        /// <inheritdoc />
        public override string Hint => "Выберите вариант на панели · ПКМ — отмена";

        /// <inheritdoc />
        public override void Enter()
        {
            Controller.Hand.Lower();
            Controller.SetCameraView(CameraViewController.CameraView.Overview);
            if (card != null)
            {
                card.SetHighlight(BattleCardView.Highlight.Selected);
            }

            Controller.Hud.ShowChoices(prompt, options, Pick);
            Controller.Hud.SetCancelVisible(true);
        }

        /// <inheritdoc />
        public override void Exit()
        {
            Controller.Hud.HideChoices();
            Controller.Hud.SetCancelVisible(false);
            if (card != null)
            {
                card.SetHighlight(BattleCardView.Highlight.None);
            }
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

        /// <summary>Подтверждает выбранный вариант способности.</summary>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        private void Pick(int index)
        {
            if (committed || index < 0 || index >= options.Count)
            {
                return;
            }

            committed = onPick(index);
        }
    }
}
