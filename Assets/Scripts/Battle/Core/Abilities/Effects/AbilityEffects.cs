using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Выполнение одного типа эффекта способности. Эффект получает уже проверенный выбор игрока
    /// и меняет бой только через внутренние операции <see cref="BattleEngine"/>, поэтому события и правила урона общие.
    /// </summary>
    internal interface IAbilityEffect
    {
        /// <summary>
        /// Можно ли применить эффект сейчас (есть цель, место в руке, свободная линия…).
        /// </summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        ActionResult CanApply(AbilityContext context);

        /// <summary>
        /// Применяет эффект.
        /// </summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        void Apply(AbilityContext context);
    }

    /// <summary>
    /// Эффект, который можно применить к одной карте на поле без способности-источника (например, ловушкой).
    /// </summary>
    internal interface ICardEffect
    {
        /// <summary>
        /// Применяет эффект к карте.
        /// </summary>
        /// <param name="engine">Бой.</param>
        /// <param name="target">Карта на поле.</param>
        /// <param name="amount">Сила.</param>
        /// <param name="source">Источник (может быть null).</param>
        void ApplyToCard(BattleEngine engine, CardInstance target, int amount, CardInstance source);
    }

    /// <summary>
    /// Реестр эффектов способностей: тип эффекта → его выполнение. Новый эффект добавляется классом и строкой здесь,
    /// без изменения <see cref="BattleEngine"/> и <see cref="AbilitySystem"/>.
    /// </summary>
    internal static class AbilityEffects
    {
        private static readonly Dictionary<AbilityEffectType, IAbilityEffect> Effects = new Dictionary<AbilityEffectType, IAbilityEffect>
        {
            { AbilityEffectType.Weaken, new WeakenEffect() },
            { AbilityEffectType.DamageCard, new DamageCardEffect() },
            { AbilityEffectType.Heal, new HealEffect() },
            { AbilityEffectType.Shield, new ShieldEffect() },
            { AbilityEffectType.Evade, new EvadeEffect() },
            { AbilityEffectType.PushAway, new PushAwayEffect() },
            { AbilityEffectType.DamageHero, new DamageHeroEffect() },
            { AbilityEffectType.GainEnergy, new GainEnergyEffect() },
            { AbilityEffectType.CostDiscount, new CostDiscountEffect() },
            { AbilityEffectType.MoveToLane, new MoveToLaneEffect() },
            { AbilityEffectType.SetLaneTrap, new SetLaneTrapEffect() },
            { AbilityEffectType.CopySelfToHand, new CopySelfToHandEffect() },
            { AbilityEffectType.ReturnFromDiscard, new ReturnFromDiscardEffect() },
            { AbilityEffectType.CopyFromDiscard, new CopyFromDiscardEffect() }
        };

        /// <summary>
        /// Выполнение эффекта; null — эффект не реализован (способность ничего не делает).
        /// </summary>
        /// <param name="type">Тип создаваемого объекта или применяемого эффекта.</param>
        public static IAbilityEffect Get(AbilityEffectType type)
        {
            return Effects.TryGetValue(type, out IAbilityEffect effect) ? effect : null;
        }

        /// <summary>
        /// Эффект, применимый к одной карте (для ловушек); null — такой эффект ловушка применить не может.
        /// </summary>
        /// <param name="type">Тип создаваемого объекта или применяемого эффекта.</param>
        public static ICardEffect GetCardEffect(AbilityEffectType type)
        {
            return Get(type) as ICardEffect;
        }
    }
}
