namespace ChangingCard.Battle
{
    /// <summary>
    /// Тип события боя.
    /// </summary>
    public enum BattleEventType
    {
        /// <summary>Начался раунд. В Amount указан его номер.</summary>
        RoundStarted,

        /// <summary>Сменилась фаза. В Amount указана новая фаза.</summary>
        PhaseChanged,

        /// <summary>Карта выставлена в линию Lane.</summary>
        CardPlayed,

        /// <summary>Карта атакует карту в той же линии или героя.</summary>
        Attack,

        /// <summary>Карта потеряла здоровье.</summary>
        CardDamaged,

        /// <summary>Герой потерял здоровье.</summary>
        HeroDamaged,

        /// <summary>Погибшая карта снята с поля.</summary>
        CardDestroyed,

        /// <summary>Бой завершён. В Amount указан итог боя.</summary>
        BattleEnded,
    }

    /// <summary>
    /// Неизменяемое событие боя. Хранит значения на момент события, чтобы интерфейс мог
    /// показать последовательность изменений даже после того, как состояние ушло дальше.
    /// </summary>
    public sealed class BattleEvent
    {
        /// <summary>
        /// Создаёт событие.
        /// </summary>
        /// <param name="type">Тип создаваемого объекта или применяемого эффекта.</param>
        /// <param name="side">Сторона боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="valueAfter">Значение величины после действия.</param>
        public BattleEvent(BattleEventType type, BattleSide side, CardInstance card = null, CardInstance target = null,
                           int lane = -1, int amount = 0, int valueAfter = 0)
        {
            Type = type;
            Side = side;
            Card = card;
            Target = target;
            Lane = lane;
            Amount = amount;
            ValueAfter = valueAfter;
        }

        /// <summary>Тип события.</summary>
        public BattleEventType Type { get; }

        /// <summary>Сторона, к которой относится событие.</summary>
        public BattleSide Side { get; }

        /// <summary>Основная карта события.</summary>
        public CardInstance Card { get; }

        /// <summary>Цель (для атаки).</summary>
        public CardInstance Target { get; }

        /// <summary>Линия.</summary>
        public int Lane { get; }

        /// <summary>Величина изменения.</summary>
        public int Amount { get; }

        /// <summary>Значение после изменения.</summary>
        public int ValueAfter { get; }

    }

    /// <summary>
    /// Результат проверки или выполнения действия: успех или понятная игроку причина отказа.
    /// </summary>
    public readonly struct ActionResult
    {
        /// <summary>Создаёт результат команды с признаком успеха и причиной отказа.</summary>
        /// <param name="success">Признак или правило успешного результата.</param>
        /// <param name="reason">Причина ограничения или отказа.</param>
        private ActionResult(bool success, string reason)
        {
            Success = success;
            Reason = reason ?? string.Empty;
        }

        /// <summary>Успешно ли действие.</summary>
        public bool Success { get; }

        /// <summary>Причина отказа.</summary>
        public string Reason { get; }

        /// <summary>Успешный результат.</summary>
        public static ActionResult Ok => new ActionResult(true, string.Empty);

        /// <summary>
        /// Отказ с причиной.
        /// </summary>
        /// <param name="reason">Понятное игроку объяснение.</param>
        public static ActionResult Fail(string reason)
        {
            return new ActionResult(false, reason);
        }
    }
}
