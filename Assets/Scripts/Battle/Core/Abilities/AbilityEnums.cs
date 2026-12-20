namespace ChangingCard.Battle
{
    /// <summary>
    /// Когда срабатывает способность карты (<see cref="CardAbilitySpec.Trigger"/>).
    /// Значения хранятся в ассетах карт — не переставлять.
    /// </summary>
    public enum AbilityTrigger
    {
        /// <summary>Когда карту выкладывают на поле (цель может выбрать игрок).</summary>
        OnPlay = 0,

        /// <summary>Активируется игроком: нажатие на свою карту на столе в свой ход.</summary>
        Activated = 1,

        /// <summary>В начале каждого раунда, если карта лежит на поле с прошлых раундов.</summary>
        RoundStart = 2,

        /// <summary>В боевой фазе перед ударами — только у карты, которая в этом раунде атакует.</summary>
        OnAttack = 3,

        /// <summary>Карта получила урон и пережила его (срабатывает после всех одновременных ударов).</summary>
        OnDamaged = 4,

        /// <summary>Карта уничтожена и ушла в сброс (после того как убраны все одновременно погибшие карты).</summary>
        OnDestroyed = 5,

        /// <summary>В конце раунда, до снятия временных щитов.</summary>
        RoundEnd = 6
    }

    /// <summary>
    /// Что делает способность (<see cref="CardAbilitySpec.Effect"/>). Выполнение каждого эффекта — отдельный класс
    /// в Core/Abilities/Effects. Значения хранятся в ассетах карт — не переставлять.
    /// </summary>
    public enum AbilityEffectType
    {
        /// <summary>Ничего не делает.</summary>
        None = 0,

        /// <summary>Цель теряет Amount атаки (ослабление, снимается очищением).</summary>
        Weaken = 1,

        /// <summary>Цель получает Amount урона (не атака: уклонение не спасает).</summary>
        DamageCard = 2,

        /// <summary>Цель восстанавливает Amount здоровья.</summary>
        Heal = 3,

        /// <summary>Цель получает щит Amount до конца раунда.</summary>
        Shield = 4,

        /// <summary>Вражеский герой получает Amount урона.</summary>
        DamageHero = 5,

        /// <summary>Владелец получает Amount энергии.</summary>
        GainEnergy = 6,

        /// <summary>Первая карта владельца в этом раунде дешевле на Amount.</summary>
        CostDiscount = 7,

        /// <summary>Цель сдвигается в соседнюю пустую линию; если некуда — теряет Amount атаки.</summary>
        PushAway = 8,

        /// <summary>Карта переходит в соседнюю линию своей стороны (какую — задаёт цель способности).</summary>
        MoveToLane = 9,

        /// <summary>Цель уклоняется от следующих Amount атак (запас не накапливается выше Amount).</summary>
        Evade = 10,

        /// <summary>Создаёт в руке владельца копию этой карты (рука заполнена — копия уходит в сброс).</summary>
        CopySelfToHand = 11,

        /// <summary>Ставит ловушку на линию противника (эффект и заряды — в настройках ловушки).</summary>
        SetLaneTrap = 12,

        /// <summary>Возвращает выбранную карту из своего сброса в руку.</summary>
        ReturnFromDiscard = 13,

        /// <summary>Создаёт в руке копию выбранной карты из своего сброса.</summary>
        CopyFromDiscard = 14
    }

    /// <summary>
    /// На что направлена способность (<see cref="CardAbilitySpec.Target"/>). Выбираемые цели (Chosen…) выбирает игрок
    /// при розыгрыше или активации; в остальных случаях и у босса цель подбирается автоматически.
    /// Значения хранятся в ассетах карт — не переставлять.
    /// </summary>
    public enum AbilityTarget
    {
        /// <summary>Сама карта.</summary>
        Self = 0,

        /// <summary>Вражеская карта в линии напротив.</summary>
        OppositeEnemy = 1,

        /// <summary>Выбранная вражеская карта на поле.</summary>
        ChosenEnemy = 2,

        /// <summary>Союзники в соседних линиях.</summary>
        AdjacentAllies = 3,

        /// <summary>Все вражеские карты на поле.</summary>
        AllEnemies = 4,

        /// <summary>Вражеский герой.</summary>
        EnemyHero = 5,

        /// <summary>Сторона владельца (энергия, скидка).</summary>
        Owner = 6,

        /// <summary>Выбранная соседняя пустая линия своей стороны.</summary>
        ChosenAdjacentLane = 7,

        /// <summary>Соседняя пустая линия своей стороны (сначала левая).</summary>
        FreeAdjacentLane = 8,

        /// <summary>Соседняя линия, пустая с обеих сторон стола (сначала левая).</summary>
        OpenAdjacentLane = 9,

        /// <summary>Выбранная линия противника.</summary>
        ChosenEnemyLane = 10,

        /// <summary>Линия противника напротив карты.</summary>
        OppositeLane = 11,

        /// <summary>Выбранная карта из своего сброса.</summary>
        ChosenOwnDiscard = 12,

        /// <summary>Карта, которая нанесла урон или атаковала (для «получив урон»).</summary>
        Source = 13,

        /// <summary>Выбранная своя карта на поле (кроме самой карты при розыгрыше).</summary>
        ChosenAlly = 14
    }

    /// <summary>
    /// Дополнительное условие срабатывания (<see cref="CardAbilitySpec.Condition"/>).
    /// </summary>
    public enum AbilityCondition
    {
        /// <summary>Без условия.</summary>
        None = 0,

        /// <summary>Напротив карты стоит враг.</summary>
        EnemyOpposite = 1,

        /// <summary>Линия напротив карты пуста.</summary>
        NoEnemyOpposite = 2
    }

    /// <summary>
    /// Что должен выбрать игрок для способности.
    /// </summary>
    public enum AbilityChoiceKind
    {
        /// <summary>Выбор не нужен.</summary>
        None = 0,

        /// <summary>Вражеская карта на поле.</summary>
        EnemyCard = 1,

        /// <summary>Своя карта на поле.</summary>
        OwnCard = 2,

        /// <summary>Соседняя линия своей стороны.</summary>
        OwnAdjacentLane = 3,

        /// <summary>Линия противника.</summary>
        EnemyLane = 4,

        /// <summary>Карта из своего сброса.</summary>
        OwnDiscard = 5
    }
}
