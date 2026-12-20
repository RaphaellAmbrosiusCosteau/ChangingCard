using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Откуда взята личная колода при подготовке к бою.
    /// </summary>
    public enum DeckSource
    {
        /// <summary>Сохранённая колода игрока (возможно, очищенная от недопустимых строк).</summary>
        Saved = 0,

        /// <summary>Сохранённой колоды нет — взята стартовая колода.</summary>
        Starter = 1,

        /// <summary>Стартовая колода недоступна — колода собрана из открытых карт.</summary>
        Generated = 2
    }

    /// <summary>
    /// Колода для экрана подготовки и пояснения, что в ней пришлось исправить.
    /// </summary>
    public sealed class DeckResolution
    {
        /// <summary>Сохраняет выбранный состав колоды и пояснения к выбору.</summary>
        /// <param name="deck">Колода или её состав.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        /// <param name="notes">Сообщения о сделанном выборе и доступных заменах.</param>
        internal DeckResolution(DeckList deck, DeckSource source, List<string> notes)
        {
            Deck = deck;
            Source = source;
            Notes = notes;
        }

        /// <summary>Колода.</summary>
        public DeckList Deck { get; }

        /// <summary>Источник колоды.</summary>
        public DeckSource Source { get; }

        /// <summary>Что было исправлено (неизвестные и закрытые карты, лишние копии).</summary>
        public IReadOnlyList<string> Notes { get; }
    }

    /// <summary>
    /// Безопасно восстанавливает личную колоду из сохранения: убирает строки без Id, карты, которых нет в игре
    /// или которые не открыты, лишние копии и карты сверх максимума. Если от сохранённой колоды ничего не осталось,
    /// берёт стартовую колоду, а если и она недоступна — собирает колоду из открытых карт.
    /// Сохранение при этом не меняется: исправленный состав записывается, только когда игрок сохранит колоду.
    /// </summary>
    public static class PlayerDeckResolver
    {
        /// <summary>
        /// Определяет колоду для экрана подготовки.
        /// </summary>
        /// <param name="saved">Сохранённая колода (может быть пустой).</param>
        /// <param name="starter">Стартовая колода.</param>
        /// <param name="registry">Реестр всех карт.</param>
        /// <param name="collection">Коллекция игрока.</param>
        /// <param name="rules">Правила состава.</param>
        public static DeckResolution Resolve(DeckList saved, DeckList starter, CardRegistry registry, CardCollection collection, DeckRules rules)
        {
            var notes = new List<string>();
            DeckList cleaned = Sanitize(saved, registry, collection, rules, notes);
            if (cleaned.TotalCards > 0)
            {
                return new DeckResolution(cleaned, DeckSource.Saved, notes);
            }

            var starterNotes = new List<string>();
            DeckList cleanedStarter = Sanitize(starter, registry, collection, rules, starterNotes);
            if (new DeckValidator(rules, registry).Validate(cleanedStarter, collection).IsValid)
            {
                notes.Add("Сохранённой колоды нет — взята стартовая колода.");
                return new DeckResolution(cleanedStarter, DeckSource.Starter, notes);
            }

            notes.Add("Сохранённой колоды нет — колода собрана из открытых карт.");
            return new DeckResolution(BuildFromCollection(registry, collection, rules), DeckSource.Generated, notes);
        }

        /// <summary>
        /// Убирает из колоды всё, что нарушает правила по отдельным картам, и обрезает колоду до максимума.
        /// Слишком маленькую колоду не дополняет — это решает игрок.
        /// </summary>
        /// <param name="deck">Исходная колода (не меняется).</param>
        /// <param name="registry">Реестр всех карт.</param>
        /// <param name="collection">Коллекция игрока.</param>
        /// <param name="rules">Правила состава.</param>
        /// <param name="notes">Сюда добавляются пояснения об исправлениях.</param>
        public static DeckList Sanitize(DeckList deck, CardRegistry registry, CardCollection collection, DeckRules rules, List<string> notes)
        {
            var result = new DeckList();
            if (deck == null)
            {
                return result;
            }

            foreach (DeckCardEntry entry in deck.Entries)
            {
                string id = entry.cardId;
                CardDefinition card = registry.Find(id);
                if (string.IsNullOrEmpty(id))
                {
                    notes.Add("Убрана строка колоды без идентификатора карты.");
                    continue;
                }

                if (card == null)
                {
                    notes.Add($"Карты «{id}» нет в игре — она убрана из колоды.");
                    continue;
                }

                if (!collection.Contains(id))
                {
                    notes.Add($"Карта «{card.DisplayName}» не открыта — она убрана из колоды.");
                    continue;
                }

                if (entry.copies <= 0)
                {
                    notes.Add($"«{card.DisplayName}»: неверное число копий ({entry.copies}) — строка убрана.");
                    continue;
                }

                int copies = entry.copies;
                if (copies > rules.MaxCopiesPerCard)
                {
                    notes.Add($"«{card.DisplayName}»: оставлено {rules.MaxCopiesPerCard} копии из {copies}.");
                    copies = rules.MaxCopiesPerCard;
                }

                int room = rules.MaxDeckSize - result.TotalCards;
                if (room <= 0)
                {
                    notes.Add($"«{card.DisplayName}» не поместилась: в колоде уже {rules.MaxDeckSize} карт.");
                    continue;
                }

                if (copies > room)
                {
                    notes.Add($"«{card.DisplayName}»: поместилось {room} из {copies} — достигнут максимум {rules.MaxDeckSize} карт.");
                    copies = room;
                }

                result.Add(id, copies);
            }

            return result;
        }

        /// <summary>
        /// Колода из открытых карт: по порядку коллекции, по максимуму копий, пока не набран минимальный размер.
        /// Если открытых карт не хватает, колода получится меньше минимума.
        /// </summary>
        /// <param name="registry">Реестр известных идентификаторов карт.</param>
        /// <param name="collection">Коллекция открытых игроку карт.</param>
        /// <param name="rules">Правила выполнения игровой операции.</param>
        public static DeckList BuildFromCollection(CardRegistry registry, CardCollection collection, DeckRules rules)
        {
            var result = new DeckList();
            foreach (string id in collection.Ids)
            {
                if (result.TotalCards >= rules.MinDeckSize)
                {
                    break;
                }

                if (registry.Contains(id))
                {
                    result.Add(id, System.Math.Min(rules.MaxCopiesPerCard, rules.MinDeckSize - result.TotalCards));
                }
            }

            return result;
        }
    }
}
