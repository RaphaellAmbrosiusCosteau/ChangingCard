using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// ИИ босса. Действует только через публичные действия <see cref="BattleEngine"/>, то есть по тем же правилам энергии,
    /// линий и лимитов, что и игрок (плюс ограничения фазы — <see cref="BossBehaviour"/>), и видит только открытую
    /// информацию: поле, ловушки, здоровье, свою руку и сброс. Руку и колоду игрока и будущие доборы он не знает.
    /// Карты босс получает так же, как игрок: стартовая рука и автоматический добор в начале хода.
    /// Перед каждым розыгрышем ИИ оценивает все пары «карта — линия»: короткий поединок с картой напротив
    /// (кто кого убьёт за несколько раундов с учётом атаки, брони, защиты соседей, щита, уклонения и восстановления),
    /// закрытый урон по своему герою, урон по герою игрока через пустую линию, способности карты и её стоимость.
    /// Ход разыгрывается, только если его оценка не ниже порога фазы; ИИ может копить энергию на более сильную карту
    /// и не обязан занимать каждую свободную линию. Затем — способности карт на столе, полезный расходник
    /// и особая способность. Веса и пороги берутся из поведения текущей фазы, поэтому разные фазы и боссы различаются
    /// данными, а не кодом. Все циклы ограничены, поэтому ход всегда завершается.
    /// </summary>
    public static class BossAI
    {
        private const int MaxActions = 16;

        /// <summary>Сколько следующих раундов просчитывает поединок в линии (кроме текущего).</summary>
        private const int LookaheadRounds = 3;

        /// <summary>Сколько раундов в среднем карта бьёт героя через пустую линию, пока игрок её не закроет.</summary>
        private const float OpenLaneRounds = 1.5f;

        /// <summary>То же для карты, которая бьёт героя в обход карты напротив.</summary>
        private const float OutflankRounds = 2.5f;

        /// <summary>Цена одной единицы энергии в очках оценки.</summary>
        private const float EnergyCost = 0.75f;

        /// <summary>Своя карта после гибели вернётся через сброс, поэтому её потеря стоит меньше её полной ценности.</summary>
        private const float OwnLossFactor = 0.8f;

        /// <summary>
        /// Выполняет ход босса.
        /// </summary>
        /// <param name="engine">Бой в фазе хода босса.</param>
        public static void TakeTurn(BattleEngine engine)
        {
            for (int i = 0; i < MaxActions && !engine.IsFinished; i++)
            {
                if (!TryPlayBestCard(engine))
                {
                    break;
                }
            }

            for (int i = 0; i < MaxActions && !engine.IsFinished; i++)
            {
                if (!TryActivateBestAbility(engine))
                {
                    break;
                }
            }

            if (!engine.IsFinished)
            {
                TryUseConsumable(engine);
            }

            if (!engine.IsFinished)
            {
                TryUseBossAbility(engine);
            }
        }

        /// <summary>
        /// Оценивает розыгрыш карты босса из руки в линию (чем больше, тем выгоднее; стоимость уже вычтена).
        /// Розыгрыш с оценкой ниже <see cref="BossBehaviour.MinPlayValue"/> босс не делает.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        public static float EvaluatePlay(BattleEngine engine, CardInstance card, int lane)
        {
            return EvaluateLane(engine, card, lane, false) + PlayAbilitiesValue(engine, card, lane) - engine.GetPlayCost(card) * EnergyCost;
        }

        // ---------------------------------------------------------------- Розыгрыш

        /// <summary>Оценённый вариант розыгрыша карты босса.</summary>
        private readonly struct PlayOption
        {
            /// <summary>Запоминает линию, стоимость и оценку варианта розыгрыша.</summary>
            /// <param name="card">Игровой экземпляр карты.</param>
            /// <param name="lane">Индекс линии боя.</param>
            /// <param name="score">Числовая оценка варианта.</param>
            /// <param name="cost">Стоимость розыгрыша карты или оценки действия.</param>
            public PlayOption(CardInstance card, int lane, float score, int cost)
            {
                Card = card;
                Lane = lane;
                Score = score;
                Cost = cost;
            }

            public CardInstance Card { get; }

            public int Lane { get; }

            public float Score { get; }

            public int Cost { get; }

            public bool IsValid => Card != null;
        }

        /// <summary>
        /// Выбирает и разыгрывает лучший ход, если он достаточно выгоден. Если лучший ход становится доступен
        /// только с энергией расходника — сначала применяет расходник.
        /// </summary>
        /// <returns>True, если карта разыграна.</returns>
        /// <param name="engine">Движок текущего боя.</param>
        private static bool TryPlayBestCard(BattleEngine engine)
        {
            SideState side = engine.Boss;
            float threshold = engine.BossBehaviour.MinPlayValue;
            int snackIndex = FindEnergySnack(engine, out int snackAmount);
            List<PlayOption> options = CollectPlays(engine, side.Energy + snackAmount);
            if (options.Count == 0)
            {
                return false;
            }

            options.Sort((a, b) => b.Score.CompareTo(a.Score));
            PlayOption saveFor = FindCardToSaveFor(engine, side.Energy + snackAmount);
            foreach (PlayOption option in options)
            {
                if (option.Score < threshold)
                {
                    return false;
                }

                // Не тратить энергию на мелочь, если на следующий раунд можно накопить на заметно лучшую карту.
                if (saveFor.IsValid && saveFor.Score > option.Score + 1f && side.FreeLaneCount < side.LaneCount
                    && side.Energy + snackAmount - option.Cost + engine.Rules.EnergyPerRound < saveFor.Cost)
                {
                    continue;
                }

                if (option.Cost > side.Energy)
                {
                    if (snackIndex < 0 || !engine.UseConsumable(BattleSide.Boss, snackIndex, null).Success)
                    {
                        continue;
                    }
                }

                AbilityChoice choice = engine.SuggestPlayChoice(option.Card, option.Lane);
                return engine.PlayCard(option.Card, option.Lane, choice).Success;
            }

            return false;
        }

        /// <summary>
        /// Все допустимые розыгрыши при указанном запасе энергии (лимиты раунда и поля, свободные линии — как в движке).
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="energy">Доступная энергия.</param>
        private static List<PlayOption> CollectPlays(BattleEngine engine, int energy)
        {
            SideState side = engine.Boss;
            var options = new List<PlayOption>();
            if (side.PlaysThisRound >= engine.GetPlayLimit(BattleSide.Boss)
                || side.LaneCount - side.FreeLaneCount >= engine.GetBoardLimit(BattleSide.Boss))
            {
                return options;
            }

            foreach (CardInstance card in side.Hand)
            {
                int cost = engine.GetPlayCost(card);
                if (cost > energy)
                {
                    continue;
                }

                for (int lane = 0; lane < side.LaneCount; lane++)
                {
                    if (side.GetLane(lane) != null)
                    {
                        continue;
                    }

                    options.Add(new PlayOption(card, lane, EvaluatePlay(engine, card, lane), cost));
                }
            }

            return options;
        }

        /// <summary>
        /// Лучший розыгрыш карты, на которую сейчас не хватает энергии, но хватит в следующем раунде.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="energy">Доступная энергия.</param>
        private static PlayOption FindCardToSaveFor(BattleEngine engine, int energy)
        {
            SideState side = engine.Boss;
            PlayOption best = default;
            int nextEnergy = Mathf.Min(engine.Rules.MaxEnergy, energy + engine.Rules.EnergyPerRound);
            foreach (CardInstance card in side.Hand)
            {
                int cost = engine.GetPlayCost(card);
                if (cost <= energy || cost > nextEnergy)
                {
                    continue;
                }

                for (int lane = 0; lane < side.LaneCount; lane++)
                {
                    if (side.GetLane(lane) == null)
                    {
                        float score = EvaluatePlay(engine, card, lane);
                        if (!best.IsValid || score > best.Score)
                        {
                            best = new PlayOption(card, lane, score, cost);
                        }
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Расходник энергии из предложения раунда, если его можно применить.
        /// </summary>
        /// <returns>Индекс в предложении или -1.</returns>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        private static int FindEnergySnack(BattleEngine engine, out int amount)
        {
            SideState side = engine.Boss;
            for (int i = 0; i < side.Offers.Count; i++)
            {
                ConsumableDefinition item = side.Offers[i];
                if (item.Type == ConsumableType.EnergySnack && engine.CanUseConsumable(BattleSide.Boss, i, null).Success)
                {
                    amount = Mathf.Min(item.Amount, engine.Rules.MaxEnergy - side.Energy);
                    return i;
                }
            }

            amount = 0;
            return -1;
        }

        // ---------------------------------------------------------------- Оценка линии

        /// <summary>
        /// Итог короткого поединка карты с картой напротив.
        /// </summary>
        private struct Duel
        {
            /// <summary>Раунд гибели своей карты (0 — текущий) или -1, если она переживёт расчёт.</summary>
            public int OwnDies;

            /// <summary>Раунд гибели карты напротив или -1.</summary>
            public int EnemyDies;

            /// <summary>Сколько ударов карты напротив приняла своя карта вместо героя.</summary>
            public int BlockedHits;

            /// <summary>Здоровье карты напротив в конце расчёта.</summary>
            public int EnemyHealthLeft;
        }

        /// <summary>
        /// Оценивает карту в линии без учёта стоимости и способностей розыгрыша: поединок с картой напротив,
        /// закрытые удары по своему герою, удары по герою игрока, поддержка соседей.
        /// </summary>
        /// <param name="engine">Бой.</param>
        /// <param name="card">Карта босса (в руке или на столе).</param>
        /// <param name="lane">Линия, где карта будет стоять.</param>
        /// <param name="onBoard">Карта уже на столе (для перемещения): может атаковать в этом раунде, если не выложена только что.</param>
        private static float EvaluateLane(BattleEngine engine, CardInstance card, int lane, bool onBoard)
        {
            SideState own = engine.GetSide(card.Owner);
            SideState enemy = engine.GetOpponent(card.Owner);
            BossBehaviour behaviour = engine.BossBehaviour;
            float aggression = behaviour.Aggression * (enemy.Health <= 8 ? 1.5f : 1f);
            float caution = behaviour.Caution * (1f + 0.5f * (1f - engine.BossPhases.RemainingHealth / (float)Mathf.Max(1, engine.BossDefinition.TotalHealth)));

            int attack = ProjectedAttack(engine, card, lane);
            int health = card.Health;
            LaneTrap trap = own.GetTrap(lane);
            float trapPenalty = 0f;
            if (trap != null && !onBoard)
            {
                switch (trap.Effect)
                {
                    case AbilityEffectType.DamageCard:
                        health -= Mathf.Max(0, trap.Amount - ProjectedReduction(engine, card, lane));
                        break;
                    case AbilityEffectType.Weaken:
                        attack = Mathf.Max(0, attack - trap.Amount);
                        break;
                    default:
                        trapPenalty = 2f;
                        break;
                }

                if (health <= 0)
                {
                    return -Worth(engine, card) * OwnLossFactor;
                }
            }

            float score = -trapPenalty + SupportValue(engine, card, lane);
            bool attacksNow = onBoard && card.PlacedRound < engine.Round;
            CardInstance opposite = enemy.GetLane(lane);
            bool outflank = card.Has(CardAbility.Outflank);
            if (opposite == null || outflank)
            {
                // Удар по герою игрока: через пустую линию — пока игрок её не закроет, в обход — каждый раунд.
                int face = attack + (opposite == null && card.Has(CardAbility.OpenLaneStrike) ? card.AbilityValue : 0);
                score += face * aggression * (outflank ? OutflankRounds : OpenLaneRounds) * (attacksNow ? 1.5f : 1f);
                score += 0.15f * health;
                if (opposite == null)
                {
                    return score;
                }
            }

            Duel duel = SimulateDuel(engine, card, attack, health, lane, opposite, attacksNow, !outflank);
            float enemyWorth = Worth(engine, opposite);
            if (duel.EnemyDies >= 0)
            {
                score += enemyWorth * Discount(duel.EnemyDies);
                if (duel.OwnDies < 0 && !outflank)
                {
                    // Победив, карта дальше бьёт героя через опустевшую линию.
                    score += attack * aggression * 0.5f * (LookaheadRounds - duel.EnemyDies);
                }
            }
            else
            {
                float wounded = Mathf.Max(0, opposite.Health - duel.EnemyHealthLeft) / (float)Mathf.Max(1, opposite.MaxHealth);
                score += 0.4f * wounded * enemyWorth;
            }

            if (duel.OwnDies >= 0)
            {
                score -= Worth(engine, card) * OwnLossFactor * Discount(duel.OwnDies);
            }

            // Удары, которые без этой карты пришлись бы по герою босса.
            if (!opposite.Has(CardAbility.Outflank))
            {
                int faceDamage = engine.GetAttack(opposite) + (opposite.Has(CardAbility.OpenLaneStrike) ? opposite.AbilityValue : 0);
                score += duel.BlockedHits * faceDamage * caution;
            }

            return score;
        }

        /// <summary>
        /// Просчитывает поединок своей карты (атака и здоровье уже с учётом ловушки) с картой напротив на несколько раундов:
        /// одновременные удары, броня и защита соседей, щит текущего раунда, уклонение, восстановление в конце раунда.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="attack">Значение атаки.</param>
        /// <param name="health">Текущее здоровье.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="enemy">Противоположная сторона боя.</param>
        /// <param name="attacksNow">Признак участия карты в текущей группе ударов.</param>
        /// <param name="hitsEnemy">Указывает, поражает ли эффект противника.</param>
        private static Duel SimulateDuel(BattleEngine engine, CardInstance card, int attack, int health, int lane, CardInstance enemy,
                                         bool attacksNow, bool hitsEnemy)
        {
            int ownReduction = ProjectedReduction(engine, card, lane);
            int enemyReductionNow = engine.GetDamageReduction(enemy);
            int enemyReductionLater = enemyReductionNow - enemy.Shield;
            int ownHit = hitsEnemy ? attack + (card.Has(CardAbility.GiantSlayer) && engine.GetAttack(enemy) + enemy.Health > attack + health ? card.AbilityValue : 0) : 0;
            int enemyAttack = engine.GetAttack(enemy);
            int enemyHit = enemy.Has(CardAbility.Outflank) ? 0
                : enemyAttack + (enemy.Has(CardAbility.GiantSlayer) && attack + health > enemyAttack + enemy.Health ? enemy.AbilityValue : 0);
            int ownRegen = SelfHealPerRound(card);
            int enemyRegen = SelfHealPerRound(enemy);
            int evade = enemy.EvadeCharges;
            int ownHealth = health;
            int enemyHealth = enemy.Health;
            var duel = new Duel { OwnDies = -1, EnemyDies = -1 };

            for (int round = 0; round <= LookaheadRounds; round++)
            {
                bool ownStrikes = ownHit > 0 && (round > 0 || attacksNow);
                bool enemyStrikes = enemyHit > 0 && (round > 0 || engine.CanAttackThisRound(enemy));
                if (ownStrikes)
                {
                    if (evade > 0)
                    {
                        evade--;
                    }
                    else
                    {
                        enemyHealth -= Mathf.Max(0, ownHit - (round == 0 ? enemyReductionNow : enemyReductionLater));
                    }
                }

                if (enemyStrikes)
                {
                    ownHealth -= Mathf.Max(0, enemyHit - ownReduction);
                    duel.BlockedHits++;
                }

                if (enemyHealth <= 0)
                {
                    duel.EnemyDies = round;
                }

                if (ownHealth <= 0)
                {
                    duel.OwnDies = round;
                }

                if (enemyHealth <= 0 || ownHealth <= 0)
                {
                    break;
                }

                ownHealth = Mathf.Min(card.MaxHealth, ownHealth + ownRegen);
                enemyHealth = Mathf.Min(enemy.MaxHealth, enemyHealth + enemyRegen);
            }

            duel.EnemyHealthLeft = Mathf.Max(0, enemyHealth);
            return duel;
        }

        /// <summary>
        /// Польза для соседей: защита и усиление атаки союзников в соседних линиях.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        private static float SupportValue(BattleEngine engine, CardInstance card, int lane)
        {
            if (!card.Has(CardAbility.GuardNeighbors) && !card.Has(CardAbility.AllyAttackAura))
            {
                return 0f;
            }

            SideState own = engine.GetSide(card.Owner);
            int neighbours = 0;
            foreach (int side in new[] { lane - 1, lane + 1 })
            {
                CardInstance ally = own.GetLane(side);
                if (ally != null && ally != card)
                {
                    neighbours++;
                }
            }

            return 1.5f * card.AbilityValue * neighbours;
        }

        // ---------------------------------------------------------------- Способности

        /// <summary>
        /// Ценность способностей карты, срабатывающих при розыгрыше и позже (начало раунда, гибель…), для линии розыгрыша.
        /// Постоянные модификаторы (броня, защита, аура, бонусы удара) уже учтены в оценке линии.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        private static float PlayAbilitiesValue(BattleEngine engine, CardInstance card, int lane)
        {
            float value = 0f;
            AbilityChoice choice = engine.SuggestPlayChoice(card, lane);
            int life = ExpectedLife(engine, card, lane);
            foreach (AbilityState ability in card.Abilities)
            {
                CardAbilitySpec spec = ability.Spec;
                if (!engine.GetAbilityStatus(card, ability.Index).Success)
                {
                    continue;
                }

                switch (spec.Trigger)
                {
                    case AbilityTrigger.OnPlay:
                        value += EffectValue(engine, card, spec, lane, spec.ChoiceKind != AbilityChoiceKind.None ? choice : AbilityChoice.None);
                        break;
                    case AbilityTrigger.RoundStart:
                        value += EffectValue(engine, card, spec, lane, AbilityChoice.None) * Mathf.Min(life, LookaheadRounds);
                        break;
                    case AbilityTrigger.RoundEnd:
                        // Восстановление себя учтено в поединке.
                        if (!(spec.Effect == AbilityEffectType.Heal && spec.Target == AbilityTarget.Self))
                        {
                            value += 0.5f * EffectValue(engine, card, spec, lane, AbilityChoice.None) * Mathf.Min(life + 1, LookaheadRounds);
                        }

                        break;
                    default:
                        value += 0.5f * EffectValue(engine, card, spec, lane, AbilityChoice.None);
                        break;
                }
            }

            return value;
        }

        /// <summary>
        /// Ценность одного срабатывания эффекта (в очках оценки) для карты в линии и выбранной цели.
        /// Знает только типы эффектов и целей, а не конкретные карты.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="spec">Описание параметров карты, способности или материала.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        private static float EffectValue(BattleEngine engine, CardInstance card, CardAbilitySpec spec, int lane, AbilityChoice choice)
        {
            SideState own = engine.GetSide(card.Owner);
            SideState enemy = engine.GetOpponent(card.Owner);
            int amount = spec.Amount;
            switch (spec.Effect)
            {
                case AbilityEffectType.DamageHero:
                    return amount * engine.BossBehaviour.Aggression;
                case AbilityEffectType.DamageCard:
                {
                    float value = 0f;
                    foreach (CardInstance target in EnemyTargets(spec, enemy, lane, choice))
                    {
                        value += target.Health <= amount - engine.GetDamageReduction(target) ? Worth(engine, target) : 0.6f * Mathf.Max(0, amount - engine.GetDamageReduction(target));
                    }

                    return value;
                }

                case AbilityEffectType.Weaken:
                {
                    float value = 0f;
                    foreach (CardInstance target in EnemyTargets(spec, enemy, lane, choice))
                    {
                        value += 1.5f * Mathf.Min(amount, engine.GetAttack(target)) * (engine.CanAttackThisRound(target) ? 1.5f : 1f);
                    }

                    return value;
                }

                case AbilityEffectType.PushAway:
                {
                    float value = 0f;
                    foreach (CardInstance target in EnemyTargets(spec, enemy, lane, choice))
                    {
                        value += BattleEngine.FindFreeNeighbourLane(enemy, target.Lane) >= 0 ? 2f : 1.5f * Mathf.Min(amount, engine.GetAttack(target));
                    }

                    return value;
                }

                case AbilityEffectType.Heal:
                {
                    float value = 0f;
                    foreach (CardInstance target in OwnTargets(spec, own, card, lane, choice))
                    {
                        value += 0.5f * Mathf.Min(amount, target.MaxHealth - target.Health);
                    }

                    return value;
                }

                case AbilityEffectType.Shield:
                {
                    float value = 0f;
                    foreach (CardInstance target in OwnTargets(spec, own, card, lane, choice))
                    {
                        value += engine.IsThreatened(target) ? 0.5f * amount : 0f;
                    }

                    return value;
                }

                case AbilityEffectType.Evade:
                    return 1.5f * amount;
                case AbilityEffectType.GainEnergy:
                    return own.Energy >= engine.Rules.MaxEnergy ? 0f : 0.8f * amount;
                case AbilityEffectType.CostDiscount:
                    return 0.6f * amount;
                case AbilityEffectType.CopySelfToHand:
                case AbilityEffectType.ReturnFromDiscard:
                case AbilityEffectType.CopyFromDiscard:
                    return own.Hand.Count < engine.Rules.MaxHandSize ? 2.5f : 0f;
                case AbilityEffectType.SetLaneTrap:
                    return 0.8f * spec.TrapAmount;
                case AbilityEffectType.MoveToLane:
                    return 0.5f;
                default:
                    return 0f;
            }
        }

        /// <summary>
        /// Применяет самую выгодную готовую способность своей карты на столе, если она того стоит.
        /// </summary>
        /// <returns>True, если способность применена.</returns>
        /// <param name="engine">Движок текущего боя.</param>
        private static bool TryActivateBestAbility(BattleEngine engine)
        {
            CardInstance bestCard = null;
            int bestIndex = -1;
            AbilityChoice bestChoice = AbilityChoice.None;
            float bestValue = 0.5f;
            foreach (CardInstance card in new List<CardInstance>(engine.Boss.BoardCards))
            {
                foreach (AbilityState ability in card.Abilities)
                {
                    if (ability.Spec.Trigger != AbilityTrigger.Activated)
                    {
                        continue;
                    }

                    foreach (AbilityChoice choice in engine.GetActivationOptions(card, ability.Index))
                    {
                        float value = ability.Spec.Effect == AbilityEffectType.MoveToLane && choice.Lane >= 0
                            ? EvaluateLane(engine, card, choice.Lane, true) - EvaluateLane(engine, card, card.Lane, true)
                            : EffectValue(engine, card, ability.Spec, card.Lane, choice);
                        if (value > bestValue)
                        {
                            bestValue = value;
                            bestCard = card;
                            bestIndex = ability.Index;
                            bestChoice = choice;
                        }
                    }
                }
            }

            return bestCard != null && engine.ActivateAbility(bestCard, bestIndex, bestChoice).Success;
        }

        /// <summary>Перечисляет затрагиваемые эффектом карты игрока.</summary>
        /// <param name="spec">Описание параметров карты, способности или материала.</param>
        /// <param name="enemy">Противоположная сторона боя.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        private static IEnumerable<CardInstance> EnemyTargets(CardAbilitySpec spec, SideState enemy, int lane, AbilityChoice choice)
        {
            switch (spec.Target)
            {
                case AbilityTarget.OppositeEnemy:
                    CardInstance opposite = enemy.GetLane(lane);
                    if (opposite != null)
                    {
                        yield return opposite;
                    }

                    break;
                case AbilityTarget.ChosenEnemy:
                    if (choice.Card != null && choice.Card.IsOnBoard && choice.Card.Owner == enemy.Side)
                    {
                        yield return choice.Card;
                    }

                    break;
                case AbilityTarget.AllEnemies:
                    foreach (CardInstance target in enemy.BoardCards)
                    {
                        yield return target;
                    }

                    break;
            }
        }

        /// <summary>Перечисляет затрагиваемые эффектом карты босса.</summary>
        /// <param name="spec">Описание параметров карты, способности или материала.</param>
        /// <param name="own">Активная сторона боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        private static IEnumerable<CardInstance> OwnTargets(CardAbilitySpec spec, SideState own, CardInstance card, int lane, AbilityChoice choice)
        {
            switch (spec.Target)
            {
                case AbilityTarget.Self:
                    yield return card;
                    break;
                case AbilityTarget.AdjacentAllies:
                    foreach (int side in new[] { lane - 1, lane + 1 })
                    {
                        CardInstance ally = own.GetLane(side);
                        if (ally != null && ally != card)
                        {
                            yield return ally;
                        }
                    }

                    break;
                case AbilityTarget.ChosenAlly:
                    if (choice.Card != null && choice.Card.IsOnBoard)
                    {
                        yield return choice.Card;
                    }

                    break;
            }
        }

        // ---------------------------------------------------------------- Расходники и способность босса

        /// <summary>
        /// Применяет расходник (кроме энергии, её тратит розыгрыш), если он приносит заметную пользу.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        private static void TryUseConsumable(BattleEngine engine)
        {
            SideState side = engine.Boss;
            int bestIndex = -1;
            int bestValue = 0;
            CardInstance bestTarget = null;

            for (int i = 0; i < side.Offers.Count; i++)
            {
                int value = EvaluateConsumable(engine, side.Offers[i], out CardInstance target);
                if (value > bestValue && engine.CanUseConsumable(BattleSide.Boss, i, target).Success)
                {
                    bestValue = value;
                    bestIndex = i;
                    bestTarget = target;
                }
            }

            if (bestIndex >= 0)
            {
                engine.UseConsumable(BattleSide.Boss, bestIndex, bestTarget);
            }
        }

        /// <summary>
        /// Оценивает пользу расходника и подбирает цель.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="item">Определение предмета.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        private static int EvaluateConsumable(BattleEngine engine, ConsumableDefinition item, out CardInstance target)
        {
            SideState side = engine.Boss;
            target = null;
            switch (item.Type)
            {
                case ConsumableType.EnergySnack:
                    // Остаток энергии переходит на следующий раунд; расходник иначе сгорит.
                    return side.Energy < engine.Rules.MaxEnergy ? 1 : 0;

                case ConsumableType.Heal:
                    int missing = side.MaxHealth - side.Health;
                    if (missing <= 0)
                    {
                        return 0;
                    }

                    return missing >= item.Amount ? (side.Health * 2 <= side.MaxHealth ? 8 : 4) : 1;

                case ConsumableType.Protect:
                    target = BestShieldTarget(engine, item.Amount, out int saved);
                    return target != null ? 3 + saved : 0;

                case ConsumableType.SmallDamage:
                    CardInstance killable = null;
                    foreach (CardInstance card in engine.Player.BoardCards)
                    {
                        if (card.Health <= item.Amount - engine.GetDamageReduction(card) && (killable == null || Worth(engine, card) > Worth(engine, killable)))
                        {
                            killable = card;
                        }
                    }

                    if (killable != null)
                    {
                        target = killable;
                        return 5 + killable.Definition.Cost;
                    }

                    target = StrongestCard(engine, engine.Player);
                    return target != null && engine.GetAttack(target) > 0 ? 2 : 0;

                case ConsumableType.Cleanse:
                    foreach (CardInstance card in side.BoardCards)
                    {
                        if (card.HasNegativeEffects && (target == null || card.Weakness > target.Weakness))
                        {
                            target = card;
                        }
                    }

                    return target != null ? 3 + target.Weakness : 0;

                default:
                    return 0;
            }
        }

        /// <summary>
        /// Применяет особую способность (щит) к карте, которую он защитит лучше всего, если способность готова.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        private static void TryUseBossAbility(BattleEngine engine)
        {
            if (engine.GetBossAbilityCooldown() > 0)
            {
                return;
            }

            CardInstance target = BestShieldTarget(engine, engine.BossDefinition.AbilityAmount, out _);
            if (target != null)
            {
                engine.UseBossAbility(target);
            }
        }

        /// <summary>
        /// Карта босса под ударом, которой щит принесёт больше всего: спасённая от гибели ценная карта, иначе больше
        /// поглощённого урона. Карты, которых в этом раунде не ударят, щит не получают.
        /// </summary>
        /// <param name="saved">Сколько очков оценки даёт щит этой карте (округлённо).</param>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="shield">Величина защиты щитом.</param>
        private static CardInstance BestShieldTarget(BattleEngine engine, int shield, out int saved)
        {
            CardInstance best = null;
            float bestValue = 0f;
            foreach (CardInstance card in engine.Boss.BoardCards)
            {
                if (!engine.IsThreatened(card) || card.EvadeCharges > 0)
                {
                    continue;
                }

                CardInstance attacker = engine.Player.GetLane(card.Lane);
                int incoming = Mathf.Max(0, engine.GetAttack(attacker) - engine.GetDamageReduction(card));
                int absorbed = Mathf.Min(shield, incoming);
                bool rescued = card.Health <= incoming && card.Health > incoming - absorbed;
                float value = absorbed * 0.5f + (rescued ? Worth(engine, card) : 0f);
                if (absorbed > 0 && value > bestValue)
                {
                    bestValue = value;
                    best = card;
                }
            }

            saved = Mathf.RoundToInt(bestValue);
            return best;
        }

        // ---------------------------------------------------------------- Характеристики

        /// <summary>
        /// Ценность карты в очках оценки: стоимость и боевые характеристики.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        private static float Worth(BattleEngine engine, CardInstance card)
        {
            int attack = card.IsOnBoard ? engine.GetAttack(card) : card.BaseAttack;
            return card.Definition.Cost + 0.5f * (attack + card.Health);
        }

        /// <summary>
        /// Чем позже произойдёт событие, тем меньше оно стоит (игрок успеет ответить).
        /// </summary>
        /// <param name="round">Номер раунда боя.</param>
        private static float Discount(int round)
        {
            return 1f / (1f + 0.25f * round);
        }

        /// <summary>
        /// Сколько раундов карта в линии, вероятно, проживёт (для способностей начала раунда).
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        private static int ExpectedLife(BattleEngine engine, CardInstance card, int lane)
        {
            CardInstance opposite = engine.GetOpponent(card.Owner).GetLane(lane);
            if (opposite == null)
            {
                return LookaheadRounds;
            }

            Duel duel = SimulateDuel(engine, card, ProjectedAttack(engine, card, lane), card.Health, lane, opposite, false, !card.Has(CardAbility.Outflank));
            return duel.OwnDies >= 0 ? duel.OwnDies : LookaheadRounds;
        }

        /// <summary>
        /// Атака карты, если она будет стоять в линии: крайняя линия и аура соседей (саму карту в соседях не считаем).
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        private static int ProjectedAttack(BattleEngine engine, CardInstance card, int lane)
        {
            int attack = card.BaseAttack;
            if (card.Has(CardAbility.EdgeLaneBonus) && (lane == 0 || lane == engine.Rules.LaneCount - 1))
            {
                attack += card.AbilityValue;
            }

            attack += NeighbourSum(engine.GetSide(card.Owner), card, lane, CardAbility.AllyAttackAura);
            return Mathf.Max(0, attack);
        }

        /// <summary>
        /// Снижение урона по карте, если она будет стоять в линии: броня и защита соседей (щит текущего раунда не учитывается).
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        private static int ProjectedReduction(BattleEngine engine, CardInstance card, int lane)
        {
            int reduction = card.Has(CardAbility.Armor) ? card.AbilityValue : 0;
            return reduction + NeighbourSum(engine.GetSide(card.Owner), card, lane, CardAbility.GuardNeighbors);
        }

        /// <summary>Суммирует значение указанной способности у соседних карт.</summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="ability">Способность карты.</param>
        private static int NeighbourSum(SideState side, CardInstance card, int lane, CardAbility ability)
        {
            int sum = 0;
            foreach (int neighbour in new[] { lane - 1, lane + 1 })
            {
                CardInstance ally = side.GetLane(neighbour);
                if (ally != null && ally != card && ally.Has(ability))
                {
                    sum += ally.AbilityValue;
                }
            }

            return sum;
        }

        /// <summary>
        /// Сколько здоровья карта сама восстанавливает в конце раунда (способности «конец раунда: лечит себя»).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        private static int SelfHealPerRound(CardInstance card)
        {
            int heal = 0;
            foreach (AbilityState ability in card.Abilities)
            {
                CardAbilitySpec spec = ability.Spec;
                if (spec.Trigger == AbilityTrigger.RoundEnd && spec.Effect == AbilityEffectType.Heal && spec.Target == AbilityTarget.Self)
                {
                    heal += spec.Amount;
                }
            }

            return heal;
        }

        /// <summary>
        /// Карта стороны с наибольшей атакой.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="side">Сторона боя.</param>
        private static CardInstance StrongestCard(BattleEngine engine, SideState side)
        {
            CardInstance best = null;
            foreach (CardInstance card in side.BoardCards)
            {
                if (best == null || engine.GetAttack(card) > engine.GetAttack(best))
                {
                    best = card;
                }
            }

            return best;
        }
    }
}
