using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Поиск определений карт по постоянному идентификатору. Строится из <see cref="CardCatalog"/>.
    /// Карты без Id и повторные Id в реестр не попадают (при повторе остаётся первая карта) и перечислены в <see cref="Report"/>.
    /// </summary>
    public sealed class CardRegistry
    {
        private readonly Dictionary<string, CardDefinition> byId = new Dictionary<string, CardDefinition>();
        private readonly List<CardDefinition> cards = new List<CardDefinition>();

        /// <summary>
        /// Создаёт реестр.
        /// </summary>
        /// <param name="definitions">Все определения карт.</param>
        public CardRegistry(IEnumerable<CardDefinition> definitions)
        {
            var list = new List<CardDefinition>(definitions);
            Report = CardIdReport.Inspect(list);
            foreach (CardDefinition card in list)
            {
                if (card == null || string.IsNullOrEmpty(card.Id) || byId.ContainsKey(card.Id))
                {
                    continue;
                }

                byId.Add(card.Id, card);
                cards.Add(card);
            }
        }

        /// <summary>Проверка идентификаторов исходного списка.</summary>
        public CardIdReport Report { get; }

        /// <summary>Карты реестра в исходном порядке.</summary>
        public IReadOnlyList<CardDefinition> Cards => cards;

        /// <summary>Число карт в реестре.</summary>
        public int Count => cards.Count;

        /// <summary>
        /// Есть ли карта с таким идентификатором.
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public bool Contains(string cardId)
        {
            return !string.IsNullOrEmpty(cardId) && byId.ContainsKey(cardId);
        }

        /// <summary>
        /// Находит карту по идентификатору.
        /// </summary>
        /// <returns>Карта или null.</returns>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public CardDefinition Find(string cardId)
        {
            return !string.IsNullOrEmpty(cardId) && byId.TryGetValue(cardId, out CardDefinition card) ? card : null;
        }
    }
}
