namespace ChangingCard.Battle
{
    /// <summary>
    /// Тип события боя.
    /// </summary>
    public enum BattleEventType
    {
        /// <summary>Начался раунд (Amount — номер раунда).</summary>
        RoundStarted,

        /// <summary>Сменилась фаза.</summary>
        PhaseChanged,

        /// <summary>Энергия изменилась на Amount (ValueAfter — итог).</summary>
        EnergyChanged,

        /// <summary>Карта взята в руку (Amount — сколько карт осталось в колоде, ValueAfter — карт в руке).</summary>
        CardDrawn,

        /// <summary>Карта выставлена в линию Lane.</summary>
        CardPlayed,

        /// <summary>Карта перешла из FromLane в Lane.</summary>
        CardMoved,

        /// <summary>Карта атакует: Target — карта или null (удар по герою стороны Side.Opponent()).</summary>
        Attack,

        /// <summary>Карта получила Amount урона (ValueAfter — здоровье после).</summary>
        CardDamaged,

        /// <summary>Герой стороны Side получил Amount урона (ValueAfter — здоровье после).</summary>
        HeroDamaged,

        /// <summary>Карта уничтожена и ушла в сброс (ValueAfter — карт в сбросе стороны).</summary>
        CardDestroyed,

        /// <summary>Карта вылечена на Amount (ValueAfter — здоровье после).</summary>
        CardHealed,

        /// <summary>Герой вылечен на Amount (ValueAfter — здоровье после).</summary>
        HeroHealed,

        /// <summary>Карта получила щит Amount (ValueAfter — щит после).</summary>
        ShieldApplied,

        /// <summary>Атака карты изменилась на Amount.</summary>
        AttackChanged,

        /// <summary>С карты сняты отрицательные эффекты.</summary>
        Cleansed,

        /// <summary>Сторона применила расходник (Message — название).</summary>
        ConsumableUsed,

        /// <summary>Сторона применила активный предмет (Message — название).</summary>
        ActiveItemUsed,

        /// <summary>Босс применил особую способность.</summary>
        BossAbility,

        /// <summary>Бой окончен (Amount — <see cref="BattleOutcome"/>).</summary>
        BattleEnded,

        /// <summary>Информационное сообщение.</summary>
        Info,

        /// <summary>Добор хода не состоялся: колода пуста или рука заполнена (Message — причина).</summary>
        DrawSkipped,

        /// <summary>Карта Card уклонилась от атаки карты Target (ValueAfter — осталось уклонений).</summary>
        AttackEvaded,

        /// <summary>Карта получила уклонение (ValueAfter — сколько атак она теперь избежит).</summary>
        EvadeGranted,

        /// <summary>Способность создала карту Card — копию карты Target (Amount: 1 — в руку, 0 — рука заполнена, в сброс;
        /// ValueAfter — карт в руке или в сбросе).</summary>
        CardCreated,

        /// <summary>Карта Card вернулась из сброса в руку (ValueAfter — карт в руке).</summary>
        CardReturned,

        /// <summary>На линию Lane стороны Side поставлена ловушка противника (Card — кто поставил, ValueAfter — заряды).</summary>
        TrapSet,

        /// <summary>Ловушка на линии Lane стороны Side сработала на карту Card (ValueAfter — осталось зарядов).</summary>
        TrapTriggered,

        /// <summary>Ловушка на линии Lane стороны Side исчезла (заряды кончились или бой окончен).</summary>
        TrapRemoved,

        /// <summary>Фаза босса исчерпана и началась следующая (FromLane — номер завершённой фазы, Amount — номер новой фазы с 0,
        /// ValueAfter — здоровье новой фазы). Происходит ровно один раз на каждый переход.</summary>
        BossPhaseChanged,

        /// <summary>В начале раунда пустая колода стороны Side пополнилась перемешанным сбросом (Amount — сколько карт перешло,
        /// ValueAfter — карт в колоде; сброс после этого пуст).</summary>
        DeckReshuffled,

        /// <summary>Босс начал особую атаку с QTE (<see cref="BattleEngine.ActiveQte"/>; Amount — клавиша <see cref="QteKey"/>,
        /// ValueAfter — фаза босса с 0, Message — предупреждение). Ход игрока ждёт итога.</summary>
        QteStarted,

        /// <summary>QTE завершилось (Amount — итог <see cref="QteState"/>, Message — текст результата). Последствия идут
        /// следующими событиями; при отмене последствий нет.</summary>
        QteResolved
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
        /// <param name="fromLane">Индекс исходной линии.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="valueAfter">Значение величины после действия.</param>
        /// <param name="message">Текст сообщения.</param>
        public BattleEvent(BattleEventType type, BattleSide side, CardInstance card = null, CardInstance target = null,
                           int lane = -1, int fromLane = -1, int amount = 0, int valueAfter = 0, string message = null)
        {
            Type = type;
            Side = side;
            Card = card;
            Target = target;
            Lane = lane;
            FromLane = fromLane;
            Amount = amount;
            ValueAfter = valueAfter;
            Message = message ?? string.Empty;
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

        /// <summary>Исходная линия (для перемещения).</summary>
        public int FromLane { get; }

        /// <summary>Величина изменения.</summary>
        public int Amount { get; }

        /// <summary>Значение после изменения.</summary>
        public int ValueAfter { get; }

        /// <summary>Текст для журнала.</summary>
        public string Message { get; }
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
