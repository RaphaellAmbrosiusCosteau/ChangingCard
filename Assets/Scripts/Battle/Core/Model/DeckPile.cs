using System;
using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Колода добора стороны в бою: карты боя (<see cref="CardInstance"/>), которые ещё можно взять. Все карты колоды для боя
    /// (<see cref="BattleDeck"/>) создаются один раз в начале боя и дальше только переходят между зонами стороны
    /// (колода → рука → поле → сброс → колода, см. <see cref="SideState"/>); колода новых карт не создаёт.
    /// Пустая колода пополняется перемешанным сбросом в начале раунда (<see cref="SideState.RecycleDiscard"/>).
    /// </summary>
    public sealed class DeckPile
    {
        private readonly List<CardInstance> cards = new List<CardInstance>();

        /// <param name="deck">Колода для боя (null — пустая колода).</param>
        /// <param name="create">Создаёт карту боя для определения (номер карты выдаёт бой).</param>
        /// <summary>Создаёт колоду и подготавливает контейнеры добора и сброса.</summary>
        internal DeckPile(BattleDeck deck, Func<CardDefinition, CardInstance> create)
        {
            DisplayName = deck != null ? deck.Title : "?";
            Faction = deck != null ? deck.Faction : Faction.ItSpecialists;
            if (deck != null)
            {
                foreach (CardDefinition definition in deck.Cards)
                {
                    cards.Add(create(definition));
                }
            }
        }

        /// <summary>Название колоды.</summary>
        public string DisplayName { get; }

        /// <summary>Фракция для оформления стопки.</summary>
        public Faction Faction { get; }

        /// <summary>Сколько карт осталось в колоде.</summary>
        public int Count => cards.Count;

        /// <summary>Пуста ли колода.</summary>
        public bool IsEmpty => cards.Count == 0;

        /// <summary>Карты колоды (порядок не значим: карта берётся случайно).</summary>
        internal IReadOnlyList<CardInstance> Cards => cards;

        /// <summary>
        /// Лежит ли карта в колоде.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public bool Contains(CardInstance card)
        {
            return card != null && cards.Contains(card);
        }

        /// <summary>
        /// Берёт случайную карту из колоды.
        /// </summary>
        /// <param name="random">Генератор случайных чисел боя.</param>
        /// <returns>Карта или null, если колода пуста.</returns>
        internal CardInstance DrawRandom(Random random)
        {
            if (cards.Count == 0)
            {
                return null;
            }

            int index = random.Next(cards.Count);
            CardInstance card = cards[index];
            cards.RemoveAt(index);
            return card;
        }

        /// <summary>
        /// Перемешивает карты и кладёт их в колоду. Карты должны быть уже убраны из прежней зоны.
        /// </summary>
        /// <param name="incoming">Карты (порядок будет перемешан).</param>
        /// <param name="random">Генератор случайных чисел боя.</param>
        internal void ShuffleIn(IReadOnlyList<CardInstance> incoming, Random random)
        {
            var shuffled = new List<CardInstance>(incoming);
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
            }

            cards.AddRange(shuffled);
        }

        /// <summary>
        /// Считает копии указанной карты в колоде.
        /// </summary>
        /// <param name="card">Карта.</param>
        /// <returns>Число копий.</returns>
        public int CountOf(CardDefinition card)
        {
            int count = 0;
            foreach (CardInstance entry in cards)
            {
                if (entry.Definition == card)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
