using System;
using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Состояние одной стороны боя: здоровье, энергия, четыре зоны карт (колода, рука, линии поля, сброс), ловушки противника
    /// на линиях этой стороны и ограничения текущего раунда. Изменяется только через <see cref="BattleEngine"/>.
    /// Круговорот карт: колода → рука (добор) → поле (розыгрыш) → сброс (гибель) → колода (в начале раунда, если колода
    /// пуста, сброс перемешивается и становится колодой — <see cref="RecycleDiscard"/>). Переходы между зонами выполняют
    /// внутренние операции этой стороны, поэтому карта всегда лежит ровно в одной зоне (<see cref="ZoneOf"/>) и не дублируется.
    /// </summary>
    public sealed class SideState
    {
        private readonly List<CardInstance> hand = new List<CardInstance>();
        private readonly CardInstance[] lanes;
        private readonly List<CardInstance> discard = new List<CardInstance>();
        private readonly List<LaneTrap> traps = new List<LaneTrap>();
        private readonly List<ConsumableDefinition> offers = new List<ConsumableDefinition>();

        /// <param name="side">Сторона.</param>
        /// <param name="health">Здоровье героя.</param>
        /// <param name="laneCount">Число линий.</param>
        /// <param name="deck">Колода для боя.</param>
        /// <param name="create">Создаёт карту боя этой стороны для определения (номер карты выдаёт бой).</param>
        /// <summary>Создаёт сторону боя со здоровьем, линиями и колодой.</summary>
        internal SideState(BattleSide side, int health, int laneCount, BattleDeck deck, Func<CardDefinition, CardInstance> create)
        {
            Side = side;
            Health = health;
            MaxHealth = health;
            lanes = new CardInstance[laneCount];
            Deck = new DeckPile(deck, create);
            Discard = new DefinitionList(discard);
        }

        /// <summary>Сторона.</summary>
        public BattleSide Side { get; }

        /// <summary>Здоровье героя (у босса — здоровье текущей фазы).</summary>
        public int Health { get; internal set; }

        /// <summary>Максимальное здоровье героя (у босса — сегмент текущей фазы, см. <see cref="BossPhaseTracker"/>).</summary>
        public int MaxHealth { get; internal set; }

        /// <summary>Текущая энергия.</summary>
        public int Energy { get; internal set; }

        /// <summary>Розыгрышей в текущем раунде.</summary>
        public int PlaysThisRound { get; internal set; }

        /// <summary>Скидка на первую карту раунда (обнуляется после розыгрыша).</summary>
        public int CostDiscount { get; internal set; }

        /// <summary>Использован ли расходник в этом раунде.</summary>
        public bool ConsumableUsedThisRound { get; internal set; }

        /// <summary>Активный предмет стороны (у босса — null).</summary>
        public ActiveItemDefinition ActiveItem { get; internal set; }

        /// <summary>Раунд, с которого активный предмет снова доступен.</summary>
        public int ActiveItemReadyRound { get; internal set; }

        /// <summary>Карты в руке.</summary>
        public IReadOnlyList<CardInstance> Hand => hand;

        /// <summary>Линии стороны; пустая линия — null.</summary>
        public IReadOnlyList<CardInstance> Lanes => lanes;

        /// <summary>Колода добора стороны.</summary>
        public DeckPile Deck { get; }

        /// <summary>Сброс: определения погибших карт стороны в порядке гибели. Когда колода пуста, в начале раунда
        /// сброс перемешивается и становится колодой.</summary>
        public IReadOnlyList<CardDefinition> Discard { get; }

        /// <summary>Сброс: сами карты боя (вернуть или скопировать их могут способности).</summary>
        public IReadOnlyList<CardInstance> DiscardCards => discard;

        /// <summary>Ловушки противника на линиях этой стороны.</summary>
        public IReadOnlyList<LaneTrap> Traps => traps;

        /// <summary>Варианты расходников текущего раунда.</summary>
        public IReadOnlyList<ConsumableDefinition> Offers => offers;

        /// <summary>Число линий.</summary>
        public int LaneCount => lanes.Length;

        internal List<CardInstance> MutableHand => hand;

        internal CardInstance[] MutableLanes => lanes;

        internal List<CardInstance> MutableDiscard => discard;

        internal List<LaneTrap> MutableTraps => traps;

        internal List<ConsumableDefinition> MutableOffers => offers;

        /// <summary>
        /// Возвращает карту в линии.
        /// </summary>
        /// <param name="lane">Индекс линии.</param>
        /// <returns>Карта или null, если линия пуста или индекс вне диапазона.</returns>
        public CardInstance GetLane(int lane)
        {
            return lane >= 0 && lane < lanes.Length ? lanes[lane] : null;
        }

        /// <summary>
        /// Возвращает ловушку противника на линии этой стороны.
        /// </summary>
        /// <param name="lane">Индекс линии.</param>
        /// <returns>Ловушка или null.</returns>
        public LaneTrap GetTrap(int lane)
        {
            foreach (LaneTrap trap in traps)
            {
                if (trap.Lane == lane)
                {
                    return trap;
                }
            }

            return null;
        }

        /// <summary>
        /// Перечисляет карты на поле слева направо.
        /// </summary>
        public IEnumerable<CardInstance> BoardCards
        {
            get
            {
                foreach (CardInstance card in lanes)
                {
                    if (card != null)
                    {
                        yield return card;
                    }
                }
            }
        }

        /// <summary>Остались ли у стороны карты, которые ещё можно разыграть: в колоде, в руке или в сбросе
        /// (сброс вернётся в колоду в начале раунда).</summary>
        public bool HasCardsLeft => !Deck.IsEmpty || hand.Count > 0 || discard.Count > 0;

        /// <summary>Все карты стороны во всех зонах: колода, рука, поле, сброс.</summary>
        internal IEnumerable<CardInstance> AllCards
        {
            get
            {
                foreach (CardInstance card in Deck.Cards)
                {
                    yield return card;
                }

                foreach (CardInstance card in hand)
                {
                    yield return card;
                }

                foreach (CardInstance card in BoardCards)
                {
                    yield return card;
                }

                foreach (CardInstance card in discard)
                {
                    yield return card;
                }
            }
        }

        /// <summary>
        /// Определяет зону стороны, в которой лежит карта.
        /// </summary>
        /// <param name="card">Карта боя.</param>
        /// <returns>Зона или <see cref="CardZone.None"/>, если карты нет у этой стороны.</returns>
        public CardZone ZoneOf(CardInstance card)
        {
            if (card == null)
            {
                return CardZone.None;
            }

            if (GetLane(card.Lane) == card)
            {
                return CardZone.Board;
            }

            if (hand.Contains(card))
            {
                return CardZone.Hand;
            }

            if (discard.Contains(card))
            {
                return CardZone.Discard;
            }

            return Deck.Contains(card) ? CardZone.Deck : CardZone.None;
        }

        // ---------------------------------------------------------------- Переходы между зонами

        /// <summary>
        /// Добор: случайная карта колоды переходит в руку. Пустую колоду и полную руку проверяет вызывающий.
        /// </summary>
        /// <returns>Взятая карта или null, если колода пуста.</returns>
        /// <param name="random">Генератор случайных чисел этой операции.</param>
        internal CardInstance DrawToHand(Random random)
        {
            CardInstance card = Deck.DrawRandom(random);
            if (card != null)
            {
                hand.Add(card);
            }

            return card;
        }

        /// <summary>
        /// Розыгрыш: карта из руки занимает свободную линию. Проверки розыгрыша выполняет вызывающий.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="round">Номер раунда боя.</param>
        internal void PlaceFromHand(CardInstance card, int lane, int round)
        {
            hand.Remove(card);
            lanes[lane] = card;
            card.Lane = lane;
            card.PlacedRound = round;
            card.MovedThisRound = false;
        }

        /// <summary>
        /// Гибель: карта уходит с линии в сброс. Эффекты, которые действуют только на поле (щит до конца раунда, уклонение),
        /// снимаются; остальное состояние (здоровье, модификаторы атаки, счётчики способностей) карта хранит, пока лежит
        /// в сбросе, — его видят способности, работающие со сбросом.
        /// </summary>
        /// <returns>Карта, ушедшая в сброс, или null, если линия пуста.</returns>
        /// <param name="lane">Индекс линии боя.</param>
        internal CardInstance SendToDiscard(int lane)
        {
            CardInstance card = GetLane(lane);
            if (card == null)
            {
                return null;
            }

            lanes[lane] = null;
            card.Lane = -1;
            card.Shield = 0;
            card.EvadeCharges = 0;
            discard.Add(card);
            return card;
        }

        /// <summary>
        /// Карта из сброса возвращается в руку (способностью) в состоянии только что взятой (<see cref="CardInstance.ResetForHand"/>).
        /// </summary>
        /// <returns>False — карты нет в сбросе этой стороны.</returns>
        /// <param name="card">Игровой экземпляр карты.</param>
        internal bool ReturnToHand(CardInstance card)
        {
            if (!discard.Remove(card))
            {
                return false;
            }

            card.ResetForHand();
            hand.Add(card);
            return true;
        }

        /// <summary>
        /// Начало раунда: если колода пуста, а в сбросе есть карты, весь сброс перемешивается и становится колодой.
        /// Это те же карты боя (номер, владелец, поколение копии прежние); как и при возврате из сброса в руку, они снова
        /// в состоянии только что взятых (<see cref="CardInstance.ResetForHand"/>). Новые карты не создаются;
        /// пока в колоде есть карты, сброс не трогается.
        /// </summary>
        /// <returns>Сколько карт перешло из сброса в колоду (0 — ничего не произошло).</returns>
        /// <param name="random">Генератор случайных чисел этой операции.</param>
        internal int RecycleDiscard(Random random)
        {
            if (!Deck.IsEmpty || discard.Count == 0)
            {
                return 0;
            }

            foreach (CardInstance card in discard)
            {
                card.ResetForHand();
            }

            int moved = discard.Count;
            Deck.ShuffleIn(discard, random);
            discard.Clear();
            return moved;
        }

        /// <summary>Число свободных линий.</summary>
        public int FreeLaneCount
        {
            get
            {
                int count = 0;
                foreach (CardInstance card in lanes)
                {
                    if (card == null)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>
        /// Определения карт сброса без копирования списка.
        /// </summary>
        private sealed class DefinitionList : IReadOnlyList<CardDefinition>
        {
            private readonly List<CardInstance> cards;

            /// <summary>Предоставляет определения карт поверх списка игровых экземпляров.</summary>
            /// <param name="cards">Карты, участвующие в операции.</param>
            public DefinitionList(List<CardInstance> cards)
            {
                this.cards = cards;
            }

            public int Count => cards.Count;

            public CardDefinition this[int index] => cards[index].Definition;

            /// <summary>Перечисляет определения карт в порядке списка экземпляров.</summary>
            public IEnumerator<CardDefinition> GetEnumerator()
            {
                foreach (CardInstance card in cards)
                {
                    yield return card.Definition;
                }
            }

            /// <summary>Перечисляет определения карт в порядке списка экземпляров.</summary>
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
            {
                return GetEnumerator();
            }
        }
    }
}
