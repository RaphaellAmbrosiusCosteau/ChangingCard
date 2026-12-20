namespace ChangingCard.Battle.Presentation.States
{
    /// <summary>
    /// Особая атака босса: идёт QTE (<see cref="BattleEngine.ActiveQte"/>). Карты, предметы, способности и завершение хода
    /// недоступны (их не принимает и сам движок), ракурс не меняется, щелчки по столу не действуют. Каждый кадр
    /// контроллер передаёт движку нажатую клавишу и прошедшее игровое время (на паузе контроллер выключен и время стоит),
    /// а по итогу проигрывает последствия и возвращает ход игроку.
    /// </summary>
    public sealed class BattleQteState : BattleState
    {
        private readonly QteSession session;

        /// <summary>
        /// Создаёт состояние для идущего QTE.
        /// </summary>
        /// <param name="controller">Контроллер, управляющий операцией.</param>
        /// <param name="session">Состояние активного испытания.</param>
        public BattleQteState(BattleController controller, QteSession session) : base(controller)
        {
            this.session = session;
        }

        /// <summary>QTE этого состояния.</summary>
        public QteSession Session => session;

        /// <inheritdoc />
        public override string Hint => $"Нажмите {QteKeyText.Label(session.Key)}!";

        /// <inheritdoc />
        public override void Enter()
        {
            Controller.Hand.Lower();
            if (!Controller.Hud.Qte.IsShowingChallenge)
            {
                Controller.Hud.Qte.ShowChallenge(session.Challenge.Title, session.Key, session.Challenge.Prompt, session.TimeLimit);
            }
        }
    }
}
