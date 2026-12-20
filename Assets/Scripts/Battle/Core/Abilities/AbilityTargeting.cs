using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Цели способностей: какие карты и линии затрагивает способность, что должен выбрать игрок,
    /// допустим ли его выбор, какие варианты вообще есть и какой выбрать автоматически (босс, триггеры без участия игрока).
    /// </summary>
    internal static class AbilityTargeting
    {
        /// <summary>
        /// Что должен выбрать игрок для цели способности.
        /// </summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        public static AbilityChoiceKind ChoiceKindOf(AbilityTarget target)
        {
            switch (target)
            {
                case AbilityTarget.ChosenEnemy: return AbilityChoiceKind.EnemyCard;
                case AbilityTarget.ChosenAlly: return AbilityChoiceKind.OwnCard;
                case AbilityTarget.ChosenAdjacentLane: return AbilityChoiceKind.OwnAdjacentLane;
                case AbilityTarget.ChosenEnemyLane: return AbilityChoiceKind.EnemyLane;
                case AbilityTarget.ChosenOwnDiscard: return AbilityChoiceKind.OwnDiscard;
                default: return AbilityChoiceKind.None;
            }
        }

        /// <summary>
        /// Карты на поле, которых касается способность (для эффектов, меняющих карты).
        /// </summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public static List<CardInstance> CardTargets(AbilityContext context)
        {
            var result = new List<CardInstance>();
            SideState own = context.Own;
            SideState enemy = context.Enemy;
            switch (context.Spec.Target)
            {
                case AbilityTarget.Self:
                    Add(result, context.Card);
                    break;
                case AbilityTarget.OppositeEnemy:
                    Add(result, enemy.GetLane(context.Lane));
                    break;
                case AbilityTarget.ChosenEnemy:
                case AbilityTarget.ChosenAlly:
                    Add(result, context.Choice.Card);
                    break;
                case AbilityTarget.AdjacentAllies:
                    Add(result, own.GetLane(context.Lane - 1));
                    Add(result, own.GetLane(context.Lane + 1));
                    break;
                case AbilityTarget.AllEnemies:
                    result.AddRange(enemy.BoardCards);
                    break;
                case AbilityTarget.Source:
                    Add(result, context.Other);
                    break;
            }

            return result;
        }

        /// <summary>
        /// Линия, которой касается способность: для своей стороны — куда перейти, для стороны противника — где поставить ловушку.
        /// </summary>
        /// <returns>Индекс линии или -1, если подходящей нет.</returns>
        /// <param name="context">Контекст срабатывания способности.</param>
        public static int ResolveLane(AbilityContext context)
        {
            SideState own = context.Own;
            SideState enemy = context.Enemy;
            int lane = context.Lane;
            switch (context.Spec.Target)
            {
                case AbilityTarget.ChosenAdjacentLane:
                case AbilityTarget.ChosenEnemyLane:
                    return context.Choice.Lane;
                case AbilityTarget.OppositeLane:
                    return lane;
                case AbilityTarget.FreeAdjacentLane:
                case AbilityTarget.OpenAdjacentLane:
                    bool open = context.Spec.Target == AbilityTarget.OpenAdjacentLane;
                    foreach (int candidate in new[] { lane - 1, lane + 1 })
                    {
                        if (candidate >= 0 && candidate < own.LaneCount && own.GetLane(candidate) == null && (!open || enemy.GetLane(candidate) == null))
                        {
                            return candidate;
                        }
                    }

                    return -1;
                default:
                    return -1;
            }
        }

        /// <summary>
        /// Проверяет выбор игрока для способности с выбираемой целью.
        /// </summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public static ActionResult Validate(AbilityContext context)
        {
            AbilityChoice choice = context.Choice;
            SideState own = context.Own;
            SideState enemy = context.Enemy;
            switch (context.Spec.ChoiceKind)
            {
                case AbilityChoiceKind.EnemyCard:
                    return choice.Card != null && choice.Card.IsOnBoard && choice.Card.Owner != context.Card.Owner
                        ? ActionResult.Ok
                        : ActionResult.Fail("Выберите карту противника для способности");

                case AbilityChoiceKind.OwnCard:
                    return choice.Card != null && choice.Card.IsOnBoard && choice.Card.Owner == context.Card.Owner && choice.Card != context.Card
                        ? ActionResult.Ok
                        : ActionResult.Fail("Выберите свою карту на поле");

                case AbilityChoiceKind.OwnAdjacentLane:
                    if (choice.Lane < 0 || choice.Lane >= own.LaneCount || System.Math.Abs(choice.Lane - context.Lane) != 1)
                    {
                        return ActionResult.Fail("Можно перейти только в соседнюю линию");
                    }

                    return own.GetLane(choice.Lane) == null ? ActionResult.Ok : ActionResult.Fail($"Линия {choice.Lane + 1} занята");

                case AbilityChoiceKind.EnemyLane:
                    return choice.Lane >= 0 && choice.Lane < enemy.LaneCount ? ActionResult.Ok : ActionResult.Fail("Выберите линию противника");

                case AbilityChoiceKind.OwnDiscard:
                    if (choice.Card == null)
                    {
                        return ActionResult.Fail("Выберите карту из своего сброса");
                    }

                    if (own.MutableDiscard.Contains(choice.Card))
                    {
                        return ActionResult.Ok;
                    }

                    return enemy.MutableDiscard.Contains(choice.Card) || choice.Card.Owner != context.Card.Owner
                        ? ActionResult.Fail("Можно выбрать только карту из своего сброса")
                        : ActionResult.Fail("Этой карты нет в вашем сбросе");

                default:
                    return ActionResult.Ok;
            }
        }

        /// <summary>
        /// Все варианты выбора для способности (без проверки самого эффекта).
        /// </summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public static List<AbilityChoice> Candidates(AbilityContext context)
        {
            var result = new List<AbilityChoice>();
            SideState own = context.Own;
            SideState enemy = context.Enemy;
            switch (context.Spec.ChoiceKind)
            {
                case AbilityChoiceKind.EnemyCard:
                    foreach (CardInstance card in enemy.BoardCards)
                    {
                        result.Add(AbilityChoice.ForCard(card));
                    }

                    break;
                case AbilityChoiceKind.OwnCard:
                    foreach (CardInstance card in own.BoardCards)
                    {
                        if (card != context.Card)
                        {
                            result.Add(AbilityChoice.ForCard(card));
                        }
                    }

                    break;
                case AbilityChoiceKind.OwnAdjacentLane:
                    foreach (int lane in new[] { context.Lane - 1, context.Lane + 1 })
                    {
                        if (lane >= 0 && lane < own.LaneCount && own.GetLane(lane) == null)
                        {
                            result.Add(AbilityChoice.ForLane(lane));
                        }
                    }

                    break;
                case AbilityChoiceKind.EnemyLane:
                    for (int lane = 0; lane < enemy.LaneCount; lane++)
                    {
                        result.Add(AbilityChoice.ForLane(lane));
                    }

                    break;
                case AbilityChoiceKind.OwnDiscard:
                    foreach (CardInstance card in own.DiscardCards)
                    {
                        result.Add(AbilityChoice.ForCard(card));
                    }

                    break;
            }

            return result;
        }

        /// <summary>
        /// Причина, по которой выбирать не из чего.
        /// </summary>
        /// <param name="kind">Тип действия или объекта, определяющий его обработку.</param>
        public static string NoCandidatesReason(AbilityChoiceKind kind)
        {
            switch (kind)
            {
                case AbilityChoiceKind.EnemyCard: return "На столе нет карт противника";
                case AbilityChoiceKind.OwnCard: return "Нет другой своей карты на столе";
                case AbilityChoiceKind.OwnAdjacentLane: return "Рядом нет пустой линии";
                case AbilityChoiceKind.EnemyLane: return "Нет линии для этой способности";
                case AbilityChoiceKind.OwnDiscard: return "В вашем сбросе нет карт";
                default: return "Нет подходящей цели";
            }
        }

        /// <summary>
        /// Подбирает выбор без участия игрока: самый сильный враг, первая свободная линия,
        /// пустая линия противника, самая дорогая карта сброса. Возвращает только допустимый выбор.
        /// </summary>
        /// <param name="context">Срабатывание.</param>
        /// <param name="isApplicable">Проверка эффекта для варианта.</param>
        /// <returns>Выбор или <see cref="AbilityChoice.None"/>, если вариантов нет.</returns>
        public static AbilityChoice AutoChoice(AbilityContext context, System.Func<AbilityContext, bool> isApplicable)
        {
            AbilityChoice best = AbilityChoice.None;
            int bestScore = int.MinValue;
            foreach (AbilityChoice candidate in Candidates(context))
            {
                AbilityContext option = context.WithChoice(candidate);
                if (!Validate(option).Success || !isApplicable(option))
                {
                    continue;
                }

                int score = Score(context, candidate);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best;
        }

        /// <summary>Оценивает пригодность цели для автоматического выбора.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        /// <param name="candidate">Проверяемый вариант выбора.</param>
        private static int Score(AbilityContext context, AbilityChoice candidate)
        {
            BattleEngine engine = context.Engine;
            switch (context.Spec.ChoiceKind)
            {
                case AbilityChoiceKind.EnemyCard:
                case AbilityChoiceKind.OwnCard:
                    return engine.GetAttack(candidate.Card);
                case AbilityChoiceKind.EnemyLane:
                    // Ловушка полезнее там, куда противник ещё может выложить карту, — в пустой линии.
                    return context.Enemy.GetLane(candidate.Lane) == null ? 1 : 0;
                case AbilityChoiceKind.OwnDiscard:
                    return candidate.Card.Definition.Cost * 10 - candidate.Card.Generation;
                default:
                    return 0;
            }
        }

        /// <summary>Добавляет карту в список допустимых целей при её наличии.</summary>
        /// <param name="result">Накапливаемый или возвращаемый результат операции.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        private static void Add(List<CardInstance> result, CardInstance card)
        {
            if (card != null && card.IsOnBoard)
            {
                result.Add(card);
            }
        }
    }
}
