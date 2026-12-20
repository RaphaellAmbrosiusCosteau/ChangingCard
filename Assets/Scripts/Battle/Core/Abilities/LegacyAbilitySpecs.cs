namespace ChangingCard.Battle
{
    /// <summary>
    /// Выражает прежние способности-перечисления (<see cref="CardAbility"/>), которые срабатывают по событию,
    /// через описание способности, чтобы их выполняла та же <see cref="AbilitySystem"/>, что и новые.
    /// Постоянные модификаторы характеристик (броня, защита соседей, аура, бонусы удара, обход) — не события:
    /// они по-прежнему учитываются в расчёте атаки и урона <see cref="BattleEngine"/> и сюда не попадают.
    /// Данные карт не меняются: поле <c>ability</c> в ассетах остаётся прежним.
    /// </summary>
    public static class LegacyAbilitySpecs
    {
        /// <summary>
        /// Описание способности для прежнего типа.
        /// </summary>
        /// <param name="ability">Прежняя способность.</param>
        /// <param name="value">Её сила.</param>
        /// <returns>Описание или null, если способность — постоянный модификатор или её нет.</returns>
        public static CardAbilitySpec Create(CardAbility ability, int value)
        {
            CardAbilitySpec spec;
            switch (ability)
            {
                case CardAbility.EnergyGenerator:
                    spec = new CardAbilitySpec(AbilityTrigger.RoundStart, AbilityEffectType.GainEnergy, AbilityTarget.Owner, value);
                    break;
                case CardAbility.CostDiscount:
                    spec = new CardAbilitySpec(AbilityTrigger.RoundStart, AbilityEffectType.CostDiscount, AbilityTarget.Owner, value);
                    break;
                case CardAbility.WeakenTarget:
                    spec = new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.Weaken, AbilityTarget.ChosenEnemy, value);
                    break;
                case CardAbility.WeakenOpposite:
                    spec = new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.Weaken, AbilityTarget.OppositeEnemy, value);
                    break;
                case CardAbility.Regeneration:
                    spec = new CardAbilitySpec(AbilityTrigger.RoundEnd, AbilityEffectType.Heal, AbilityTarget.Self, value);
                    break;
                case CardAbility.DirectDamageOnPlay:
                    spec = new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.DamageHero, AbilityTarget.EnemyHero, value);
                    break;
                case CardAbility.Mobile:
                    spec = new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.MoveToLane, AbilityTarget.ChosenAdjacentLane, 0).WithLimits(0, 1);
                    break;
                case CardAbility.PushOpposite:
                    spec = new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.PushAway, AbilityTarget.OppositeEnemy, value);
                    break;
                case CardAbility.NomadShift:
                    spec = new CardAbilitySpec(AbilityTrigger.OnAttack, AbilityEffectType.MoveToLane, AbilityTarget.OpenAdjacentLane, 0)
                        .WithCondition(AbilityCondition.EnemyOpposite);
                    break;
                default:
                    return null;
            }

            return spec.WithText(CardAbilityText.Describe(ability, value));
        }
    }
}
