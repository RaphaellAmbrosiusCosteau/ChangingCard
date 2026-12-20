namespace ChangingCard.Battle
{
    /// <summary>Урон вражескому герою.</summary>
    internal sealed class DamageHeroEffect : IAbilityEffect
    {
        /// <summary>Проверяет предварительные условия конкретного эффекта способности.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public ActionResult CanApply(AbilityContext context)
        {
            return context.Spec.Amount > 0 ? ActionResult.Ok : ActionResult.Fail("Нет урона");
        }

        /// <summary>Наносит герою урон, заданный способностью.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public void Apply(AbilityContext context)
        {
            context.Engine.DealDamageToHero(context.Card.Owner.Opponent(), context.Spec.Amount, context.Card);
        }
    }

    /// <summary>Энергия владельцу.</summary>
    internal sealed class GainEnergyEffect : IAbilityEffect
    {
        /// <summary>Проверяет предварительные условия конкретного эффекта способности.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public ActionResult CanApply(AbilityContext context)
        {
            return ActionResult.Ok;
        }

        /// <summary>Пополняет запас энергии указанной стороны.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public void Apply(AbilityContext context)
        {
            context.Engine.ChangeEnergy(context.Own, context.Spec.Amount, context.Card, context.Card.Definition.DisplayName);
        }
    }

    /// <summary>Скидка на первую карту владельца в этом раунде (снимается розыгрышем).</summary>
    internal sealed class CostDiscountEffect : IAbilityEffect
    {
        /// <summary>Проверяет предварительные условия конкретного эффекта способности.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public ActionResult CanApply(AbilityContext context)
        {
            return ActionResult.Ok;
        }

        /// <summary>Изменяет скидку на следующий розыгрыш карты.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public void Apply(AbilityContext context)
        {
            context.Own.CostDiscount += context.Spec.Amount;
        }
    }
}
