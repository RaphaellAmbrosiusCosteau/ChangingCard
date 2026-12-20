namespace ChangingCard.Battle
{
    /// <summary>
    /// Эффект над картами на поле: применяется к каждой цели способности (<see cref="AbilityTargeting.CardTargets"/>).
    /// </summary>
    internal abstract class CardStatEffect : IAbilityEffect, ICardEffect
    {
        /// <inheritdoc />
        public ActionResult CanApply(AbilityContext context)
        {
            return AbilityTargeting.CardTargets(context).Count > 0 ? ActionResult.Ok : ActionResult.Fail("Нет подходящей цели");
        }

        /// <inheritdoc />
        public void Apply(AbilityContext context)
        {
            foreach (CardInstance target in AbilityTargeting.CardTargets(context))
            {
                ApplyToCard(context.Engine, target, context.Spec.Amount, context.Card);
            }
        }

        /// <inheritdoc />
        public abstract void ApplyToCard(BattleEngine engine, CardInstance target, int amount, CardInstance source);
    }

    /// <summary>Ослабление атаки цели.</summary>
    internal sealed class WeakenEffect : CardStatEffect
    {
        /// <summary>Применяет эффект к указанной карте с учётом источника и величины.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        public override void ApplyToCard(BattleEngine engine, CardInstance target, int amount, CardInstance source)
        {
            engine.Weaken(target, amount);
        }
    }

    /// <summary>Урон цели эффектом (не атака: уклонение от него не спасает).</summary>
    internal sealed class DamageCardEffect : CardStatEffect
    {
        /// <summary>Применяет эффект к указанной карте с учётом источника и величины.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        public override void ApplyToCard(BattleEngine engine, CardInstance target, int amount, CardInstance source)
        {
            engine.DealDamageToCard(target, amount, source);
        }
    }

    /// <summary>Лечение цели.</summary>
    internal sealed class HealEffect : CardStatEffect
    {
        /// <summary>Применяет эффект к указанной карте с учётом источника и величины.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        public override void ApplyToCard(BattleEngine engine, CardInstance target, int amount, CardInstance source)
        {
            engine.HealCard(target, amount);
        }
    }

    /// <summary>Временный щит цели.</summary>
    internal sealed class ShieldEffect : CardStatEffect
    {
        /// <summary>Применяет эффект к указанной карте с учётом источника и величины.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        public override void ApplyToCard(BattleEngine engine, CardInstance target, int amount, CardInstance source)
        {
            engine.ApplyShield(target, amount);
        }
    }

    /// <summary>Уклонение от следующих атак.</summary>
    internal sealed class EvadeEffect : CardStatEffect
    {
        /// <summary>Применяет эффект к указанной карте с учётом источника и величины.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        public override void ApplyToCard(BattleEngine engine, CardInstance target, int amount, CardInstance source)
        {
            engine.GrantEvade(target, amount);
        }
    }

    /// <summary>Сдвиг цели в соседнюю пустую линию её стороны; если некуда — ослабление.</summary>
    internal sealed class PushAwayEffect : CardStatEffect
    {
        /// <summary>Применяет эффект к указанной карте с учётом источника и величины.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        public override void ApplyToCard(BattleEngine engine, CardInstance target, int amount, CardInstance source)
        {
            SideState side = engine.GetSide(target.Owner);
            int lane = BattleEngine.FindFreeNeighbourLane(side, target.Lane);
            if (lane >= 0)
            {
                string who = source != null ? source.Definition.DisplayName : "Эффект";
                engine.MoveCardInternal(target, lane, $"{who} сдвигает {target.Definition.DisplayName} на линию {lane + 1}");
            }
            else
            {
                engine.Weaken(target, amount);
            }
        }
    }
}
