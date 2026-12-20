using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Правила и последовательность боя. Единственное место, где меняется состояние сторон:
    /// энергия, раздача, рука, линии, урон, лечение, гибель карт и завершение боя.
    /// Раздача автоматическая: перед первым ходом — стартовая рука, затем в начале каждого хода (включая первый)
    /// <see cref="BattleRules.CardsDrawnPerTurn"/> карт из колоды; погибшие карты уходят в сброс. Колода циклическая:
    /// если в начале раунда колода стороны пуста, её сброс перемешивается и становится колодой (у каждой стороны отдельно).
    /// Переходы карт между зонами выполняет <see cref="SideState"/>, движок решает, когда они происходят, и записывает события.
    /// Каждое действие сначала проверяется (Can…), а при отказе возвращает понятную причину.
    /// Способности карт, срабатывающие по событиям боя и активируемые игроком, выполняет <see cref="AbilitySystem"/>:
    /// движок сообщает ей о розыгрыше, начале и конце раунда, атаке, уроне и гибели, а эффекты меняют бой через
    /// внутренние операции движка (урон, лечение, перемещение, копии, ловушки).
    /// Босс сражается фазами (<see cref="BossPhases"/>): когда здоровье текущей фазы исчерпано, после завершения действия
    /// (розыгрыша, предмета, всей группы одновременных ударов) начинается следующая фаза — ровно одна за раз, без переноса
    /// излишка урона и без изменения поля, рук, колод, сброса и энергии. Победа — только после исчерпания последней фазы.
    /// Ограничения розыгрыша одинаковы для обеих сторон (энергия, свободная линия, лимит за раунд); боссу текущая фаза
    /// может дополнительно ограничить число розыгрышей за раунд и карт на поле (<see cref="BossBehaviour"/>,
    /// <see cref="GetPlayLimit"/>, <see cref="GetBoardLimit"/>). Ход босса выбирает <see cref="BossAI"/> только через
    /// публичные действия движка, поэтому ни ИИ, ни способности не обходят эти ограничения.
    /// Механики фаз (<see cref="BossPhaseRule"/>) узнают о начале каждого раунда — до хода игрока, когда никакое действие
    /// и никакой бой не идут. Только в этот момент правило может начать QTE (<see cref="StartQte"/>): бой переходит
    /// в <see cref="BattlePhase.BossSpecial"/>, действия игрока недоступны, а интерфейс передаёт нажатия
    /// (<see cref="PressQteKey"/>) и прошедшее игровое время (<see cref="TickQte"/>). Итог фиксируется один раз,
    /// последствия применяются по обычным правилам боя, затем начинается ход игрока. Одновременно идёт не больше одного QTE;
    /// конец боя или смена фазы босса отменяют незавершённое QTE без последствий.
    /// Все изменения записываются в журнал событий, который интерфейс забирает через <see cref="DrainEvents"/>.
    /// Не зависит от сцены и интерфейса, поэтому проверяется автоматическими тестами.
    /// </summary>
    public sealed class BattleEngine
    {
        private const int MaxDeathCascade = 16;

        private readonly BattleConfig config;
        private readonly System.Random random;
        private readonly List<BattleEvent> pendingEvents = new List<BattleEvent>();
        private readonly AbilitySystem abilities;
        private int nextCardId = 1;
        private bool roundStartWindow;

        /// <summary>
        /// Создаёт бой по настройке.
        /// </summary>
        /// <param name="config">Правила, колоды, босс и расходники.</param>
        /// <param name="playerActiveItem">Активный предмет игрока (может быть null).</param>
        /// <param name="seed">Зерно случайности (колоды и предложения расходников).</param>
        /// <param name="playerDeck">Колода игрока для этого боя (личная колода после проверки);
        /// null — колода по умолчанию из <see cref="BattleConfig.PlayerDeck"/>.</param>
        /// <param name="boss">Противник этого боя (выбранный в меню); null — босс по умолчанию из <see cref="BattleConfig.Boss"/>.</param>
        public BattleEngine(BattleConfig config, ActiveItemDefinition playerActiveItem, int seed, BattleDeck playerDeck = null, BossDefinition boss = null)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (boss == null && config.Boss == null)
            {
                throw new ArgumentException("Battle config has no boss.", nameof(config));
            }

            this.config = config;
            random = new System.Random(seed);
            Rules = config.Rules;
            BossDefinition = boss != null ? boss : config.Boss;

            IReadOnlyList<BossPhaseDefinition> phases = BossDefinition.Phases;
            Player = new SideState(BattleSide.Player, Rules.PlayerHealth, Rules.LaneCount, playerDeck ?? BattleDeck.FromDefinition(config.PlayerDeck),
                                   definition => new CardInstance(nextCardId++, definition, BattleSide.Player));
            Boss = new SideState(BattleSide.Boss, phases[0].MaxHealth, Rules.LaneCount, BattleDeck.FromDefinition(BossDefinition.Deck),
                                 definition => new CardInstance(nextCardId++, definition, BattleSide.Boss));
            BossPhases = new BossPhaseTracker(phases, Boss);
            Player.ActiveItem = playerActiveItem;
            abilities = new AbilitySystem(this);
        }

        /// <summary>Числовые правила.</summary>
        public BattleRules Rules { get; }

        /// <summary>Данные босса.</summary>
        public BossDefinition BossDefinition { get; }

        /// <summary>Сторона игрока.</summary>
        public SideState Player { get; }

        /// <summary>Сторона босса.</summary>
        public SideState Boss { get; }

        /// <summary>Фазы босса: текущая фаза и здоровье сегментов.</summary>
        public BossPhaseTracker BossPhases { get; }

        /// <summary>Номер текущего раунда (с 1).</summary>
        public int Round { get; private set; }

        /// <summary>Текущая фаза.</summary>
        public BattlePhase Phase { get; private set; }

        /// <summary>Итог боя.</summary>
        public BattleOutcome Outcome { get; private set; }

        /// <summary>Раунд, с которого способность босса снова доступна.</summary>
        public int BossAbilityReadyRound { get; private set; }

        /// <summary>Завершён ли бой.</summary>
        public bool IsFinished => Outcome != BattleOutcome.None;

        /// <summary>Способности карт.</summary>
        internal AbilitySystem Abilities => abilities;

        /// <summary>Кто выбирает действия босса в его ход (по умолчанию <see cref="BossAI.TakeTurn"/>; тесты подменяют,
        /// чтобы проверить ограничения движка независимо от решений ИИ).</summary>
        internal Action<BattleEngine> BossTurn { get; set; } = BossAI.TakeTurn;

        /// <summary>Поведение босса в текущей фазе: ограничения розыгрыша и веса решений ИИ.</summary>
        public BossBehaviour BossBehaviour => BossPhases.Current.Behaviour;

        /// <summary>Идущее QTE (null — нет). Пока оно идёт, бой в фазе <see cref="BattlePhase.BossSpecial"/>.</summary>
        public QteSession ActiveQte { get; private set; }

        /// <summary>Счётчик особых атак босса в этом бою (общий для всех фаз).</summary>
        public BossEventClock SpecialEvents { get; } = new BossEventClock();

        /// <summary>
        /// Возвращает состояние стороны.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        public SideState GetSide(BattleSide side)
        {
            return side == BattleSide.Player ? Player : Boss;
        }

        /// <summary>
        /// Возвращает состояние противника стороны.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        public SideState GetOpponent(BattleSide side)
        {
            return side == BattleSide.Player ? Boss : Player;
        }

        /// <summary>
        /// Забирает накопленные события в порядке возникновения.
        /// </summary>
        /// <returns>Список событий с момента предыдущего вызова.</returns>
        public List<BattleEvent> DrainEvents()
        {
            var drained = new List<BattleEvent>(pendingEvents);
            pendingEvents.Clear();
            return drained;
        }

        /// <summary>
        /// Раздаёт стартовые руки и начинает первый раунд (с добором первого хода). Повторный вызов ничего не делает.
        /// </summary>
        public void StartBattle()
        {
            if (Phase != BattlePhase.NotStarted)
            {
                return;
            }

            Player.Energy = Mathf.Min(Rules.StartingEnergy, Rules.MaxEnergy);
            Boss.Energy = Mathf.Min(Rules.StartingEnergy, Rules.MaxEnergy);
            DrawCards(Player, Rules.PlayerStartingHand, false);
            DrawCards(Boss, Rules.BossStartingHand, false);
            NotifyPhaseRules(true);
            BeginRound(1);
        }

        // ---------------------------------------------------------------- Queries

        /// <summary>
        /// Атака карты с учётом ослаблений, позиции и поддержки соседей.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public int GetAttack(CardInstance card)
        {
            int attack = card.BaseAttack;
            if (card.IsOnBoard)
            {
                if (card.Has(CardAbility.EdgeLaneBonus) && (card.Lane == 0 || card.Lane == Rules.LaneCount - 1))
                {
                    attack += card.AbilityValue;
                }

                SideState side = GetSide(card.Owner);
                attack += NeighbourAbilitySum(side, card.Lane, CardAbility.AllyAttackAura);
            }

            return Mathf.Max(0, attack);
        }

        /// <summary>
        /// На сколько снижается каждый удар по карте (щит, броня, защита соседей).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public int GetDamageReduction(CardInstance card)
        {
            int reduction = card.Shield;
            if (card.Has(CardAbility.Armor))
            {
                reduction += card.AbilityValue;
            }

            if (card.IsOnBoard)
            {
                reduction += NeighbourAbilitySum(GetSide(card.Owner), card.Lane, CardAbility.GuardNeighbors);
            }

            return reduction;
        }

        /// <summary>
        /// Может ли карта атаковать в боевой фазе текущего раунда: стоит на поле с прошлых раундов и имеет атаку.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public bool CanAttackThisRound(CardInstance card)
        {
            return card != null && card.IsOnBoard && card.PlacedRound < Round && GetAttack(card) > 0;
        }

        /// <summary>
        /// Стоит ли напротив карты враг, который ударит её в этом раунде.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public bool IsThreatened(CardInstance card)
        {
            if (card == null || !card.IsOnBoard)
            {
                return false;
            }

            CardInstance opposite = GetOpponent(card.Owner).GetLane(card.Lane);
            return opposite != null && CanAttackThisRound(opposite) && !opposite.Has(CardAbility.Outflank);
        }

        /// <summary>
        /// Сколько карт сторона может разыграть за раунд: общий лимит правил, а для босса — не больше лимита текущей фазы.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        public int GetPlayLimit(BattleSide side)
        {
            int limit = Rules.MaxPlaysPerRound;
            int phaseLimit = side == BattleSide.Boss ? BossBehaviour.MaxPlaysPerRound : 0;
            return phaseLimit > 0 ? Mathf.Min(limit, phaseLimit) : limit;
        }

        /// <summary>
        /// Сколько карт сторона может держать на поле одновременно: все линии, а для босса — не больше лимита текущей фазы.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        public int GetBoardLimit(BattleSide side)
        {
            int limit = GetSide(side).LaneCount;
            int phaseLimit = side == BattleSide.Boss ? BossBehaviour.MaxCardsOnBoard : 0;
            return phaseLimit > 0 ? Mathf.Min(limit, phaseLimit) : limit;
        }

        /// <summary>
        /// Стоимость розыгрыша карты с учётом скидки.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public int GetPlayCost(CardInstance card)
        {
            return Mathf.Max(0, card.Definition.Cost - GetSide(card.Owner).CostDiscount);
        }

        /// <summary>
        /// Сколько раундов осталось до готовности активного предмета (0 — готов).
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        public int GetActiveItemCooldown(BattleSide side)
        {
            return Mathf.Max(0, GetSide(side).ActiveItemReadyRound - Round);
        }

        /// <summary>
        /// Сколько раундов осталось до готовности способности босса (0 — готова).
        /// </summary>
        public int GetBossAbilityCooldown()
        {
            return Mathf.Max(0, BossAbilityReadyRound - Round);
        }

        /// <summary>
        /// Нужна ли карте цель при розыгрыше (способности розыгрыша нужен выбор, и выбрать есть из чего).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public bool RequiresPlayTarget(CardInstance card)
        {
            return GetPlayChoiceKind(card, -1) != AbilityChoiceKind.None;
        }

        /// <summary>
        /// Подходит ли карта-цель для способности, срабатывающей при розыгрыше.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        public bool IsValidPlayTarget(CardInstance card, CardInstance target)
        {
            return card != null && abilities.CheckPlayChoice(card, card.Lane, AbilityChoice.ForCard(target)).Success;
        }

        /// <summary>
        /// Что игроку нужно выбрать для способности розыгрыша, если положить карту в линию.
        /// </summary>
        /// <param name="card">Карта из руки.</param>
        /// <param name="lane">Линия розыгрыша (-1 — не важно).</param>
        /// <returns><see cref="AbilityChoiceKind.None"/> — выбор не нужен или выбирать не из чего (способность не сработает).</returns>
        public AbilityChoiceKind GetPlayChoiceKind(CardInstance card, int lane)
        {
            return card != null ? abilities.PlayChoiceKind(card, lane, out _) : AbilityChoiceKind.None;
        }

        /// <summary>
        /// Проверяет выбор игрока для способности розыгрыша.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        public ActionResult CheckPlayChoice(CardInstance card, int lane, AbilityChoice choice)
        {
            return card != null ? abilities.CheckPlayChoice(card, lane, choice) : ActionResult.Fail("Карта не выбрана");
        }

        /// <summary>
        /// Выбор для способности розыгрыша без участия игрока (ход босса): тот же подбор цели, что и у способностей без выбора.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        public AbilityChoice SuggestPlayChoice(CardInstance card, int lane)
        {
            return card != null ? abilities.SuggestPlayChoice(card, lane) : AbilityChoice.None;
        }

        // ---------------------------------------------------------------- Play

        /// <summary>
        /// Проверяет, можно ли разыграть карту хоть куда-нибудь (без выбора линии).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public ActionResult CanPlay(CardInstance card)
        {
            if (card == null)
            {
                return ActionResult.Fail("Карта не выбрана");
            }

            ActionResult acting = CheckActing(card.Owner);
            if (!acting.Success)
            {
                return acting;
            }

            SideState state = GetSide(card.Owner);
            if (!state.MutableHand.Contains(card))
            {
                return ActionResult.Fail("Этой карты нет в руке");
            }

            int playLimit = GetPlayLimit(card.Owner);
            if (state.PlaysThisRound >= playLimit)
            {
                return ActionResult.Fail($"Лимит розыгрышей исчерпан ({playLimit} за раунд)");
            }

            int cost = GetPlayCost(card);
            if (state.Energy < cost)
            {
                return ActionResult.Fail($"Не хватает энергии: нужно {cost}, есть {state.Energy}");
            }

            if (state.FreeLaneCount == 0)
            {
                return ActionResult.Fail("Все ваши линии заняты");
            }

            int boardLimit = GetBoardLimit(card.Owner);
            if (state.LaneCount - state.FreeLaneCount >= boardLimit)
            {
                return ActionResult.Fail($"На поле уже максимум карт ({boardLimit})");
            }

            return ActionResult.Ok;
        }

        /// <summary>
        /// Проверяет, можно ли разыграть карту в указанную линию.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        public ActionResult CanPlayAt(CardInstance card, int lane)
        {
            ActionResult check = CanPlay(card);
            if (!check.Success)
            {
                return check;
            }

            SideState state = GetSide(card.Owner);
            if (lane < 0 || lane >= state.LaneCount)
            {
                return ActionResult.Fail("Нет такой линии");
            }

            if (state.GetLane(lane) != null)
            {
                return ActionResult.Fail($"Линия {lane + 1} уже занята вашей картой");
            }

            return ActionResult.Ok;
        }

        /// <summary>
        /// Разыгрывает карту: списывает энергию, ставит карту в линию и применяет эффект розыгрыша.
        /// </summary>
        /// <param name="card">Карта из руки.</param>
        /// <param name="lane">Свободная линия своей стороны.</param>
        /// <param name="target">Цель способности розыгрыша, если она нужна.</param>
        public ActionResult PlayCard(CardInstance card, int lane, CardInstance target = null)
        {
            return PlayCard(card, lane, target != null ? AbilityChoice.ForCard(target) : AbilityChoice.None);
        }

        /// <summary>
        /// Разыгрывает карту: списывает энергию, ставит карту в линию, срабатывает ловушка противника на этой линии,
        /// затем способности розыгрыша (если карта пережила ловушку).
        /// </summary>
        /// <param name="card">Карта из руки.</param>
        /// <param name="lane">Свободная линия своей стороны.</param>
        /// <param name="choice">Выбор для способности розыгрыша: карта, линия или карта сброса.</param>
        public ActionResult PlayCard(CardInstance card, int lane, AbilityChoice choice)
        {
            ActionResult check = CanPlayAt(card, lane);
            if (!check.Success)
            {
                return check;
            }

            if (GetPlayChoiceKind(card, lane) != AbilityChoiceKind.None)
            {
                ActionResult choiceCheck = abilities.CheckPlayChoice(card, lane, choice);
                if (!choiceCheck.Success)
                {
                    return choiceCheck;
                }
            }

            SideState state = GetSide(card.Owner);
            int cost = GetPlayCost(card);
            if (cost > 0)
            {
                ChangeEnergy(state, -cost, card, "Розыгрыш карты");
            }

            state.CostDiscount = 0;
            state.PlaceFromHand(card, lane, Round);
            state.PlaysThisRound++;
            Emit(BattleEventType.CardPlayed, card.Owner, card, null, lane, -1, cost, 0,
                 $"{card.Definition.DisplayName} выходит на линию {lane + 1}");

            SpringTrap(card);
            if (card.IsOnBoard && card.Health > 0)
            {
                abilities.Trigger(card, AbilityTrigger.OnPlay, choice);
            }

            RemoveDeadCards();
            CheckBattleEnd();
            return ActionResult.Ok;
        }

        // ---------------------------------------------------------------- Move

        /// <summary>
        /// Проверяет, может ли карта своей активируемой способностью перемещения перейти в линию.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        public ActionResult CanMove(CardInstance card, int lane)
        {
            if (card == null)
            {
                return ActionResult.Fail("Карта не выбрана");
            }

            int index = FindMoveAbility(card);
            if (index < 0)
            {
                ActionResult acting = CheckActing(card.Owner);
                return acting.Success ? ActionResult.Fail("Эта карта не умеет перемещаться") : acting;
            }

            return CanActivateAbility(card, index, AbilityChoice.ForLane(lane));
        }

        /// <summary>
        /// Перемещает карту в соседнюю пустую линию её способностью (например, раз в раунд). Атаки перемещение не даёт.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        public ActionResult MoveCard(CardInstance card, int lane)
        {
            ActionResult check = CanMove(card, lane);
            return check.Success ? ActivateAbility(card, FindMoveAbility(card), AbilityChoice.ForLane(lane)) : check;
        }

        // ---------------------------------------------------------------- Activated abilities

        /// <summary>
        /// Что нужно выбрать для способности карты.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="abilityIndex">Индекс способности в списке способностей карты.</param>
        public AbilityChoiceKind GetAbilityChoiceKind(CardInstance card, int abilityIndex)
        {
            return card != null && abilityIndex >= 0 && abilityIndex < card.Abilities.Count ? card.Abilities[abilityIndex].Spec.ChoiceKind : AbilityChoiceKind.None;
        }

        /// <summary>
        /// Проверяет, можно ли сейчас активировать способность (без выбора цели: есть ли из чего выбрать).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="abilityIndex">Индекс способности в списке способностей карты.</param>
        public ActionResult CanActivateAbility(CardInstance card, int abilityIndex)
        {
            return CheckActivation(card, abilityIndex, null);
        }

        /// <summary>
        /// Проверяет активацию способности с выбранной целью.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="abilityIndex">Индекс способности в списке способностей карты.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        public ActionResult CanActivateAbility(CardInstance card, int abilityIndex, AbilityChoice choice)
        {
            return CheckActivation(card, abilityIndex, choice);
        }

        /// <summary>
        /// Активирует способность своей карты на столе в свой ход.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="abilityIndex">Индекс способности в списке способностей карты.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        public ActionResult ActivateAbility(CardInstance card, int abilityIndex, AbilityChoice choice)
        {
            ActionResult check = CheckActivation(card, abilityIndex, choice);
            if (!check.Success)
            {
                return check;
            }

            if (!abilities.Activate(card, abilityIndex, choice))
            {
                return ActionResult.Fail("Способность сейчас не срабатывает");
            }

            RemoveDeadCards();
            CheckBattleEnd();
            return ActionResult.Ok;
        }

        /// <summary>
        /// Допустимые сейчас варианты выбора для активации способности (для хода босса; способность без выбора — один
        /// вариант <see cref="AbilityChoice.None"/>). Пусто — активировать нельзя.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="abilityIndex">Индекс способности в списке способностей карты.</param>
        internal List<AbilityChoice> GetActivationOptions(CardInstance card, int abilityIndex)
        {
            ActionResult acting = card != null ? CheckActing(card.Owner) : ActionResult.Fail("Карта не выбрана");
            return acting.Success ? abilities.ActivationOptions(card, abilityIndex) : new List<AbilityChoice>();
        }

        /// <summary>
        /// Готова ли способность карты по своим ограничениям (заряды, раз в раунд, перезарядка, поколение копии) —
        /// для описаний в интерфейсе; очерёдность хода и цели не проверяет.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="abilityIndex">Индекс способности в списке способностей карты.</param>
        public ActionResult GetAbilityStatus(CardInstance card, int abilityIndex)
        {
            if (card == null || abilityIndex < 0 || abilityIndex >= card.Abilities.Count)
            {
                return ActionResult.Fail("У карты нет такой способности");
            }

            return abilities.Availability(card, card.Abilities[abilityIndex]);
        }

        /// <summary>Проверяет возможность активации способности и допустимость выбранной цели.</summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="abilityIndex">Индекс способности в списке способностей карты.</param>
        /// <param name="choice">Выбранная цель или вариант способности.</param>
        private ActionResult CheckActivation(CardInstance card, int abilityIndex, AbilityChoice? choice)
        {
            if (card == null)
            {
                return ActionResult.Fail("Карта не выбрана");
            }

            ActionResult acting = CheckActing(card.Owner);
            return acting.Success ? abilities.CanActivate(card, abilityIndex, choice) : acting;
        }

        /// <summary>Ищет активируемую способность перемещения на карте.</summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        private static int FindMoveAbility(CardInstance card)
        {
            foreach (AbilityState ability in card.Abilities)
            {
                if (ability.Spec.Trigger == AbilityTrigger.Activated && ability.Spec.Effect == AbilityEffectType.MoveToLane
                    && ability.Spec.Target == AbilityTarget.ChosenAdjacentLane)
                {
                    return ability.Index;
                }
            }

            return -1;
        }

        // ---------------------------------------------------------------- Consumables

        /// <summary>
        /// Проверяет применение расходника из предложения раунда.
        /// </summary>
        /// <param name="side">Сторона.</param>
        /// <param name="offerIndex">Индекс варианта в предложении.</param>
        /// <param name="target">Цель, если предмет её требует.</param>
        public ActionResult CanUseConsumable(BattleSide side, int offerIndex, CardInstance target)
        {
            ActionResult acting = CheckActing(side);
            if (!acting.Success)
            {
                return acting;
            }

            SideState state = GetSide(side);
            if (state.ConsumableUsedThisRound)
            {
                return ActionResult.Fail("Расходник в этом раунде уже использован");
            }

            if (offerIndex < 0 || offerIndex >= state.Offers.Count)
            {
                return ActionResult.Fail("Этого предмета нет в предложении раунда");
            }

            ConsumableDefinition item = state.Offers[offerIndex];
            ActionResult targetCheck = CheckTarget(side, item.TargetKind, target);
            if (!targetCheck.Success)
            {
                return targetCheck;
            }

            switch (item.Type)
            {
                case ConsumableType.EnergySnack when state.Energy >= Rules.MaxEnergy:
                    return ActionResult.Fail("Энергия уже на максимуме");
                case ConsumableType.Heal when state.Health >= state.MaxHealth:
                    return ActionResult.Fail("Здоровье уже полное");
                case ConsumableType.Cleanse when !target.HasNegativeEffects:
                    return ActionResult.Fail("У этой карты нет отрицательных эффектов");
                default:
                    return ActionResult.Ok;
            }
        }

        /// <summary>
        /// Применяет расходник. Остальные варианты этого раунда исчезают.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="offerIndex">Индекс предложения расходуемого предмета.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        public ActionResult UseConsumable(BattleSide side, int offerIndex, CardInstance target)
        {
            ActionResult check = CanUseConsumable(side, offerIndex, target);
            if (!check.Success)
            {
                return check;
            }

            SideState state = GetSide(side);
            ConsumableDefinition item = state.Offers[offerIndex];
            state.ConsumableUsedThisRound = true;
            state.MutableOffers.Clear();
            Emit(BattleEventType.ConsumableUsed, side, target, null, target != null ? target.Lane : -1, -1, item.Amount, 0, item.DisplayName);

            switch (item.Type)
            {
                case ConsumableType.EnergySnack:
                    ChangeEnergy(state, item.Amount, null, item.DisplayName);
                    break;
                case ConsumableType.Heal:
                    HealHero(state, item.Amount);
                    break;
                case ConsumableType.Protect:
                    ApplyShield(target, item.Amount);
                    break;
                case ConsumableType.SmallDamage:
                    DealDamageToCard(target, item.Amount, null);
                    RemoveDeadCards();
                    break;
                case ConsumableType.Cleanse:
                    target.Weakness = 0;
                    Emit(BattleEventType.Cleansed, target.Owner, target, null, target.Lane, -1, 0, GetAttack(target),
                         $"{target.Definition.DisplayName}: ослабления сняты");
                    break;
            }

            CheckBattleEnd();
            return ActionResult.Ok;
        }

        // ---------------------------------------------------------------- Active item

        /// <summary>
        /// Проверяет применение активного предмета стороны.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        public ActionResult CanUseActiveItem(BattleSide side, CardInstance target)
        {
            ActionResult acting = CheckActing(side);
            if (!acting.Success)
            {
                return acting;
            }

            SideState state = GetSide(side);
            if (state.ActiveItem == null)
            {
                return ActionResult.Fail("Нет активного предмета");
            }

            int cooldown = GetActiveItemCooldown(side);
            if (cooldown > 0)
            {
                return ActionResult.Fail($"{state.ActiveItem.DisplayName} перезаряжается: ещё {cooldown} р.");
            }

            return CheckTarget(side, state.ActiveItem.TargetKind, target);
        }

        /// <summary>
        /// Применяет активный предмет и запускает его перезарядку.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        public ActionResult UseActiveItem(BattleSide side, CardInstance target)
        {
            ActionResult check = CanUseActiveItem(side, target);
            if (!check.Success)
            {
                return check;
            }

            SideState state = GetSide(side);
            ActiveItemDefinition item = state.ActiveItem;
            state.ActiveItemReadyRound = Round + item.CooldownRounds + 1;
            Emit(BattleEventType.ActiveItemUsed, side, target, null, target.Lane, -1, item.Amount, 0, item.DisplayName);

            switch (item.Type)
            {
                case ActiveItemType.Whetstone:
                    target.AttackBonus += item.Amount;
                    Emit(BattleEventType.AttackChanged, target.Owner, target, null, target.Lane, -1, item.Amount, GetAttack(target),
                         $"{target.Definition.DisplayName}: +{item.Amount} атаки");
                    break;
                case ActiveItemType.SaloonCover:
                    ApplyShield(target, item.Amount);
                    if (item.SecondaryAmount > 0)
                    {
                        HealCard(target, item.SecondaryAmount);
                    }

                    break;
            }

            return ActionResult.Ok;
        }

        /// <summary>
        /// Проверяет, можно ли сменить активный предмет: только в первом раунде, пока предмет не применялся.
        /// </summary>
        public ActionResult CanChangeActiveItem()
        {
            ActionResult acting = CheckActing(BattleSide.Player);
            if (!acting.Success)
            {
                return acting;
            }

            if (Round != 1 || Player.ActiveItemReadyRound != 0)
            {
                return ActionResult.Fail("Предмет можно сменить только в первом раунде до его применения");
            }

            return ActionResult.Ok;
        }

        /// <summary>
        /// Меняет активный предмет игрока перед его первым применением.
        /// </summary>
        /// <param name="item">Определение предмета.</param>
        public ActionResult ChangeActiveItem(ActiveItemDefinition item)
        {
            ActionResult check = CanChangeActiveItem();
            if (!check.Success)
            {
                return check;
            }

            Player.ActiveItem = item;
            return ActionResult.Ok;
        }

        // ---------------------------------------------------------------- Boss ability

        /// <summary>
        /// Проверяет применение особой способности босса.
        /// </summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        public ActionResult CanUseBossAbility(CardInstance target)
        {
            ActionResult acting = CheckActing(BattleSide.Boss);
            if (!acting.Success)
            {
                return acting;
            }

            int cooldown = GetBossAbilityCooldown();
            if (cooldown > 0)
            {
                return ActionResult.Fail($"Способность босса перезаряжается: ещё {cooldown} р.");
            }

            return CheckTarget(BattleSide.Boss, TargetKind.OwnCard, target);
        }

        /// <summary>
        /// Применяет особую способность босса к его карте.
        /// </summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        public ActionResult UseBossAbility(CardInstance target)
        {
            ActionResult check = CanUseBossAbility(target);
            if (!check.Success)
            {
                return check;
            }

            BossAbilityReadyRound = Round + BossDefinition.AbilityCooldown + 1;
            Emit(BattleEventType.BossAbility, BattleSide.Boss, target, null, target.Lane, -1, BossDefinition.AbilityAmount, 0,
                 $"{BossDefinition.AbilityName}: {target.Definition.DisplayName} под защитой");
            ApplyShield(target, BossDefinition.AbilityAmount);
            return ActionResult.Ok;
        }

        // ---------------------------------------------------------------- QTE

        /// <summary>
        /// Начинает QTE. Допускается только в начале раунда (из <see cref="BossPhaseRule.OnRoundStarted"/>), пока бой
        /// не окончен и другое QTE не идёт. Энергию и карты не трогает.
        /// </summary>
        /// <param name="challenge">Задание.</param>
        /// <param name="source">Правило фазы, которое начинает QTE (ему сообщат итог).</param>
        public ActionResult StartQte(QteChallenge challenge, BossPhaseRule source)
        {
            if (challenge == null)
            {
                return ActionResult.Fail("Нет задания QTE");
            }

            if (IsFinished)
            {
                return ActionResult.Fail("Бой окончен");
            }

            if (ActiveQte != null)
            {
                return ActionResult.Fail("Уже идёт другое QTE");
            }

            if (!roundStartWindow || Phase != BattlePhase.PlayerTurn)
            {
                return ActionResult.Fail("QTE начинается только в начале раунда, до хода игрока");
            }

            IReadOnlyList<QteKey> keys = challenge.Keys;
            QteKey key = keys[random.Next(keys.Count)];
            ActiveQte = new QteSession(challenge, key, source, BossPhases.CurrentIndex, Round);
            Phase = BattlePhase.BossSpecial;
            Emit(BattleEventType.QteStarted, BattleSide.Boss, null, null, -1, -1, (int)key, BossPhases.CurrentIndex, challenge.Title);
            return ActionResult.Ok;
        }

        /// <summary>
        /// Нажатие клавиши во время QTE: нужная — успех, другая — провал, если задание так настроено, иначе не считается.
        /// </summary>
        /// <returns>Успех — нажатие решило исход; отказ — QTE нет или клавиша не считается.</returns>
        /// <param name="key">Клавиша или ключ идентификации записи.</param>
        public ActionResult PressQteKey(QteKey key)
        {
            QteSession session = ActiveQte;
            if (session == null || !session.IsActive)
            {
                return ActionResult.Fail("Сейчас нет QTE");
            }

            if (session.IsPaused)
            {
                return ActionResult.Fail("QTE на паузе");
            }

            if (key == session.Key)
            {
                FinishQte(QteState.Succeeded);
                return ActionResult.Ok;
            }

            if (session.Challenge.WrongKeyFails)
            {
                FinishQte(QteState.Failed);
                return ActionResult.Ok;
            }

            return ActionResult.Fail("Не та клавиша");
        }

        /// <summary>
        /// Отсчитывает время QTE (игровое время; на паузе не вызывается или стоит <see cref="SetQtePaused"/>).
        /// Время вышло — провал.
        /// </summary>
        /// <param name="seconds">Длительность в секундах.</param>
        public void TickQte(float seconds)
        {
            if (ActiveQte != null && ActiveQte.Tick(seconds))
            {
                FinishQte(QteState.Failed);
            }
        }

        /// <summary>
        /// Ставит таймер QTE на паузу или снимает с неё. Нажатия на паузе не считаются.
        /// </summary>
        /// <param name="paused">Признак текущей паузы.</param>
        public void SetQtePaused(bool paused)
        {
            if (ActiveQte != null)
            {
                ActiveQte.IsPaused = paused;
            }
        }

        /// <summary>
        /// Случайное число раундов в пределах (включительно) — для расписаний механик фаз.
        /// </summary>
        /// <param name="min">Нижняя граница диапазона.</param>
        /// <param name="max">Верхняя граница диапазона.</param>
        internal int RollInterval(int min, int max)
        {
            return max > min ? random.Next(min, max + 1) : min;
        }

        /// <summary>
        /// Фиксирует итог QTE (ровно один раз), применяет последствия задания, сообщает правилу и начинает ход игрока,
        /// если бой не окончен.
        /// </summary>
        /// <param name="result">Накапливаемый или возвращаемый результат операции.</param>
        private void FinishQte(QteState result)
        {
            QteSession session = ActiveQte;
            if (session == null || !session.Finish(result))
            {
                return;
            }

            ActiveQte = null;
            bool success = result == QteState.Succeeded;
            QteChallenge challenge = session.Challenge;
            Emit(BattleEventType.QteResolved, BattleSide.Player, null, null, -1, -1, (int)result, session.PhaseIndex,
                 success ? challenge.SuccessText : challenge.FailureText);
            foreach (QteOutcome outcome in success ? challenge.OnSuccess : challenge.OnFailure)
            {
                ApplyQteOutcome(outcome);
            }

            if (session.Source != null)
            {
                session.Source.OnQteFinished(new BossPhaseContext(this, BossPhases.CurrentIndex, BossPhases.Current), session);
            }

            RemoveDeadCards();
            if (!CheckBattleEnd())
            {
                ResumePlayerTurn();
            }
        }

        /// <summary>
        /// Отменяет незавершённое QTE без последствий (бой окончен или фаза босса сменилась).
        /// </summary>
        /// <param name="reason">Причина ограничения или отказа.</param>
        private void CancelQte(string reason)
        {
            QteSession session = ActiveQte;
            if (session == null || !session.Finish(QteState.Cancelled))
            {
                return;
            }

            ActiveQte = null;
            Emit(BattleEventType.QteResolved, BattleSide.Player, null, null, -1, -1, (int)QteState.Cancelled, session.PhaseIndex, reason);
            if (!IsFinished)
            {
                ResumePlayerTurn();
            }
        }

        /// <summary>Возвращает управление игроку после особого события босса.</summary>
        private void ResumePlayerTurn()
        {
            if (Phase == BattlePhase.BossSpecial)
            {
                SetPhase(BattlePhase.PlayerTurn, "Ваш ход");
            }
        }

        /// <summary>Применяет последствия завершённого испытания к состоянию боя.</summary>
        /// <param name="outcome">Итог игрового действия или испытания.</param>
        private void ApplyQteOutcome(QteOutcome outcome)
        {
            switch (outcome.Type)
            {
                case QteOutcomeType.DamagePlayerHero:
                    DealDamageToHero(BattleSide.Player, outcome.Amount, null);
                    break;
                case QteOutcomeType.DamagePlayerCards:
                    foreach (CardInstance card in new List<CardInstance>(Player.BoardCards))
                    {
                        DealDamageToCard(card, outcome.Amount, null);
                    }

                    break;
                case QteOutcomeType.DamageBossHero:
                    DealDamageToHero(BattleSide.Boss, outcome.Amount, null);
                    break;
            }
        }

        // ---------------------------------------------------------------- Round flow

        /// <summary>
        /// Завершает ход игрока и проводит остаток раунда: ход босса, боевую фазу, уборку погибших,
        /// эффекты конца раунда, проверку победы и начало следующего раунда.
        /// </summary>
        public ActionResult EndPlayerTurn()
        {
            if (IsFinished)
            {
                return ActionResult.Fail("Бой окончен");
            }

            if (Phase == BattlePhase.BossSpecial)
            {
                return ActionResult.Fail("Сначала отразите атаку босса");
            }

            if (Phase != BattlePhase.PlayerTurn)
            {
                return ActionResult.Fail("Сейчас не ваш ход");
            }

            SetPhase(BattlePhase.BossTurn, "Ход босса");
            BossTurn?.Invoke(this);
            if (IsFinished)
            {
                return ActionResult.Ok;
            }

            SetPhase(BattlePhase.Combat, "Бой");
            CombatResolver.Resolve(this);
            if (CheckBattleEnd())
            {
                return ActionResult.Ok;
            }

            EndRound();
            if (FinishIfHeroFell())
            {
                return ActionResult.Ok;
            }

            BeginRound(Round + 1);
            return ActionResult.Ok;
        }

        // ---------------------------------------------------------------- Internal operations

        /// <summary>
        /// Наносит урон карте с учётом снижения урона. Не убирает погибшие карты — для этого <see cref="RemoveDeadCards"/>.
        /// </summary>
        /// <returns>Фактически нанесённый урон.</returns>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="rawDamage">Урон до применения защиты.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        internal int DealDamageToCard(CardInstance target, int rawDamage, CardInstance source)
        {
            if (target == null || !target.IsOnBoard || rawDamage <= 0)
            {
                return 0;
            }

            int reduction = GetDamageReduction(target);
            int damage = Mathf.Max(0, rawDamage - reduction);
            target.Health = Mathf.Max(0, target.Health - damage);
            string blocked = reduction > 0 && damage < rawDamage ? $" (поглощено {rawDamage - damage})" : string.Empty;
            Emit(BattleEventType.CardDamaged, target.Owner, target, source, target.Lane, -1, damage, target.Health,
                 $"{target.Definition.DisplayName}: -{damage} здоровья{blocked}");
            if (damage > 0)
            {
                abilities.NotifyDamaged(target, source);
            }

            return damage;
        }

        /// <summary>
        /// Применяет один удар боевой фазы. Карта с уклонением избегает удара и тратит одно уклонение; урон эффектов
        /// (<see cref="DealDamageToCard"/>) уклонение не останавливает.
        /// </summary>
        /// <param name="attacker">Карта, наносящая удар.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="damage">Величина наносимого урона.</param>
        internal void ResolveHit(CardInstance attacker, CardInstance target, int damage)
        {
            if (target == null)
            {
                DealDamageToHero(attacker.Owner.Opponent(), damage, attacker);
                return;
            }

            if (!target.IsOnBoard)
            {
                return;
            }

            if (target.EvadeCharges > 0)
            {
                target.EvadeCharges--;
                Emit(BattleEventType.AttackEvaded, target.Owner, target, attacker, target.Lane, -1, damage, target.EvadeCharges,
                     $"{target.Definition.DisplayName} уклоняется от удара: {attacker.Definition.DisplayName} промахивается");
                return;
            }

            DealDamageToCard(target, damage, attacker);
        }

        /// <summary>
        /// Наносит урон герою стороны.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="damage">Величина наносимого урона.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        internal void DealDamageToHero(BattleSide side, int damage, CardInstance source)
        {
            if (damage <= 0)
            {
                return;
            }

            SideState state = GetSide(side);
            int before = state.Health;
            state.Health = Mathf.Max(0, before - damage);
            string who = side == BattleSide.Player ? "Вы" : BossDefinition.DisplayName;

            // Фаза босса уже исчерпана в этом действии: удар не переходит на следующую фазу.
            string message = side == BattleSide.Boss && before == 0 ? $"{who}: фаза уже пробита — урон не переносится" : $"{who}: -{damage} здоровья";
            Emit(BattleEventType.HeroDamaged, side, source, null, source != null ? source.Lane : -1, -1, damage, state.Health, message);
        }

        /// <summary>
        /// Разбирает отложенные способности «получив урон», убирает с поля карты с нулевым здоровьем в сброс и затем
        /// запускает их способности «при гибели». Все одновременно погибшие карты убираются до первой такой способности,
        /// и каждая гибель срабатывает ровно один раз. Если способности убили ещё кого-то, проход повторяется (ограниченно).
        /// </summary>
        internal void RemoveDeadCards()
        {
            var fallen = new List<(CardInstance Card, int Lane)>();
            for (int pass = 0; pass < MaxDeathCascade; pass++)
            {
                abilities.ResolveDeferred();
                fallen.Clear();
                RemoveDeadCards(Player, fallen);
                RemoveDeadCards(Boss, fallen);
                if (fallen.Count == 0)
                {
                    return;
                }

                foreach ((CardInstance card, int lane) in fallen)
                {
                    abilities.Trigger(card, AbilityTrigger.OnDestroyed, AbilityChoice.None, null, lane);
                }
            }
        }

        /// <summary>
        /// Переносит карту в другую линию своей стороны без проверок (эффекты, сдвиги).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="message">Текст сообщения.</param>
        internal void MoveCardInternal(CardInstance card, int lane, string message)
        {
            SideState state = GetSide(card.Owner);
            int from = card.Lane;
            state.MutableLanes[from] = null;
            state.MutableLanes[lane] = card;
            card.Lane = lane;
            Emit(BattleEventType.CardMoved, card.Owner, card, null, lane, from, 0, 0, message);
        }

        /// <summary>
        /// Создаёт в руке владельца копию карты — новую карту боя с тем же определением. Рука заполнена — копия уходит в сброс.
        /// </summary>
        /// <param name="original">Карта, которую копируют (на поле, в сбросе или только что погибшая).</param>
        /// <param name="generation">Поколение копии.</param>
        /// <param name="fromDiscard">Копия карты из сброса (для текста события).</param>
        internal CardInstance CreateCopy(CardInstance original, int generation, bool fromDiscard)
        {
            SideState state = GetSide(original.Owner);
            var copy = new CardInstance(nextCardId++, original.Definition, original.Owner, generation);
            bool toHand = state.Hand.Count < Rules.MaxHandSize;
            if (toHand)
            {
                state.MutableHand.Add(copy);
            }
            else
            {
                state.MutableDiscard.Add(copy);
            }

            string name = original.Definition.DisplayName;
            string where = fromDiscard ? " из сброса" : string.Empty;
            string message = state.Side == BattleSide.Boss ? $"Босс получает копию «{name}»{where}"
                : toHand ? $"Копия «{name}»{where} — в руку" : $"Рука заполнена: копия «{name}» уходит в сброс";
            Emit(BattleEventType.CardCreated, state.Side, copy, original, -1, -1, toHand ? 1 : 0, toHand ? state.Hand.Count : state.Discard.Count, message);
            return copy;
        }

        /// <summary>
        /// Возвращает карту из сброса её владельца в руку. Это та же карта боя: владелец прежний, здоровье и счётчики — как у взятой.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        internal void ReturnFromDiscard(CardInstance card)
        {
            SideState state = GetSide(card.Owner);
            if (!state.ReturnToHand(card))
            {
                return;
            }

            Emit(BattleEventType.CardReturned, state.Side, card, null, -1, -1, 0, state.Hand.Count,
                 state.Side == BattleSide.Player ? $"Из сброса в руку: {card.Definition.DisplayName}" : $"Босс возвращает из сброса «{card.Definition.DisplayName}»");
        }

        /// <summary>
        /// Ставит ловушку на линию стороны.
        /// </summary>
        /// <param name="lanesSide">Сторона, на линии которой стоит ловушка (противник владельца ловушки).</param>
        /// <param name="trap">Ловушка.</param>
        /// <param name="source">Карта, поставившая ловушку.</param>
        internal void AddTrap(SideState lanesSide, LaneTrap trap, CardInstance source)
        {
            lanesSide.MutableTraps.Add(trap);
            Emit(BattleEventType.TrapSet, lanesSide.Side, source, null, trap.Lane, -1, trap.Amount, trap.ChargesLeft,
                 $"{trap.SourceName} ставит ловушку на линию {trap.Lane + 1}");
        }

        /// <summary>
        /// Даёт карте уклонение от следующих атак (запас не растёт выше указанного).
        /// </summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        internal void GrantEvade(CardInstance target, int amount)
        {
            if (amount <= target.EvadeCharges)
            {
                return;
            }

            target.EvadeCharges = amount;
            Emit(BattleEventType.EvadeGranted, target.Owner, target, null, target.Lane, -1, amount, target.EvadeCharges,
                 $"{target.Definition.DisplayName}: уклонение");
        }

        /// <summary>
        /// Записывает информационное событие.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="message">Текст сообщения.</param>
        internal void EmitInfo(BattleSide side, string message)
        {
            Emit(BattleEventType.Info, side, null, null, -1, -1, 0, 0, message);
        }

        /// <summary>
        /// Записывает событие атаки.
        /// </summary>
        /// <param name="attacker">Карта, наносящая удар.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="damage">Величина наносимого урона.</param>
        internal void EmitAttack(CardInstance attacker, CardInstance target, int damage)
        {
            string targetName = target != null ? target.Definition.DisplayName : (attacker.Owner == BattleSide.Player ? BossDefinition.DisplayName : "вас");
            Emit(BattleEventType.Attack, attacker.Owner, attacker, target, attacker.Lane, -1, damage, 0,
                 $"{attacker.Definition.DisplayName} бьёт {targetName} ({damage})");
        }

        /// <summary>
        /// Есть ли у стороны на поле боец — карта, способная нанести удар (атака больше нуля).
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        public bool HasFighters(BattleSide side)
        {
            foreach (CardInstance card in GetSide(side).BoardCards)
            {
                if (GetAttack(card) > 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Тупик колод: у обеих сторон не осталось карт ни в колоде, ни в руке, ни в сбросе (он вернулся бы в колоду),
        /// и на поле нет бойцов.
        /// Дальше никто не сможет нанести удар, поэтому бой завершается сравнением здоровья героев.
        /// </summary>
        public bool IsStalemate()
        {
            return !Player.HasCardsLeft && !Boss.HasCardsLeft && !HasFighters(BattleSide.Player) && !HasFighters(BattleSide.Boss);
        }

        /// <summary>
        /// Проверяет условия победы и поражения и завершает бой при их выполнении.
        /// Поражение имеет приоритет, если оба героя пали одновременно.
        /// Исчерпанная фаза босса, кроме последней, не завершает бой: начинается следующая фаза (одна за вызов,
        /// поэтому действие или группа одновременных ударов не пропускают фазы). Победа — только после последней фазы.
        /// При тупике колод (<see cref="IsStalemate"/>) в последней фазе побеждает герой с большим здоровьем
        /// (при равенстве — поражение), а в промежуточной фазе босс не побеждён — поражение.
        /// </summary>
        /// <returns>True, если бой завершён.</returns>
        internal bool CheckBattleEnd()
        {
            if (IsFinished)
            {
                return true;
            }

            if (Player.Health > 0 && Boss.Health <= 0 && !BossPhases.IsFinalPhase)
            {
                AdvanceBossPhase();
            }

            if (Player.Health <= 0)
            {
                Outcome = BattleOutcome.Defeat;
            }
            else if (Boss.Health <= 0)
            {
                Outcome = BattleOutcome.Victory;
            }
            else if (IsStalemate())
            {
                Outcome = BossPhases.IsFinalPhase && Player.Health > Boss.Health ? BattleOutcome.Victory : BattleOutcome.Defeat;
                EmitInfo(BattleSide.Player, $"Карты закончились у обеих сторон: здоровье {Player.Health} против {BossPhases.RemainingHealth}");
            }
            else
            {
                return false;
            }

            CancelQte("Бой окончен — атака прервана");
            Phase = BattlePhase.Finished;

            // Ловушки живут только в текущем бою.
            Player.MutableTraps.Clear();
            Boss.MutableTraps.Clear();
            Emit(BattleEventType.BattleEnded, BattleSide.Player, null, null, -1, -1, (int)Outcome, 0,
                 Outcome == BattleOutcome.Victory ? "Победа!" : "Поражение");
            return true;
        }

        /// <summary>
        /// Завершает исчерпанную фазу босса и начинает следующую с полным сегментом здоровья. Излишек урона пропадает;
        /// поле, руки, колоды, сброс, энергия, ловушки и перезарядки обеих сторон не меняются. Особые правила фаз
        /// (<see cref="BossPhaseRule"/>) узнают о конце старой и начале новой фазы.
        /// </summary>
        private void AdvanceBossPhase()
        {
            int endedIndex = BossPhases.CurrentIndex;
            CancelQte("Фаза сменилась — атака прервана");
            NotifyPhaseRules(false);
            BossPhaseDefinition next = BossPhases.Advance();
            if (next == null)
            {
                return;
            }

            Emit(BattleEventType.BossPhaseChanged, BattleSide.Boss, null, null, -1, endedIndex, BossPhases.CurrentIndex, Boss.Health,
                 $"{BossDefinition.DisplayName}: фаза {BossPhases.CurrentIndex + 1} из {BossPhases.Count} — {next.DisplayName}");
            NotifyPhaseRules(true);
        }

        /// <summary>
        /// Сообщает особым правилам текущей фазы о её начале или завершении.
        /// </summary>
        /// <param name="started">Признак начавшегося действия.</param>
        private void NotifyPhaseRules(bool started)
        {
            var context = new BossPhaseContext(this, BossPhases.CurrentIndex, BossPhases.Current);
            foreach (BossPhaseRule rule in BossPhases.Current.Rules)
            {
                if (started)
                {
                    rule.OnPhaseStarted(context);
                }
                else
                {
                    rule.OnPhaseEnded(context);
                }
            }
        }

        /// <summary>
        /// Начинает раунд: восстановление энергии, генераторы, скидки, сброс лимитов, новые расходники и добор хода.
        /// </summary>
        /// <param name="round">Номер раунда боя.</param>
        private void BeginRound(int round)
        {
            Round = round;
            Phase = BattlePhase.PlayerTurn;
            Emit(BattleEventType.RoundStarted, BattleSide.Player, null, null, -1, -1, round, 0, $"Раунд {round}");
            BeginRoundForSide(Player, round);
            BeginRoundForSide(Boss, round);
            if (!FinishIfHeroFell() && !IsFinished)
            {
                NotifyRoundStarted();
            }
        }

        /// <summary>
        /// Сообщает механикам текущей фазы о начале раунда: единственный момент, когда они могут начать QTE.
        /// </summary>
        private void NotifyRoundStarted()
        {
            roundStartWindow = true;
            try
            {
                var context = new BossPhaseContext(this, BossPhases.CurrentIndex, BossPhases.Current);
                foreach (BossPhaseRule rule in BossPhases.Current.Rules)
                {
                    rule.OnRoundStarted(context);
                }
            }
            finally
            {
                roundStartWindow = false;
            }
        }

        /// <summary>
        /// Убирает погибших после эффектов вне розыгрыша и боя (начало и конец раунда) и завершает бой, если пал герой.
        /// Тупик конечных колод здесь не проверяется — только после боевой фазы.
        /// </summary>
        private bool FinishIfHeroFell()
        {
            RemoveDeadCards();
            return (Player.Health <= 0 || Boss.Health <= 0) && CheckBattleEnd();
        }

        /// <summary>
        /// Подготавливает сторону к новому раунду.
        /// </summary>
        /// <param name="state">Состояние, которое анализируется или передаётся.</param>
        /// <param name="round">Номер раунда боя.</param>
        private void BeginRoundForSide(SideState state, int round)
        {
            if (round > 1)
            {
                ChangeEnergy(state, Rules.EnergyPerRound, null, "Восстановление энергии");
            }

            // Способности начала раунда (энергия, скидка, уклонение…) — у карт, лежащих на поле с прошлых раундов.
            state.CostDiscount = 0;
            foreach (CardInstance card in new List<CardInstance>(state.BoardCards))
            {
                if (card.IsOnBoard && card.PlacedRound < round)
                {
                    abilities.Trigger(card, AbilityTrigger.RoundStart, AbilityChoice.None);
                }
            }
            state.PlaysThisRound = 0;
            state.ConsumableUsedThisRound = false;
            RollOffers(state);
            RecycleDiscard(state);
            DrawCards(state, Rules.CardsDrawnPerTurn, true);
        }

        /// <summary>
        /// Если колода стороны пуста, а в сбросе есть карты, перемешивает сброс в колоду (см. <see cref="SideState.RecycleDiscard"/>).
        /// Вызывается в начале раунда перед добором; посреди раунда пустая колода остаётся пустой.
        /// </summary>
        /// <param name="state">Состояние, которое анализируется или передаётся.</param>
        private void RecycleDiscard(SideState state)
        {
            int moved = state.RecycleDiscard(random);
            if (moved > 0)
            {
                Emit(BattleEventType.DeckReshuffled, state.Side, null, null, -1, -1, moved, state.Deck.Count,
                     state.Side == BattleSide.Player ? $"Сброс перемешан и стал колодой: {moved} карт" : $"Босс перемешивает сброс в колоду: {moved} карт");
            }
        }

        /// <summary>
        /// Эффекты конца раунда: способности конца раунда (регенерация…), снятие временных щитов, сброс счётчиков
        /// «раз в раунд», сгорание неиспользованных расходников.
        /// </summary>
        private void EndRound()
        {
            foreach (SideState state in new[] { Player, Boss })
            {
                foreach (CardInstance card in new List<CardInstance>(state.BoardCards))
                {
                    if (card.IsOnBoard)
                    {
                        abilities.Trigger(card, AbilityTrigger.RoundEnd, AbilityChoice.None);
                    }

                    card.Shield = 0;
                    card.MovedThisRound = false;
                    AbilitySystem.ResetRound(card);
                }

                if (state.Offers.Count > 0 && state.Side == BattleSide.Player)
                {
                    EmitInfo(state.Side, "Неиспользованные расходники раунда исчезли");
                }

                state.MutableOffers.Clear();
            }
        }

        /// <summary>
        /// Выбирает случайные варианты расходников раунда без повторов.
        /// </summary>
        /// <param name="state">Состояние, которое анализируется или передаётся.</param>
        private void RollOffers(SideState state)
        {
            state.MutableOffers.Clear();
            var pool = new List<ConsumableDefinition>();
            foreach (ConsumableDefinition item in config.ConsumablePool)
            {
                if (item != null)
                {
                    pool.Add(item);
                }
            }

            for (int i = 0; i < Rules.ConsumableOffersPerRound && pool.Count > 0; i++)
            {
                int index = random.Next(pool.Count);
                state.MutableOffers.Add(pool[index]);
                pool.RemoveAt(index);
            }
        }

        /// <summary>
        /// Срабатывание ловушки противника на линии, куда только что выложена карта: эффект ловушки, минус заряд,
        /// без зарядов ловушка исчезает.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        private void SpringTrap(CardInstance card)
        {
            SideState state = GetSide(card.Owner);
            LaneTrap trap = state.GetTrap(card.Lane);
            ICardEffect effect = trap != null ? AbilityEffects.GetCardEffect(trap.Effect) : null;
            if (trap == null)
            {
                return;
            }

            trap.ChargesLeft--;
            Emit(BattleEventType.TrapTriggered, state.Side, card, null, card.Lane, -1, trap.Amount, trap.ChargesLeft,
                 $"Ловушка на линии {card.Lane + 1}: {card.Definition.DisplayName} — {AbilitySpecText.TrapEffectText(trap.Effect, trap.Amount)}");
            effect?.ApplyToCard(this, card, trap.Amount, null);
            if (trap.ChargesLeft <= 0)
            {
                state.MutableTraps.Remove(trap);
                Emit(BattleEventType.TrapRemoved, state.Side, null, null, trap.Lane, -1, 0, 0, $"Ловушка на линии {trap.Lane + 1} исчезла");
            }
        }

        /// <summary>
        /// Ослабляет атаку карты (отрицательный эффект).
        /// </summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        internal void Weaken(CardInstance target, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            target.Weakness += amount;
            Emit(BattleEventType.AttackChanged, target.Owner, target, null, target.Lane, -1, -amount, GetAttack(target),
                 $"{target.Definition.DisplayName}: -{amount} атаки");
        }

        /// <summary>
        /// Добавляет карте временный щит до конца раунда.
        /// </summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        internal void ApplyShield(CardInstance target, int amount)
        {
            target.Shield += amount;
            Emit(BattleEventType.ShieldApplied, target.Owner, target, null, target.Lane, -1, amount, target.Shield,
                 $"{target.Definition.DisplayName}: щит {target.Shield}");
        }

        /// <summary>
        /// Лечит карту, не выше максимального здоровья.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        internal void HealCard(CardInstance card, int amount)
        {
            int before = card.Health;
            card.Health = Mathf.Min(card.MaxHealth, card.Health + amount);
            if (card.Health > before)
            {
                Emit(BattleEventType.CardHealed, card.Owner, card, null, card.Lane, -1, card.Health - before, card.Health,
                     $"{card.Definition.DisplayName}: +{card.Health - before} здоровья");
            }
        }

        /// <summary>
        /// Лечит героя, не выше максимального здоровья.
        /// </summary>
        /// <param name="state">Состояние, которое анализируется или передаётся.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        private void HealHero(SideState state, int amount)
        {
            int before = state.Health;
            state.Health = Mathf.Min(state.MaxHealth, state.Health + amount);
            Emit(BattleEventType.HeroHealed, state.Side, null, null, -1, -1, state.Health - before, state.Health,
                 $"Лечение: +{state.Health - before} здоровья");
        }

        /// <summary>
        /// Изменяет энергию в пределах [0, максимум] и записывает событие.
        /// </summary>
        /// <param name="state">Состояние, которое анализируется или передаётся.</param>
        /// <param name="delta">Приращение обрабатываемой величины.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        /// <param name="reason">Причина ограничения или отказа.</param>
        internal void ChangeEnergy(SideState state, int delta, CardInstance source, string reason)
        {
            if (delta == 0)
            {
                return;
            }

            int before = state.Energy;
            state.Energy = Mathf.Clamp(state.Energy + delta, 0, Rules.MaxEnergy);
            int actual = state.Energy - before;
            string text = delta > 0 && actual < delta ? $"{reason}: +{actual} эн. (максимум {Rules.MaxEnergy})" : $"{reason}: {(actual >= 0 ? "+" : string.Empty)}{actual} эн.";
            Emit(BattleEventType.EnergyChanged, state.Side, source, null, source != null ? source.Lane : -1, -1, actual, state.Energy, text);
        }

        /// <summary>
        /// Берёт карты из колоды стороны в руку (стартовая рука и добор хода). Добор бесплатный.
        /// Из пустой колоды карты не берутся (сброс возвращается в колоду только в начале раунда); при полной руке карта остаётся в колоде.
        /// </summary>
        /// <param name="state">Сторона.</param>
        /// <param name="count">Сколько карт взять.</param>
        /// <param name="reportSkipped">Сообщать ли событием <see cref="BattleEventType.DrawSkipped"/>, что карта не взята.</param>
        private void DrawCards(SideState state, int count, bool reportSkipped)
        {
            for (int i = 0; i < count; i++)
            {
                string skipped = state.Deck.IsEmpty ? "колода пуста" : state.Hand.Count >= Rules.MaxHandSize ? "рука заполнена" : null;
                if (skipped != null)
                {
                    if (reportSkipped)
                    {
                        string who = state.Side == BattleSide.Player ? "Карта не взята" : "Босс не берёт карту";
                        Emit(BattleEventType.DrawSkipped, state.Side, null, null, -1, -1, 0, state.Hand.Count, $"{who}: {skipped}");
                    }

                    return;
                }

                CardInstance card = state.DrawToHand(random);
                Emit(BattleEventType.CardDrawn, state.Side, card, null, -1, -1, state.Deck.Count, state.Hand.Count,
                     state.Side == BattleSide.Player ? $"В руку: {card.Definition.DisplayName}" : "Босс берёт карту");
            }
        }

        /// <summary>
        /// Убирает погибшие карты стороны в её сброс и добавляет их в список погибших.
        /// </summary>
        /// <param name="state">Состояние, которое анализируется или передаётся.</param>
        /// <param name="fallen">Выбывшие из боя карты.</param>
        private void RemoveDeadCards(SideState state, List<(CardInstance Card, int Lane)> fallen)
        {
            for (int lane = 0; lane < state.LaneCount; lane++)
            {
                CardInstance card = state.GetLane(lane);
                if (card == null || card.Health > 0)
                {
                    continue;
                }

                state.SendToDiscard(lane);
                fallen.Add((card, lane));
                Emit(BattleEventType.CardDestroyed, state.Side, card, null, lane, -1, 0, state.Discard.Count,
                     $"{card.Definition.DisplayName} повержен и уходит в сброс");
            }
        }

        /// <summary>
        /// Проверяет, что сторона может действовать сейчас.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        private ActionResult CheckActing(BattleSide side)
        {
            if (IsFinished)
            {
                return ActionResult.Fail("Бой окончен");
            }

            if (Phase == BattlePhase.NotStarted)
            {
                return ActionResult.Fail("Бой ещё не начался");
            }

            if (Phase == BattlePhase.BossSpecial)
            {
                return ActionResult.Fail("Сначала отразите атаку босса");
            }

            bool acting = (side == BattleSide.Player && Phase == BattlePhase.PlayerTurn) || (side == BattleSide.Boss && Phase == BattlePhase.BossTurn);
            return acting ? ActionResult.Ok : ActionResult.Fail("Сейчас ход соперника");
        }

        /// <summary>
        /// Проверяет цель предмета или способности.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="kind">Тип действия или объекта, определяющий его обработку.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        private static ActionResult CheckTarget(BattleSide side, TargetKind kind, CardInstance target)
        {
            switch (kind)
            {
                case TargetKind.OwnCard when target == null || !target.IsOnBoard || target.Owner != side:
                    return ActionResult.Fail("Выберите свою карту на поле");
                case TargetKind.EnemyCard when target == null || !target.IsOnBoard || target.Owner == side:
                    return ActionResult.Fail("Выберите карту противника на поле");
                default:
                    return ActionResult.Ok;
            }
        }

        /// <summary>
        /// Меняет фазу и записывает событие.
        /// </summary>
        /// <param name="phase">Данные текущей фазы боя.</param>
        /// <param name="message">Текст сообщения.</param>
        private void SetPhase(BattlePhase phase, string message)
        {
            Phase = phase;
            Emit(BattleEventType.PhaseChanged, phase == BattlePhase.BossTurn ? BattleSide.Boss : BattleSide.Player, null, null, -1, -1, (int)phase, 0, message);
        }

        /// <summary>
        /// Суммирует силу способности у союзников в соседних линиях.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="ability">Способность карты.</param>
        private static int NeighbourAbilitySum(SideState side, int lane, CardAbility ability)
        {
            int sum = 0;
            CardInstance left = side.GetLane(lane - 1);
            CardInstance right = side.GetLane(lane + 1);
            if (left != null && left.Has(ability))
            {
                sum += left.AbilityValue;
            }

            if (right != null && right.Has(ability))
            {
                sum += right.AbilityValue;
            }

            return sum;
        }

        /// <summary>
        /// Находит пустую соседнюю линию (сначала левую).
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="lane">Индекс линии боя.</param>
        internal static int FindFreeNeighbourLane(SideState side, int lane)
        {
            if (lane - 1 >= 0 && side.GetLane(lane - 1) == null)
            {
                return lane - 1;
            }

            if (lane + 1 < side.LaneCount && side.GetLane(lane + 1) == null)
            {
                return lane + 1;
            }

            return -1;
        }

        /// <summary>
        /// Добавляет событие в журнал.
        /// </summary>
        /// <param name="type">Тип создаваемого объекта или применяемого эффекта.</param>
        /// <param name="side">Сторона боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="fromLane">Индекс исходной линии.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="valueAfter">Значение величины после действия.</param>
        /// <param name="message">Текст сообщения.</param>
        private void Emit(BattleEventType type, BattleSide side, CardInstance card, CardInstance target, int lane, int fromLane, int amount, int valueAfter, string message)
        {
            pendingEvents.Add(new BattleEvent(type, side, card, target, lane, fromLane, amount, valueAfter, message));
        }
    }
}
