namespace ChangingCard.Battle
{
    /// <summary>
    /// Переход карты в соседнюю линию своей стороны. Карта сохраняет здоровье, модификаторы и раунд выставления,
    /// поэтому новой атаки переход не даёт: выложенная в этом раунде карта по-прежнему атакует только со следующего,
    /// а атаковавшая в этом раунде — не атакует второй раз.
    /// </summary>
    internal sealed class MoveToLaneEffect : IAbilityEffect
    {
        /// <summary>Проверяет предварительные условия конкретного эффекта способности.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public ActionResult CanApply(AbilityContext context)
        {
            if (!context.Card.IsOnBoard)
            {
                return ActionResult.Fail("Карта не на поле");
            }

            int lane = AbilityTargeting.ResolveLane(context);
            if (lane < 0 || lane >= context.Own.LaneCount || System.Math.Abs(lane - context.Card.Lane) != 1)
            {
                return ActionResult.Fail("Рядом нет пустой линии");
            }

            return context.Own.GetLane(lane) == null ? ActionResult.Ok : ActionResult.Fail($"Линия {lane + 1} занята");
        }

        /// <summary>Перемещает карту в выбранную свободную линию.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public void Apply(AbilityContext context)
        {
            CardInstance card = context.Card;
            int lane = AbilityTargeting.ResolveLane(context);
            string name = card.Definition.DisplayName;
            string message = context.Trigger == AbilityTrigger.Activated ? $"{name} переходит на линию {lane + 1}"
                : context.Spec.Target == AbilityTarget.OpenAdjacentLane ? $"{name} уходит в открытую линию {lane + 1}"
                : $"{name} уходит на линию {lane + 1}";
            context.Engine.MoveCardInternal(card, lane, message);
            if (context.Trigger == AbilityTrigger.Activated)
            {
                card.MovedThisRound = true;
            }
        }
    }

    /// <summary>
    /// Ловушка на линии противника: срабатывает, когда противник выкладывает карту в эту линию (<see cref="LaneTrap"/>).
    /// На одной линии — не больше одной ловушки.
    /// </summary>
    internal sealed class SetLaneTrapEffect : IAbilityEffect
    {
        /// <summary>Проверяет предварительные условия конкретного эффекта способности.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public ActionResult CanApply(AbilityContext context)
        {
            int lane = AbilityTargeting.ResolveLane(context);
            if (lane < 0 || lane >= context.Enemy.LaneCount)
            {
                return ActionResult.Fail("Нет линии для ловушки");
            }

            if (context.Enemy.GetTrap(lane) != null)
            {
                return ActionResult.Fail($"На линии {lane + 1} противника уже стоит ловушка");
            }

            return AbilityEffects.GetCardEffect(context.Spec.TrapEffect) != null ? ActionResult.Ok : ActionResult.Fail("У ловушки не задан эффект");
        }

        /// <summary>Помещает в линию ловушку с параметрами способности.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public void Apply(AbilityContext context)
        {
            CardAbilitySpec spec = context.Spec;
            int lane = AbilityTargeting.ResolveLane(context);
            var trap = new LaneTrap(context.Card.Owner, lane, context.Card.Definition.DisplayName, spec.TrapEffect, spec.TrapAmount, spec.TrapCharges);
            context.Engine.AddTrap(context.Enemy, trap, context.Card);
        }
    }
}
