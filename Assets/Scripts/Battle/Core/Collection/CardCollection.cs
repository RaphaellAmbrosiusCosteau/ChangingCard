using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Коллекция игрока: идентификаторы открытых карт. Из открытых карт собирается личная колода
    /// (<see cref="DeckList"/>); сколько копий можно взять, задают <see cref="DeckRules"/>. Открытия только добавляются.
    /// </summary>
    public sealed class CardCollection
    {
        private readonly List<string> ids = new List<string>();
        private readonly HashSet<string> lookup = new HashSet<string>();

        /// <summary>
        /// Создаёт коллекцию из идентификаторов (пустые и повторы пропускаются).
        /// </summary>
        /// <param name="cardIds">Идентификаторы карт.</param>
        public CardCollection(IEnumerable<string> cardIds = null)
        {
            if (cardIds == null)
            {
                return;
            }

            foreach (string id in cardIds)
            {
                Unlock(id);
            }
        }

        /// <summary>Открытые карты в порядке открытия.</summary>
        public IReadOnlyList<string> Ids => ids;

        /// <summary>Число открытых карт.</summary>
        public int Count => ids.Count;

        /// <summary>
        /// Начальная коллекция: все карты указанных шаблонных колод.
        /// </summary>
        /// <param name="decks">Шаблонные колоды (например, <see cref="BattleConfig.StarterDecks"/>).</param>
        public static CardCollection FromDecks(IEnumerable<DeckDefinition> decks)
        {
            var collection = new CardCollection();
            foreach (DeckDefinition deck in decks)
            {
                if (deck == null)
                {
                    continue;
                }

                foreach (DeckDefinition.Entry entry in deck.Entries)
                {
                    if (entry != null && entry.Card != null)
                    {
                        collection.Unlock(entry.Card.Id);
                    }
                }
            }

            return collection;
        }

        /// <summary>
        /// Открыта ли карта.
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public bool Contains(string cardId)
        {
            return !string.IsNullOrEmpty(cardId) && lookup.Contains(cardId);
        }

        /// <summary>
        /// Открывает карту.
        /// </summary>
        /// <returns>True, если карта открыта впервые.</returns>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public bool Unlock(string cardId)
        {
            if (string.IsNullOrEmpty(cardId) || !lookup.Add(cardId))
            {
                return false;
            }

            ids.Add(cardId);
            return true;
        }
    }
}
