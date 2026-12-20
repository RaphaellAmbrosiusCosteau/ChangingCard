using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Вид нарушения правил состава колоды.
    /// </summary>
    public enum DeckIssueKind
    {
        /// <summary>Карт меньше минимума.</summary>
        TooFewCards = 0,

        /// <summary>Карт больше максимума.</summary>
        TooManyCards = 1,

        /// <summary>Копий одной карты больше лимита.</summary>
        TooManyCopies = 2,

        /// <summary>Число копий в строке не положительное.</summary>
        InvalidCopies = 3,

        /// <summary>Строка без идентификатора карты.</summary>
        MissingCardId = 4,

        /// <summary>Карты с таким идентификатором нет в реестре.</summary>
        UnknownCard = 5,

        /// <summary>Карта не открыта в коллекции игрока.</summary>
        NotInCollection = 6
    }

    /// <summary>
    /// Одно нарушение правил состава колоды.
    /// </summary>
    public sealed class DeckIssue
    {
        /// <summary>Фиксирует причину нарушения правил колоды.</summary>
        /// <param name="kind">Тип действия или объекта, определяющий его обработку.</param>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        /// <param name="actual">Фактическое значение проверяемого ограничения.</param>
        /// <param name="limit">Применяемый верхний или нижний предел.</param>
        /// <param name="message">Текст сообщения.</param>
        internal DeckIssue(DeckIssueKind kind, string cardId, int actual, int limit, string message)
        {
            Kind = kind;
            CardId = cardId;
            Actual = actual;
            Limit = limit;
            Message = message;
        }

        /// <summary>Вид нарушения.</summary>
        public DeckIssueKind Kind { get; }

        /// <summary>Карта, к которой относится нарушение (пусто — ко всей колоде).</summary>
        public string CardId { get; }

        /// <summary>Фактическое значение (число карт или копий).</summary>
        public int Actual { get; }

        /// <summary>Нарушенный предел (0, если предела нет).</summary>
        public int Limit { get; }

        /// <summary>Описание для игрока или журнала.</summary>
        public string Message { get; }
    }

    /// <summary>
    /// Итог проверки колоды.
    /// </summary>
    public sealed class DeckValidationResult
    {
        private readonly List<DeckIssue> issues = new List<DeckIssue>();

        /// <summary>Создаёт результат проверки с посчитанным размером колоды.</summary>
        /// <param name="totalCards">Итоговое количество карт.</param>
        internal DeckValidationResult(int totalCards)
        {
            TotalCards = totalCards;
        }

        /// <summary>Всего карт в колоде.</summary>
        public int TotalCards { get; }

        /// <summary>Нарушения; пусто — колода допустима.</summary>
        public IReadOnlyList<DeckIssue> Issues => issues;

        /// <summary>Допустима ли колода.</summary>
        public bool IsValid => issues.Count == 0;

        /// <summary>
        /// Есть ли нарушение указанного вида.
        /// </summary>
        /// <param name="kind">Тип действия или объекта, определяющий его обработку.</param>
        public bool Has(DeckIssueKind kind)
        {
            foreach (DeckIssue issue in issues)
            {
                if (issue.Kind == kind)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Добавляет нарушение в результат проверки колоды.</summary>
        /// <param name="kind">Тип действия или объекта, определяющий его обработку.</param>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        /// <param name="actual">Фактическое значение проверяемого ограничения.</param>
        /// <param name="limit">Применяемый верхний или нижний предел.</param>
        /// <param name="message">Текст сообщения.</param>
        internal void Add(DeckIssueKind kind, string cardId, int actual, int limit, string message)
        {
            issues.Add(new DeckIssue(kind, cardId, actual, limit, message));
        }
    }

    /// <summary>
    /// Проверяет состав личной колоды: размер, лимит копий, существование карт и их наличие в коллекции игрока.
    /// Не зависит от интерфейса; пределы берутся из <see cref="DeckRules"/>.
    /// </summary>
    public sealed class DeckValidator
    {
        private readonly DeckRules rules;
        private readonly CardRegistry registry;

        /// <summary>
        /// Создаёт проверку.
        /// </summary>
        /// <param name="rules">Правила состава.</param>
        /// <param name="registry">Реестр всех карт игры.</param>
        public DeckValidator(DeckRules rules, CardRegistry registry)
        {
            this.rules = rules;
            this.registry = registry;
        }

        /// <summary>
        /// Проверяет колоду.
        /// </summary>
        /// <param name="deck">Личная колода.</param>
        /// <param name="collection">Коллекция игрока.</param>
        public DeckValidationResult Validate(DeckList deck, CardCollection collection)
        {
            var result = new DeckValidationResult(deck.TotalCards);
            if (deck.TotalCards < rules.MinDeckSize)
            {
                result.Add(DeckIssueKind.TooFewCards, string.Empty, deck.TotalCards, rules.MinDeckSize,
                           $"В колоде {deck.TotalCards} карт — нужно не меньше {rules.MinDeckSize}.");
            }
            else if (deck.TotalCards > rules.MaxDeckSize)
            {
                result.Add(DeckIssueKind.TooManyCards, string.Empty, deck.TotalCards, rules.MaxDeckSize,
                           $"В колоде {deck.TotalCards} карт — можно не больше {rules.MaxDeckSize}.");
            }

            foreach (DeckCardEntry entry in deck.Entries)
            {
                CheckEntry(entry, collection, result);
            }

            return result;
        }

        /// <summary>Проверяет карту колоды по коллекции игрока и правилам ограничений.</summary>
        /// <param name="entry">Запись обрабатываемого списка.</param>
        /// <param name="collection">Коллекция открытых игроку карт.</param>
        /// <param name="result">Накапливаемый или возвращаемый результат операции.</param>
        private void CheckEntry(DeckCardEntry entry, CardCollection collection, DeckValidationResult result)
        {
            string id = entry.cardId;
            if (string.IsNullOrEmpty(id))
            {
                result.Add(DeckIssueKind.MissingCardId, string.Empty, entry.copies, 0, "Строка колоды без идентификатора карты.");
                return;
            }

            if (entry.copies <= 0)
            {
                result.Add(DeckIssueKind.InvalidCopies, id, entry.copies, 1, $"«{id}»: число копий должно быть больше нуля (сейчас {entry.copies}).");
            }
            else if (entry.copies > rules.MaxCopiesPerCard)
            {
                result.Add(DeckIssueKind.TooManyCopies, id, entry.copies, rules.MaxCopiesPerCard,
                           $"«{id}»: {entry.copies} копий — можно не больше {rules.MaxCopiesPerCard}.");
            }

            CardDefinition card = registry.Find(id);
            if (card == null)
            {
                result.Add(DeckIssueKind.UnknownCard, id, entry.copies, 0, $"Карты «{id}» нет в реестре карт.");
            }
            else if (!collection.Contains(id))
            {
                result.Add(DeckIssueKind.NotInCollection, id, entry.copies, 0, $"Карта «{card.DisplayName}» ({id}) ещё не открыта.");
            }
        }
    }
}
