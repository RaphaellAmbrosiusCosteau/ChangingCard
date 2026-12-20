namespace ChangingCard.Battle
{
    /// <summary>
    /// Копия этой карты в руке владельца: новая карта боя с тем же определением (те же характеристики и способности,
    /// без полученного урона и усилений). Рука заполнена — копия уходит в сброс. Сколько поколений копий тоже копируют,
    /// задаёт <see cref="CardAbilitySpec.CopyGenerations"/> (проверяется в <see cref="AbilitySystem"/>).
    /// </summary>
    internal sealed class CopySelfToHandEffect : IAbilityEffect
    {
        /// <summary>Проверяет предварительные условия конкретного эффекта способности.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public ActionResult CanApply(AbilityContext context)
        {
            return ActionResult.Ok;
        }

        /// <summary>Создаёт в руке копию карты, вызвавшей эффект.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public void Apply(AbilityContext context)
        {
            CardInstance card = context.Card;
            context.Engine.CreateCopy(card, card.Generation + 1, false);
        }
    }

    /// <summary>
    /// Возвращает выбранную карту своего сброса в руку: та же карта боя, владелец прежний, состояние — как у взятой карты.
    /// </summary>
    internal sealed class ReturnFromDiscardEffect : IAbilityEffect
    {
        /// <summary>Проверяет предварительные условия конкретного эффекта способности.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public ActionResult CanApply(AbilityContext context)
        {
            return context.HandSpace > 0 ? ActionResult.Ok : ActionResult.Fail($"Рука заполнена ({context.Engine.Rules.MaxHandSize})");
        }

        /// <summary>Возвращает выбранную карту из сброса в руку.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public void Apply(AbilityContext context)
        {
            context.Engine.ReturnFromDiscard(context.Choice.Card);
        }
    }

    /// <summary>
    /// Копия выбранной карты своего сброса в руке: новая карта боя, исходная остаётся в сбросе.
    /// </summary>
    internal sealed class CopyFromDiscardEffect : IAbilityEffect
    {
        /// <summary>Проверяет предварительные условия конкретного эффекта способности.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public ActionResult CanApply(AbilityContext context)
        {
            return context.HandSpace > 0 ? ActionResult.Ok : ActionResult.Fail($"Рука заполнена ({context.Engine.Rules.MaxHandSize})");
        }

        /// <summary>Создаёт в руке копию выбранной карты из сброса.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public void Apply(AbilityContext context)
        {
            CardInstance original = context.Choice.Card;
            context.Engine.CreateCopy(original, original.Generation + 1, true);
        }
    }
}
