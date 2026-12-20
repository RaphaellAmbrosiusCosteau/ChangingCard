using System;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Строка сохранённой колоды: постоянный идентификатор карты и число копий.
    /// </summary>
    [Serializable]
    public sealed class DeckCardEntry
    {
        /// <summary>Идентификатор карты (<see cref="CardDefinition.Id"/>).</summary>
        public string cardId = string.Empty;

        /// <summary>Число копий.</summary>
        public int copies;

        /// <summary>
        /// Пустая строка (для чтения JSON).
        /// </summary>
        public DeckCardEntry()
        {
        }

        /// <summary>
        /// Строка с картой и числом копий.
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        /// <param name="copies">Число копий карты.</param>
        public DeckCardEntry(string cardId, int copies)
        {
            this.cardId = cardId ?? string.Empty;
            this.copies = copies;
        }
    }
}
