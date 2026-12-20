namespace ChangingCard.Battle
{
    /// <summary>
    /// Способность карты. У карты не больше одной способности; её сила задаётся числом
    /// <see cref="CardDefinition.AbilityValue"/>. Логика каждой способности — в <see cref="BattleEngine"/>
    /// и <see cref="CombatResolver"/>.
    /// </summary>
    public enum CardAbility
    {
        /// <summary>Без способности.</summary>
        None = 0,

        /// <summary>В начале каждого следующего раунда даёт владельцу N энергии.</summary>
        EnergyGenerator = 1,

        /// <summary>Пока карта на поле, первая карта, разыгранная в раунде, дешевле на N (со следующего раунда).</summary>
        CostDiscount = 2,

        /// <summary>При розыгрыше выбранный враг на поле теряет N атаки (ослабление, снимается очищением).</summary>
        WeakenTarget = 3,

        /// <summary>При розыгрыше враг напротив теряет N атаки.</summary>
        WeakenOpposite = 4,

        /// <summary>Союзники в соседних линиях получают +N атаки, пока карта жива.</summary>
        AllyAttackAura = 5,

        /// <summary>Союзники в соседних линиях получают на N урона меньше от каждого удара.</summary>
        GuardNeighbors = 6,

        /// <summary>Карта получает на N урона меньше от каждого удара.</summary>
        Armor = 7,

        /// <summary>В конце раунда карта восстанавливает N здоровья.</summary>
        Regeneration = 8,

        /// <summary>+N урона по врагу, у которого сумма атаки и здоровья выше, чем у этой карты.</summary>
        GiantSlayer = 9,

        /// <summary>При розыгрыше наносит N урона герою противника.</summary>
        DirectDamageOnPlay = 10,

        /// <summary>Раз в раунд может перейти в соседнюю пустую линию.</summary>
        Mobile = 11,

        /// <summary>+N урона, когда линия напротив пуста (удар по герою).</summary>
        OpenLaneStrike = 12,

        /// <summary>+N атаки, пока карта стоит в крайней линии.</summary>
        EdgeLaneBonus = 13,

        /// <summary>При розыгрыше сдвигает врага напротив в соседнюю пустую линию; если некуда — ослабляет его на N.</summary>
        PushOpposite = 14,

        /// <summary>Атакует героя противника в обход карты напротив.</summary>
        Outflank = 15,

        /// <summary>Перед боем, если напротив враг, уходит в соседнюю линию, где пусто с обеих сторон.</summary>
        NomadShift = 16
    }

    /// <summary>
    /// Короткие описания способностей для карт и интерфейса. Текст строится по типу и силе,
    /// поэтому изменение числа в данных карты сразу меняет и описание.
    /// </summary>
    public static class CardAbilityText
    {
        /// <summary>
        /// Возвращает короткое описание способности.
        /// </summary>
        /// <param name="ability">Тип способности.</param>
        /// <param name="value">Сила способности.</param>
        /// <returns>Текст для карты; пустая строка для карты без способности.</returns>
        public static string Describe(CardAbility ability, int value)
        {
            switch (ability)
            {
                case CardAbility.EnergyGenerator: return $"+{value} энергии в начале раунда (со следующего)";
                case CardAbility.CostDiscount: return $"Первая карта раунда дешевле на {value}";
                case CardAbility.WeakenTarget: return $"Розыгрыш: выбранный враг -{value} атаки";
                case CardAbility.WeakenOpposite: return $"Розыгрыш: враг напротив -{value} атаки";
                case CardAbility.AllyAttackAura: return $"Соседние союзники +{value} атаки";
                case CardAbility.GuardNeighbors: return $"Соседи получают на {value} урона меньше";
                case CardAbility.Armor: return $"Получает на {value} урона меньше";
                case CardAbility.Regeneration: return $"Конец раунда: лечит себя на {value}";
                case CardAbility.GiantSlayer: return $"+{value} урона по более сильному врагу";
                case CardAbility.DirectDamageOnPlay: return $"Розыгрыш: {value} урона вражескому герою";
                case CardAbility.Mobile: return "Раз в раунд: шаг в соседнюю пустую линию";
                case CardAbility.OpenLaneStrike: return $"+{value} урона, если напротив пусто";
                case CardAbility.EdgeLaneBonus: return $"+{value} атаки в крайней линии";
                case CardAbility.PushOpposite: return $"Розыгрыш: сдвигает врага напротив; некуда — -{value} атаки";
                case CardAbility.Outflank: return "Бьёт героя в обход карты напротив";
                case CardAbility.NomadShift: return "Перед боем уходит в открытую соседнюю линию";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// Возвращает фразу способности для лицевой стороны карты (до ~24 символов, одна строка).
        /// Полное описание — <see cref="Describe"/>.
        /// </summary>
        /// <param name="ability">Тип способности.</param>
        /// <param name="value">Сила способности.</param>
        /// <returns>Фраза для карты; пустая строка для карты без способности.</returns>
        public static string Short(CardAbility ability, int value)
        {
            switch (ability)
            {
                case CardAbility.EnergyGenerator: return $"+{value} энергии в раунд";
                case CardAbility.CostDiscount: return $"Первая карта -{value} эн.";
                case CardAbility.WeakenTarget: return $"Цель: -{value} атаки";
                case CardAbility.WeakenOpposite: return $"Напротив: -{value} атаки";
                case CardAbility.AllyAttackAura: return $"Соседям +{value} атаки";
                case CardAbility.GuardNeighbors: return $"Броня соседям {value}";
                case CardAbility.Armor: return $"Броня {value}";
                case CardAbility.Regeneration: return $"Регенерация {value}";
                case CardAbility.GiantSlayer: return $"+{value} по сильным врагам";
                case CardAbility.DirectDamageOnPlay: return $"Выход: {value} урона герою";
                case CardAbility.Mobile: return "Шаг в соседнюю линию";
                case CardAbility.OpenLaneStrike: return $"+{value} в пустой линии";
                case CardAbility.EdgeLaneBonus: return $"+{value} атаки с краю";
                case CardAbility.PushOpposite: return "Сдвигает врага напротив";
                case CardAbility.Outflank: return "Бьёт героя в обход";
                case CardAbility.NomadShift: return "Уходит в открытую линию";
                default: return string.Empty;
            }
        }
    }
}
