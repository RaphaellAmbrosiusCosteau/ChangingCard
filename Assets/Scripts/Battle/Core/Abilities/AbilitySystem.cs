using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Выполнение способностей карт в бою. <see cref="BattleEngine"/> сообщает о событиях (розыгрыш, начало и конец раунда,
    /// атака, урон, гибель), а система находит у карт способности с этим триггером, проверяет ограничения
    /// (заряды за бой, раз в раунд, перезарядка, поколения копий) и условие, подбирает цель и передаёт выполнение
    /// эффекту из <see cref="AbilityEffects"/>. О конкретных картах ничего не знает.
    /// Урон по картам собирается и разбирается пачкой (<see cref="ResolveDeferred"/>), чтобы одновременные удары
    /// не зависели от порядка, а способности «получив урон» видели итог всех ударов.
    /// </summary>
    internal sealed class AbilitySystem
    {
        private const int MaxDeferredPasses = 16;

        private readonly BattleEngine engine;
        private readonly List<(CardInstance Target, CardInstance Source)> damaged = new List<(CardInstance, CardInstance)>();

        /// <summary>Связывает подсистему способностей с текущим боем.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        public AbilitySystem(BattleEngine engine)
        {
            this.engine = engine;
        }

        // ---------------------------------------------------------------- Triggers

        /// <summary>
        /// Срабатывание всех способностей карты с указанным триггером.
        /// </summary>
        /// <param name="card">Карта.</param>
        /// <param name="trigger">Триггер.</param>
        /// <param name="choice">Выбор игрока: достаётся первой способности, которой нужен выбор; остальным цель подбирается сама.</param>
        /// <param name="other">Вторая сторона события (атакующий, обидчик).</param>
        /// <param name="lane">Линия события, если карта уже не на поле (гибель).</param>
        public void Trigger(CardInstance card, AbilityTrigger trigger, AbilityChoice choice, CardInstance other = null, int lane = -1)
        {
            bool choiceTaken = false;
            foreach (AbilityState ability in card.Abilities)
            {
                if (ability.Spec.Trigger != trigger)
                {
                    continue;
                }

                AbilityChoice own = AbilityChoice.None;
                if (ability.Spec.ChoiceKind != AbilityChoiceKind.None && !choiceTaken)
                {
                    own = choice;
                    choiceTaken = true;
                }

                var context = new AbilityContext(engine, card, ability, trigger, own, other, lane);
                if (ability.Spec.ChoiceKind != AbilityChoiceKind.None && !AbilityTargeting.Validate(context).Success)
                {
                    context = context.WithChoice(AbilityTargeting.AutoChoice(context, IsApplicable));
                }

                TryRun(context);
            }
        }

        /// <summary>
        /// Способности «перед ударом»: у каждой стороны по очереди, у карт, которые в этом раунде атакуют.
        /// </summary>
        public void TriggerBeforeCombat()
        {
            foreach (SideState side in new[] { engine.Player, engine.Boss })
            {
                foreach (CardInstance card in new List<CardInstance>(side.BoardCards))
                {
                    if (card.IsOnBoard && engine.CanAttackThisRound(card))
                    {
                        Trigger(card, AbilityTrigger.OnAttack, AbilityChoice.None);
                    }
                }
            }
        }

        /// <summary>
        /// Запоминает урон по карте для способностей «получив урон».
        /// </summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        public void NotifyDamaged(CardInstance target, CardInstance source)
        {
            foreach (AbilityState ability in target.Abilities)
            {
                if (ability.Spec.Trigger == AbilityTrigger.OnDamaged)
                {
                    damaged.Add((target, source));
                    return;
                }
            }
        }

        /// <summary>
        /// Разбирает накопленный урон: способности «получив урон» у переживших его карт.
        /// Число проходов ограничено, поэтому взаимные ответные эффекты не зацикливаются.
        /// </summary>
        public void ResolveDeferred()
        {
            for (int pass = 0; pass < MaxDeferredPasses && damaged.Count > 0; pass++)
            {
                var batch = new List<(CardInstance Target, CardInstance Source)>(damaged);
                damaged.Clear();
                foreach ((CardInstance target, CardInstance source) in batch)
                {
                    if (target.IsOnBoard && target.Health > 0)
                    {
                        Trigger(target, AbilityTrigger.OnDamaged, AbilityChoice.None, source);
                    }
                }
            }

            damaged.Clear();
        }

        /// <summary>
        /// Начинает для карты новый раунд счётчиков «раз в раунд».
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public static void ResetRound(CardInstance card)
        {
            foreach (AbilityState ability in card.Abilities)
            {
                ability.UsesThisRound = 0;
            }
        }

        // ---------------------------------------------------------------- Activation and choices

        /// <summary>
        /// Проверяет активацию способности игроком. Без выбора (<paramref name="choice"/> = null) проверяет, что выбрать есть из чего.
        /// Очерёдность хода проверяет движок.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        public ActionResult CanActivate(CardInstance card, int index, AbilityChoice? choice)
        {
            if (index < 0 || index >= card.Abilities.Count)
            {
                return ActionResult.Fail("У карты нет такой способности");
            }

            AbilityState ability = card.Abilities[index];
            if (ability.Spec.Trigger != AbilityTrigger.Activated)
            {
                return ActionResult.Fail("Эта способность срабатывает сама");
            }

            if (!card.IsOnBoard)
            {
                return ActionResult.Fail("Карта не на поле");
            }

            ActionResult ready = Availability(card, ability);
            if (!ready.Success)
            {
                return ready;
            }

            var context = new AbilityContext(engine, card, ability, AbilityTrigger.Activated, choice ?? AbilityChoice.None, null, -1);
            if (!ConditionMet(context))
            {
                return ActionResult.Fail(ConditionReason(ability.Spec.Condition));
            }

            return CheckChoice(context, choice.HasValue);
        }

        /// <summary>
        /// Активирует способность (после <see cref="CanActivate"/>).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        public bool Activate(CardInstance card, int index, AbilityChoice choice)
        {
            var context = new AbilityContext(engine, card, card.Abilities[index], AbilityTrigger.Activated, choice, null, -1);
            return TryRun(context);
        }

        /// <summary>
        /// Первая способность розыгрыша, которой нужен выбор игрока, и есть ли из чего выбирать при розыгрыше в линию.
        /// </summary>
        /// <returns>Что выбрать; <see cref="AbilityChoiceKind.None"/> — выбор не нужен или выбирать не из чего.</returns>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="ability">Способность карты.</param>
        public AbilityChoiceKind PlayChoiceKind(CardInstance card, int lane, out AbilityState ability)
        {
            ability = FindPlayChoiceAbility(card);
            if (ability == null || !Availability(card, ability).Success)
            {
                return AbilityChoiceKind.None;
            }

            var context = new AbilityContext(engine, card, ability, AbilityTrigger.OnPlay, AbilityChoice.None, null, lane);
            return ConditionMet(context) && CheckChoice(context, false).Success ? ability.Spec.ChoiceKind : AbilityChoiceKind.None;
        }

        /// <summary>
        /// Проверяет выбор игрока для способности розыгрыша.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        public ActionResult CheckPlayChoice(CardInstance card, int lane, AbilityChoice choice)
        {
            AbilityState ability = FindPlayChoiceAbility(card);
            if (ability == null)
            {
                return ActionResult.Fail("Этой карте не нужна цель");
            }

            var context = new AbilityContext(engine, card, ability, AbilityTrigger.OnPlay, choice, null, lane);
            return CheckChoice(context, true);
        }

        /// <summary>
        /// Выбор для способности розыгрыша без участия игрока (ход босса).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        public AbilityChoice SuggestPlayChoice(CardInstance card, int lane)
        {
            AbilityState ability = FindPlayChoiceAbility(card);
            if (ability == null)
            {
                return AbilityChoice.None;
            }

            var context = new AbilityContext(engine, card, ability, AbilityTrigger.OnPlay, AbilityChoice.None, null, lane);
            return AbilityTargeting.AutoChoice(context, IsApplicable);
        }

        /// <summary>
        /// Допустимые варианты выбора для активации способности сейчас (ход босса перебирает их и оценивает сам).
        /// Способности без выбора — один вариант <see cref="AbilityChoice.None"/>, если её можно активировать.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        public List<AbilityChoice> ActivationOptions(CardInstance card, int index)
        {
            var options = new List<AbilityChoice>();
            if (!CanActivate(card, index, null).Success)
            {
                return options;
            }

            AbilityState ability = card.Abilities[index];
            if (ability.Spec.ChoiceKind == AbilityChoiceKind.None)
            {
                options.Add(AbilityChoice.None);
                return options;
            }

            var context = new AbilityContext(engine, card, ability, AbilityTrigger.Activated, AbilityChoice.None, null, -1);
            foreach (AbilityChoice candidate in AbilityTargeting.Candidates(context))
            {
                if (CanActivate(card, index, candidate).Success)
                {
                    options.Add(candidate);
                }
            }

            return options;
        }

        /// <summary>
        /// Готова ли способность по своим ограничениям: заряды за бой, раз в раунд, перезарядка, поколение копии.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="ability">Способность карты.</param>
        public ActionResult Availability(CardInstance card, AbilityState ability)
        {
            CardAbilitySpec spec = ability.Spec;
            if (spec.Effect == AbilityEffectType.CopySelfToHand && card.Generation > spec.CopyGenerations)
            {
                return ActionResult.Fail("Это копия: новых копий она не создаёт");
            }

            if (spec.Charges > 0 && ability.UsesThisBattle >= spec.Charges)
            {
                return ActionResult.Fail("Способность исчерпана");
            }

            if (spec.UsesPerRound > 0 && ability.UsesThisRound >= spec.UsesPerRound)
            {
                return ActionResult.Fail(spec.Effect == AbilityEffectType.MoveToLane ? "Карта уже перемещалась в этом раунде" : "Способность уже использована в этом раунде");
            }

            if (ability.ReadyRound > engine.Round)
            {
                return ActionResult.Fail($"Перезарядка: ещё {ability.ReadyRound - engine.Round} р.");
            }

            return ActionResult.Ok;
        }

        // ---------------------------------------------------------------- Internals

        /// <summary>Проверяет условия срабатывания и запускает эффект способности.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        private bool TryRun(AbilityContext context)
        {
            if (!Availability(context.Card, context.Ability).Success || !ConditionMet(context))
            {
                return false;
            }

            IAbilityEffect effect = AbilityEffects.Get(context.Spec.Effect);
            if (effect == null)
            {
                return false;
            }

            if (context.Spec.ChoiceKind != AbilityChoiceKind.None && !AbilityTargeting.Validate(context).Success)
            {
                return false;
            }

            if (!effect.CanApply(context).Success)
            {
                return false;
            }

            AbilityState ability = context.Ability;
            ability.UsesThisBattle++;
            ability.UsesThisRound++;
            if (context.Spec.CooldownRounds > 0)
            {
                ability.ReadyRound = engine.Round + context.Spec.CooldownRounds + 1;
            }

            effect.Apply(context);
            return true;
        }

        /// <summary>
        /// Проверка выбора (если он нужен) и самого эффекта. Без выбора — есть ли хотя бы один подходящий вариант.
        /// </summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        /// <param name="hasChoice">Указывает, указан ли вариант цели.</param>
        private ActionResult CheckChoice(AbilityContext context, bool hasChoice)
        {
            IAbilityEffect effect = AbilityEffects.Get(context.Spec.Effect);
            if (effect == null)
            {
                return ActionResult.Fail("Способность ничего не делает");
            }

            AbilityChoiceKind kind = context.Spec.ChoiceKind;
            if (kind == AbilityChoiceKind.None)
            {
                return effect.CanApply(context);
            }

            if (hasChoice)
            {
                ActionResult valid = AbilityTargeting.Validate(context);
                return valid.Success ? effect.CanApply(context) : valid;
            }

            ActionResult firstRefusal = ActionResult.Fail(AbilityTargeting.NoCandidatesReason(kind));
            bool anyCandidate = false;
            foreach (AbilityChoice candidate in AbilityTargeting.Candidates(context))
            {
                AbilityContext option = context.WithChoice(candidate);
                if (!AbilityTargeting.Validate(option).Success)
                {
                    continue;
                }

                ActionResult applicable = effect.CanApply(option);
                if (applicable.Success)
                {
                    return ActionResult.Ok;
                }

                if (!anyCandidate)
                {
                    anyCandidate = true;
                    firstRefusal = applicable;
                }
            }

            return firstRefusal;
        }

        /// <summary>Проверяет, применим ли эффект к выбранной цели.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        private static bool IsApplicable(AbilityContext context)
        {
            IAbilityEffect effect = AbilityEffects.Get(context.Spec.Effect);
            return effect != null && effect.CanApply(context).Success;
        }

        /// <summary>Находит способность, которой при розыгрыше карты нужен выбор цели.</summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        private static AbilityState FindPlayChoiceAbility(CardInstance card)
        {
            foreach (AbilityState ability in card.Abilities)
            {
                if (ability.Spec.Trigger == AbilityTrigger.OnPlay && ability.Spec.ChoiceKind != AbilityChoiceKind.None)
                {
                    return ability;
                }
            }

            return null;
        }

        /// <summary>Проверяет условие способности в текущей позиции.</summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        private static bool ConditionMet(AbilityContext context)
        {
            switch (context.Spec.Condition)
            {
                case AbilityCondition.EnemyOpposite:
                    return context.Enemy.GetLane(context.Lane) != null;
                case AbilityCondition.NoEnemyOpposite:
                    return context.Enemy.GetLane(context.Lane) == null;
                default:
                    return true;
            }
        }

        /// <summary>Даёт причину отказа при невыполнении условия способности.</summary>
        /// <param name="condition">Условие активации способности.</param>
        private static string ConditionReason(AbilityCondition condition)
        {
            return condition == AbilityCondition.EnemyOpposite ? "Напротив должен стоять враг" : "Линия напротив должна быть пустой";
        }
    }
}
