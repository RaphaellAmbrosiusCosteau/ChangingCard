using System;
using System.Collections.Generic;
using System.Text;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Итог проверки идентификаторов карт: карты без Id, повторяющиеся Id и пустые ссылки в списке.
    /// </summary>
    public sealed class CardIdReport
    {
        private readonly List<CardDefinition> missingIds = new List<CardDefinition>();
        private readonly Dictionary<string, List<CardDefinition>> duplicates = new Dictionary<string, List<CardDefinition>>();

        /// <summary>Карты с пустым идентификатором.</summary>
        public IReadOnlyList<CardDefinition> MissingIds => missingIds;

        /// <summary>Идентификаторы, которые носят несколько разных карт, и эти карты.</summary>
        public IReadOnlyDictionary<string, List<CardDefinition>> Duplicates => duplicates;

        /// <summary>Число пустых ссылок в проверенном списке.</summary>
        public int NullEntries { get; private set; }

        /// <summary>Нет ли проблем.</summary>
        public bool IsValid => missingIds.Count == 0 && duplicates.Count == 0 && NullEntries == 0;

        /// <summary>
        /// Проверяет список карт. Одна и та же карта, встреченная дважды, дубликатом не считается.
        /// </summary>
        /// <param name="cards">Проверяемые карты.</param>
        public static CardIdReport Inspect(IEnumerable<CardDefinition> cards)
        {
            var report = new CardIdReport();
            var owners = new Dictionary<string, List<CardDefinition>>();
            foreach (CardDefinition card in cards)
            {
                if (card == null)
                {
                    report.NullEntries++;
                    continue;
                }

                if (string.IsNullOrEmpty(card.Id))
                {
                    if (!report.missingIds.Contains(card))
                    {
                        report.missingIds.Add(card);
                    }

                    continue;
                }

                if (!owners.TryGetValue(card.Id, out List<CardDefinition> list))
                {
                    owners[card.Id] = list = new List<CardDefinition>();
                }

                if (!list.Contains(card))
                {
                    list.Add(card);
                }
            }

            foreach (KeyValuePair<string, List<CardDefinition>> pair in owners)
            {
                if (pair.Value.Count > 1)
                {
                    report.duplicates[pair.Key] = pair.Value;
                }
            }

            return report;
        }

        /// <summary>
        /// Текст отчёта для консоли.
        /// </summary>
        /// <param name="describeCard">Как назвать карту (например, путь ассета); по умолчанию — имя объекта.</param>
        public string Describe(Func<CardDefinition, string> describeCard = null)
        {
            describeCard ??= card => card.name;
            if (IsValid)
            {
                return "Идентификаторы карт в порядке.";
            }

            var text = new StringBuilder("Проблемы с идентификаторами карт:");
            foreach (CardDefinition card in missingIds)
            {
                text.Append("\n• нет Id: ").Append(describeCard(card));
            }

            foreach (KeyValuePair<string, List<CardDefinition>> pair in duplicates)
            {
                text.Append("\n• Id «").Append(pair.Key).Append("» повторяется у:");
                foreach (CardDefinition card in pair.Value)
                {
                    text.Append(' ').Append(describeCard(card)).Append(';');
                }
            }

            if (NullEntries > 0)
            {
                text.Append("\n• пустых ссылок в списке: ").Append(NullEntries);
            }

            return text.ToString();
        }
    }
}
