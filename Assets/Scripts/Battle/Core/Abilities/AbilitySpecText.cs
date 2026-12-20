using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Тексты способностей, собранных из данных (<see cref="CardAbilitySpec"/>): «когда — что — на кого — как часто».
    /// Текст строится по настройкам, поэтому изменение данных карты сразу меняет и описание.
    /// </summary>
    public static class AbilitySpecText
    {
        /// <summary>
        /// Полное описание способности.
        /// </summary>
        /// <param name="spec">Описание параметров карты, способности или материала.</param>
        public static string Describe(CardAbilitySpec spec)
        {
            string text = $"{TriggerText(spec.Trigger)}: {ConditionText(spec.Condition)}{EffectText(spec)}";
            string limits = LimitsText(spec);
            return string.IsNullOrEmpty(limits) ? text : $"{text} ({limits})";
        }

        /// <summary>
        /// Короткая фраза способности для лицевой стороны карты и заголовка описания.
        /// </summary>
        /// <param name="spec">Описание параметров карты, способности или материала.</param>
        public static string Short(CardAbilitySpec spec)
        {
            if (!string.IsNullOrEmpty(spec.CustomText))
            {
                return spec.CustomText;
            }

            switch (spec.Effect)
            {
                case AbilityEffectType.Weaken: return $"-{spec.Amount} атаки";
                case AbilityEffectType.DamageCard: return $"{spec.Amount} урона";
                case AbilityEffectType.Heal: return $"Лечение {spec.Amount}";
                case AbilityEffectType.Shield: return $"Щит {spec.Amount}";
                case AbilityEffectType.DamageHero: return $"{spec.Amount} урона герою";
                case AbilityEffectType.GainEnergy: return $"+{spec.Amount} энергии";
                case AbilityEffectType.CostDiscount: return $"Скидка {spec.Amount}";
                case AbilityEffectType.PushAway: return "Сдвиг врага";
                case AbilityEffectType.MoveToLane: return "Смена линии";
                case AbilityEffectType.Evade: return spec.Amount > 1 ? $"Уклонение ×{spec.Amount}" : "Уклонение";
                case AbilityEffectType.CopySelfToHand: return spec.Trigger == AbilityTrigger.OnDestroyed ? "Копия при гибели" : "Копия в руку";
                case AbilityEffectType.SetLaneTrap: return "Ловушка";
                case AbilityEffectType.ReturnFromDiscard: return "Из сброса в руку";
                case AbilityEffectType.CopyFromDiscard: return "Копия из сброса";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// Начало фразы по триггеру.
        /// </summary>
        /// <param name="trigger">Игровое событие, при котором срабатывает способность.</param>
        public static string TriggerText(AbilityTrigger trigger)
        {
            switch (trigger)
            {
                case AbilityTrigger.OnPlay: return "Розыгрыш";
                case AbilityTrigger.Activated: return "Действие";
                case AbilityTrigger.RoundStart: return "Начало раунда";
                case AbilityTrigger.OnAttack: return "Перед ударом";
                case AbilityTrigger.OnDamaged: return "Получив урон";
                case AbilityTrigger.OnDestroyed: return "Гибель";
                case AbilityTrigger.RoundEnd: return "Конец раунда";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// Описание эффекта ловушки, выложенной на линию (для подсказки линии).
        /// </summary>
        /// <param name="effect">Эффект и его правила.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        public static string TrapEffectText(AbilityEffectType effect, int amount)
        {
            switch (effect)
            {
                case AbilityEffectType.Weaken: return $"-{amount} атаки";
                case AbilityEffectType.DamageCard: return $"{amount} урона";
                case AbilityEffectType.Heal: return $"лечение {amount}";
                case AbilityEffectType.Shield: return $"щит {amount}";
                case AbilityEffectType.Evade: return "уклонение";
                default: return "без эффекта";
            }
        }

        /// <summary>Даёт краткую подпись условию способности.</summary>
        /// <param name="condition">Условие активации способности.</param>
        private static string ConditionText(AbilityCondition condition)
        {
            switch (condition)
            {
                case AbilityCondition.EnemyOpposite: return "если напротив враг, ";
                case AbilityCondition.NoEnemyOpposite: return "если напротив пусто, ";
                default: return string.Empty;
            }
        }

        /// <summary>Формулирует эффект способности для подсказки.</summary>
        /// <param name="spec">Описание параметров карты, способности или материала.</param>
        private static string EffectText(CardAbilitySpec spec)
        {
            int n = spec.Amount;
            string who = TargetText(spec.Target);
            switch (spec.Effect)
            {
                case AbilityEffectType.Weaken: return $"{who} -{n} атаки";
                case AbilityEffectType.DamageCard: return $"{n} урона: {who}";
                case AbilityEffectType.Heal: return $"{who} +{n} здоровья";
                case AbilityEffectType.Shield: return $"щит {n} до конца раунда: {who}";
                case AbilityEffectType.DamageHero: return $"{n} урона вражескому герою";
                case AbilityEffectType.GainEnergy: return $"+{n} энергии";
                case AbilityEffectType.CostDiscount: return $"первая карта раунда дешевле на {n}";
                case AbilityEffectType.PushAway: return $"сдвигает: {who}; некуда — -{n} атаки";
                case AbilityEffectType.MoveToLane: return MoveText(spec.Target);
                case AbilityEffectType.Evade:
                    return n > 1 ? $"{who} уклоняется от следующих {n} атак" : $"{who} уклоняется от следующей атаки";
                case AbilityEffectType.CopySelfToHand:
                    return "копия этой карты в руку (рука заполнена — в сброс)" + GenerationText(spec);
                case AbilityEffectType.SetLaneTrap:
                    string lane = spec.Target == AbilityTarget.OppositeLane ? "линию напротив" : "выбранную линию противника";
                    string times = spec.TrapCharges > 1 ? $", {spec.TrapCharges} раза" : string.Empty;
                    return $"ловушка на {lane}: карте, выложенной туда, {TrapEffectText(spec.TrapEffect, spec.TrapAmount)}{times}";
                case AbilityEffectType.ReturnFromDiscard: return "выбранная карта из своего сброса возвращается в руку";
                case AbilityEffectType.CopyFromDiscard: return "копия выбранной карты из своего сброса в руку (карта остаётся в сбросе)";
                default: return "без эффекта";
            }
        }

        /// <summary>Описывает направление перемещения.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        private static string MoveText(AbilityTarget target)
        {
            switch (target)
            {
                case AbilityTarget.OpenAdjacentLane: return "уходит в соседнюю линию, пустую с обеих сторон";
                case AbilityTarget.FreeAdjacentLane: return "уходит в соседнюю пустую линию";
                default: return "шаг в соседнюю пустую линию";
            }
        }

        /// <summary>Показывает параметры создания новых экземпляров карты.</summary>
        /// <param name="spec">Описание параметров карты, способности или материала.</param>
        private static string GenerationText(CardAbilitySpec spec)
        {
            return spec.CopyGenerations > 0 ? $"; копии копируют ещё {spec.CopyGenerations} р." : "; копия новых копий не создаёт";
        }

        /// <summary>Преобразует тип цели в текст подсказки.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        private static string TargetText(AbilityTarget target)
        {
            switch (target)
            {
                case AbilityTarget.Self: return "эта карта";
                case AbilityTarget.OppositeEnemy: return "враг напротив";
                case AbilityTarget.ChosenEnemy: return "выбранный враг";
                case AbilityTarget.ChosenAlly: return "выбранный союзник";
                case AbilityTarget.AdjacentAllies: return "соседние союзники";
                case AbilityTarget.AllEnemies: return "все враги";
                case AbilityTarget.Source: return "обидчик";
                case AbilityTarget.EnemyHero: return "вражеский герой";
                default: return "цель";
            }
        }

        /// <summary>Форматирует ограничения применения способности.</summary>
        /// <param name="spec">Описание параметров карты, способности или материала.</param>
        private static string LimitsText(CardAbilitySpec spec)
        {
            var parts = new List<string>();
            if (spec.UsesPerRound == 1)
            {
                parts.Add("раз в раунд");
            }
            else if (spec.UsesPerRound > 1)
            {
                parts.Add($"до {spec.UsesPerRound} раз за раунд");
            }

            if (spec.Charges > 0)
            {
                parts.Add(spec.Charges == 1 ? "один раз за бой" : $"{spec.Charges} раза за бой");
            }

            if (spec.CooldownRounds > 0)
            {
                parts.Add($"перезарядка {spec.CooldownRounds} р.");
            }

            return string.Join(", ", parts);
        }
    }
}
