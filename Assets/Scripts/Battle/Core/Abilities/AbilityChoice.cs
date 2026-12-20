namespace ChangingCard.Battle
{
    /// <summary>
    /// Выбор игрока для способности: карта (на поле или в своём сбросе) или линия.
    /// Что именно нужно выбрать, говорит <see cref="CardAbilitySpec.ChoiceKind"/>.
    /// </summary>
    public readonly struct AbilityChoice
    {
        /// <summary>Создаёт выбор цели для способности.</summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        private AbilityChoice(CardInstance card, int lane)
        {
            Card = card;
            Lane = lane;
        }

        /// <summary>Выбранная карта (null — не выбрана).</summary>
        public CardInstance Card { get; }

        /// <summary>Выбранная линия (-1 — не выбрана).</summary>
        public int Lane { get; }

        /// <summary>Ничего не выбрано.</summary>
        public static AbilityChoice None => new AbilityChoice(null, -1);

        /// <summary>Выбор карты.</summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public static AbilityChoice ForCard(CardInstance card)
        {
            return new AbilityChoice(card, -1);
        }

        /// <summary>Выбор линии.</summary>
        /// <param name="lane">Индекс линии боя.</param>
        public static AbilityChoice ForLane(int lane)
        {
            return new AbilityChoice(null, lane);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Card != null ? Card.ToString() : Lane >= 0 ? $"линия {Lane + 1}" : "—";
        }
    }
}
