using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Личная колода игрока: постоянные идентификаторы карт с числом копий, как она хранится в сохранении.
    /// В отличие от шаблонной <see cref="DeckDefinition"/> (ассет), не ссылается на объекты Unity;
    /// в бой она попадает через <see cref="BattleDeck.TryCreate"/> после проверки правил. Строки с одинаковым Id объединяются.
    /// Состав не исправляется молча: недопустимые строки остаются и отмечаются <see cref="DeckValidator"/>.
    /// </summary>
    public sealed class DeckList
    {
        private readonly List<DeckCardEntry> entries = new List<DeckCardEntry>();

        /// <summary>
        /// Создаёт колоду из строк (например, из сохранения).
        /// </summary>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        public DeckList(IEnumerable<DeckCardEntry> source = null)
        {
            if (source == null)
            {
                return;
            }

            foreach (DeckCardEntry entry in source)
            {
                if (entry != null)
                {
                    Add(entry.cardId, entry.copies);
                }
            }
        }

        /// <summary>Строки колоды: у каждого Id одна строка.</summary>
        public IReadOnlyList<DeckCardEntry> Entries => entries;

        /// <summary>Всего карт (строки с неположительным числом копий не считаются).</summary>
        public int TotalCards
        {
            get
            {
                int total = 0;
                foreach (DeckCardEntry entry in entries)
                {
                    total += entry.copies > 0 ? entry.copies : 0;
                }

                return total;
            }
        }

        /// <summary>
        /// Личная колода с тем же составом, что у шаблонной колоды.
        /// </summary>
        /// <param name="deck">Колода или её состав.</param>
        public static DeckList FromDefinition(DeckDefinition deck)
        {
            var list = new DeckList();
            if (deck == null)
            {
                return list;
            }

            foreach (DeckDefinition.Entry entry in deck.Entries)
            {
                if (entry != null && entry.Card != null)
                {
                    list.Add(entry.Card.Id, entry.Copies);
                }
            }

            return list;
        }

        /// <summary>
        /// Добавляет копии карты (отрицательное число убирает копии).
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        /// <param name="copies">Число копий карты.</param>
        public void Add(string cardId, int copies)
        {
            cardId ??= string.Empty;
            DeckCardEntry existing = FindEntry(cardId);
            if (existing != null)
            {
                existing.copies += copies;
                return;
            }

            entries.Add(new DeckCardEntry(cardId, copies));
        }

        /// <summary>
        /// Убирает копии карты; строка, в которой не осталось копий, удаляется целиком.
        /// </summary>
        /// <returns>True, если карта была в колоде.</returns>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        /// <param name="copies">Число копий карты.</param>
        public bool Remove(string cardId, int copies = 1)
        {
            DeckCardEntry existing = FindEntry(cardId ?? string.Empty);
            if (existing == null || existing.copies <= 0 || copies <= 0)
            {
                return false;
            }

            existing.copies -= copies;
            if (existing.copies <= 0)
            {
                entries.Remove(existing);
            }

            return true;
        }

        /// <summary>
        /// Сколько копий карты в колоде.
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public int CountOf(string cardId)
        {
            DeckCardEntry entry = FindEntry(cardId ?? string.Empty);
            return entry != null && entry.copies > 0 ? entry.copies : 0;
        }

        /// <summary>
        /// Копия строк для записи в сохранение.
        /// </summary>
        public List<DeckCardEntry> ToEntries()
        {
            var copy = new List<DeckCardEntry>();
            foreach (DeckCardEntry entry in entries)
            {
                copy.Add(new DeckCardEntry(entry.cardId, entry.copies));
            }

            return copy;
        }

        /// <summary>
        /// Колода для боя: определения карт с учётом копий, в порядке строк.
        /// Строки, которых нет в реестре, пропускаются — перед боем колоду проверяет <see cref="DeckValidator"/>.
        /// </summary>
        /// <param name="registry">Реестр известных идентификаторов карт.</param>
        public List<CardDefinition> ExpandCards(CardRegistry registry)
        {
            var result = new List<CardDefinition>();
            foreach (DeckCardEntry entry in entries)
            {
                CardDefinition card = registry.Find(entry.cardId);
                for (int i = 0; card != null && i < entry.copies; i++)
                {
                    result.Add(card);
                }
            }

            return result;
        }

        /// <summary>Ищет строку колоды по идентификатору карты.</summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        private DeckCardEntry FindEntry(string cardId)
        {
            foreach (DeckCardEntry entry in entries)
            {
                if (entry.cardId == cardId)
                {
                    return entry;
                }
            }

            return null;
        }
    }
}
