using System;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Описание одной способности карты: когда срабатывает, что делает, на кого направлена и как часто может срабатывать.
    /// Только данные — выполняет способность <see cref="AbilitySystem"/> через эффект её типа. Способности не привязаны
    /// к конкретным картам: новая карта собирается из готовых триггеров, эффектов и целей в Inspector.
    /// Ограничения действуют на каждую карту боя отдельно (у копии — свои).
    /// </summary>
    [Serializable]
    public sealed class CardAbilitySpec
    {
        [Tooltip("Когда срабатывает способность.")]
        [SerializeField] private AbilityTrigger trigger;

        [Tooltip("Что делает способность.")]
        [SerializeField] private AbilityEffectType effect;

        [Tooltip("На что направлена способность. Выбираемые цели (Chosen…) выбирает игрок при розыгрыше или активации.")]
        [SerializeField] private AbilityTarget target;

        [Tooltip("Дополнительное условие срабатывания.")]
        [SerializeField] private AbilityCondition condition;

        [Tooltip("Сила эффекта (урон, ослабление, энергия, число уклонений…).")]
        [SerializeField, Min(0)] private int amount = 1;

        [Tooltip("Сколько раз за бой способность может сработать у одной карты (0 — без ограничения).")]
        [SerializeField, Min(0)] private int charges;

        [Tooltip("Сколько раз за раунд способность может сработать (0 — без ограничения).")]
        [SerializeField, Min(0)] private int usesPerRound;

        [Tooltip("Перезарядка после срабатывания, раундов (0 — нет).")]
        [SerializeField, Min(0)] private int cooldownRounds;

        [Tooltip("Только для эффектов копирования: сколько поколений копий тоже создают копии. 0 — копия новых копий не создаёт.")]
        [SerializeField, Min(0)] private int copyGenerations;

        [Header("Ловушка (SetLaneTrap)")]
        [Tooltip("Что ловушка делает с картой, выложенной в её линию (Weaken, DamageCard, Shield, Heal, Evade).")]
        [SerializeField] private AbilityEffectType trapEffect = AbilityEffectType.DamageCard;

        [Tooltip("Сила эффекта ловушки.")]
        [SerializeField, Min(0)] private int trapAmount = 1;

        [Tooltip("Сколько раз ловушка срабатывает, прежде чем исчезнуть.")]
        [SerializeField, Min(1)] private int trapCharges = 1;

        [Tooltip("Собственный текст способности. Если пусто — строится по настройкам.")]
        [SerializeField] private string customText;

        /// <summary>
        /// Пустая способность (для сериализации).
        /// </summary>
        public CardAbilitySpec()
        {
        }

        /// <summary>
        /// Создаёт способность в коде (тесты, преобразование прежних способностей).
        /// </summary>
        /// <param name="trigger">Игровое событие, при котором срабатывает способность.</param>
        /// <param name="effect">Эффект и его правила.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        public CardAbilitySpec(AbilityTrigger trigger, AbilityEffectType effect, AbilityTarget target, int amount = 1)
        {
            this.trigger = trigger;
            this.effect = effect;
            this.target = target;
            this.amount = Mathf.Max(0, amount);
        }

        /// <summary>Триггер.</summary>
        public AbilityTrigger Trigger => trigger;

        /// <summary>Эффект.</summary>
        public AbilityEffectType Effect => effect;

        /// <summary>Цель.</summary>
        public AbilityTarget Target => target;

        /// <summary>Условие.</summary>
        public AbilityCondition Condition => condition;

        /// <summary>Сила эффекта.</summary>
        public int Amount => amount;

        /// <summary>Срабатываний за бой (0 — без ограничения).</summary>
        public int Charges => charges;

        /// <summary>Срабатываний за раунд (0 — без ограничения).</summary>
        public int UsesPerRound => usesPerRound;

        /// <summary>Перезарядка, раундов.</summary>
        public int CooldownRounds => cooldownRounds;

        /// <summary>Сколько поколений копий тоже создают копии (0 — копии не копируют).</summary>
        public int CopyGenerations => copyGenerations;

        /// <summary>Эффект ловушки.</summary>
        public AbilityEffectType TrapEffect => trapEffect;

        /// <summary>Сила эффекта ловушки.</summary>
        public int TrapAmount => trapAmount;

        /// <summary>Заряды ловушки.</summary>
        public int TrapCharges => Mathf.Max(1, trapCharges);

        /// <summary>Собственный текст (пусто — автоматический).</summary>
        public string CustomText => customText;

        /// <summary>Нужно ли игроку что-то выбрать для способности.</summary>
        public AbilityChoiceKind ChoiceKind => AbilityTargeting.ChoiceKindOf(target);

        /// <summary>
        /// Ограничивает частоту срабатывания.
        /// </summary>
        /// <param name="newCharges">За бой (0 — без ограничения).</param>
        /// <param name="newUsesPerRound">За раунд (0 — без ограничения).</param>
        /// <param name="newCooldown">Перезарядка, раундов.</param>
        public CardAbilitySpec WithLimits(int newCharges, int newUsesPerRound = 0, int newCooldown = 0)
        {
            charges = Mathf.Max(0, newCharges);
            usesPerRound = Mathf.Max(0, newUsesPerRound);
            cooldownRounds = Mathf.Max(0, newCooldown);
            return this;
        }

        /// <summary>
        /// Задаёт условие срабатывания.
        /// </summary>
        /// <param name="newCondition">Условие активации способности.</param>
        public CardAbilitySpec WithCondition(AbilityCondition newCondition)
        {
            condition = newCondition;
            return this;
        }

        /// <summary>
        /// Разрешает копиям тоже создавать копии (число поколений).
        /// </summary>
        /// <param name="generations">Допустимое число поколений копий.</param>
        public CardAbilitySpec WithCopyGenerations(int generations)
        {
            copyGenerations = Mathf.Max(0, generations);
            return this;
        }

        /// <summary>
        /// Настраивает ловушку.
        /// </summary>
        /// <param name="newEffect">Эффект и его правила.</param>
        /// <param name="newAmount">Величина применяемого изменения.</param>
        /// <param name="newCharges">Количество оставшихся или начальных срабатываний.</param>
        public CardAbilitySpec WithTrap(AbilityEffectType newEffect, int newAmount, int newCharges)
        {
            trapEffect = newEffect;
            trapAmount = Mathf.Max(0, newAmount);
            trapCharges = Mathf.Max(1, newCharges);
            return this;
        }

        /// <summary>
        /// Задаёт собственный текст способности.
        /// </summary>
        /// <param name="text">Текст отображаемой надписи.</param>
        public CardAbilitySpec WithText(string text)
        {
            customText = text;
            return this;
        }

        /// <summary>Полное описание способности.</summary>
        public string Describe()
        {
            return string.IsNullOrEmpty(customText) ? AbilitySpecText.Describe(this) : customText;
        }
    }
}
