namespace ChangingCard.Battle
{
    /// <summary>
    /// Одно срабатывание способности: чья карта, какая способность, по какому триггеру, что выбрал игрок
    /// и кто был второй стороной события (атакующий, обидчик). Передаётся эффекту и выбору целей.
    /// </summary>
    internal sealed class AbilityContext
    {
        private readonly int plannedLane;

        /// <summary>Собирает параметры срабатывания способности в одном контексте.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="ability">Способность карты.</param>
        /// <param name="trigger">Игровое событие, при котором срабатывает способность.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        /// <param name="other">Вторая карта или объект, участвующий в событии.</param>
        /// <param name="lane">Индекс линии боя.</param>
        public AbilityContext(BattleEngine engine, CardInstance card, AbilityState ability, AbilityTrigger trigger, AbilityChoice choice,
                              CardInstance other, int lane)
        {
            Engine = engine;
            Card = card;
            Ability = ability;
            Trigger = trigger;
            Choice = choice;
            Other = other;
            plannedLane = lane;
        }

        /// <summary>Бой.</summary>
        public BattleEngine Engine { get; }

        /// <summary>Карта со способностью.</summary>
        public CardInstance Card { get; }

        /// <summary>Способность карты.</summary>
        public AbilityState Ability { get; }

        /// <summary>Описание способности.</summary>
        public CardAbilitySpec Spec => Ability.Spec;

        /// <summary>Триггер.</summary>
        public AbilityTrigger Trigger { get; }

        /// <summary>Выбор игрока (или подобранный автоматически).</summary>
        public AbilityChoice Choice { get; }

        /// <summary>Вторая сторона события: атакующий или нанёсший урон (может быть null).</summary>
        public CardInstance Other { get; }

        /// <summary>
        /// Линия карты: на поле — текущая; при проверке розыгрыша — линия, куда карту собираются положить;
        /// при гибели — линия, где карта погибла.
        /// </summary>
        public int Lane => plannedLane >= 0 ? plannedLane : Card.Lane;

        /// <summary>Сторона владельца.</summary>
        public SideState Own => Engine.GetSide(Card.Owner);

        /// <summary>Сторона противника.</summary>
        public SideState Enemy => Engine.GetOpponent(Card.Owner);

        /// <summary>
        /// Сколько ещё карт поместится в руку владельца. Карта, которая сейчас разыгрывается, руку уже покидает.
        /// </summary>
        public int HandSpace
        {
            get
            {
                SideState own = Own;
                int count = own.Hand.Count - (own.MutableHand.Contains(Card) ? 1 : 0);
                return Engine.Rules.MaxHandSize - count;
            }
        }

        /// <summary>
        /// Тот же контекст с другим выбором.
        /// </summary>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        public AbilityContext WithChoice(AbilityChoice choice)
        {
            return new AbilityContext(Engine, Card, Ability, Trigger, choice, Other, plannedLane);
        }
    }
}
