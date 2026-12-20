namespace ChangingCard.Battle
{
    /// <summary>
    /// Способность конкретной карты боя: общее описание (<see cref="Spec"/>) и собственные счётчики этой карты —
    /// сколько раз сработала за бой и за раунд, с какого раунда снова готова. Изменяется только <see cref="AbilitySystem"/>.
    /// </summary>
    public sealed class AbilityState
    {
        /// <summary>Связывает описание способности с её индексом на карте.</summary>
        /// <param name="spec">Описание параметров карты, способности или материала.</param>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        internal AbilityState(CardAbilitySpec spec, int index)
        {
            Spec = spec;
            Index = index;
        }

        /// <summary>Описание способности (общее для всех карт с этим определением).</summary>
        public CardAbilitySpec Spec { get; }

        /// <summary>Номер способности на карте.</summary>
        public int Index { get; }

        /// <summary>Сколько раз сработала за бой.</summary>
        public int UsesThisBattle { get; internal set; }

        /// <summary>Сколько раз сработала в текущем раунде.</summary>
        public int UsesThisRound { get; internal set; }

        /// <summary>Раунд, с которого способность снова готова (перезарядка).</summary>
        public int ReadyRound { get; internal set; }

        /// <summary>Осталось срабатываний за бой (-1 — без ограничения).</summary>
        public int ChargesLeft => Spec.Charges > 0 ? System.Math.Max(0, Spec.Charges - UsesThisBattle) : -1;

        /// <summary>
        /// Сбрасывает счётчики (карта вернулась в руку и разыгрывается заново).
        /// </summary>
        internal void Reset()
        {
            UsesThisBattle = 0;
            UsesThisRound = 0;
            ReadyRound = 0;
        }
    }
}
