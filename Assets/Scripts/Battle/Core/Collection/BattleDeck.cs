using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Колода, подготовленная для боя: развёрнутый список определений карт с учётом копий, название и фракция
    /// для оформления стопки на столе. Из неё бой строит конечную колоду добора (<see cref="DeckPile"/>).
    /// Личная колода игрока попадает в бой только через <see cref="TryCreate"/> — после проверки правил состава.
    /// </summary>
    public sealed class BattleDeck
    {
        /// <summary>Название личной колоды игрока на столе.</summary>
        public const string PersonalTitle = "Ваша колода";

        private readonly List<CardDefinition> cards;

        /// <summary>
        /// Создаёт колоду для боя.
        /// </summary>
        /// <param name="title">Название на столе.</param>
        /// <param name="faction">Фракция для оформления стопки.</param>
        /// <param name="cards">Карты с учётом копий (пустые ссылки пропускаются).</param>
        public BattleDeck(string title, Faction faction, IEnumerable<CardDefinition> cards)
        {
            Title = string.IsNullOrEmpty(title) ? "?" : title;
            Faction = faction;
            this.cards = new List<CardDefinition>();
            if (cards == null)
            {
                return;
            }

            foreach (CardDefinition card in cards)
            {
                if (card != null)
                {
                    this.cards.Add(card);
                }
            }
        }

        /// <summary>Название на столе.</summary>
        public string Title { get; }

        /// <summary>Фракция для оформления стопки (только внешний вид).</summary>
        public Faction Faction { get; }

        /// <summary>Карты с учётом копий.</summary>
        public IReadOnlyList<CardDefinition> Cards => cards;

        /// <summary>
        /// Колода для боя из шаблонной колоды (колода босса, колода по умолчанию в тестах и настройке).
        /// </summary>
        /// <param name="deck">Колода или её состав.</param>
        public static BattleDeck FromDefinition(DeckDefinition deck)
        {
            return deck != null ? new BattleDeck(deck.DisplayName, deck.Faction, deck.ExpandCards()) : new BattleDeck("?", Faction.ItSpecialists, null);
        }

        /// <summary>
        /// Готовит личную колоду к бою: проверяет её правилами состава и, если она допустима, разворачивает в список карт.
        /// </summary>
        /// <param name="deck">Личная колода.</param>
        /// <param name="registry">Реестр всех карт.</param>
        /// <param name="collection">Коллекция игрока.</param>
        /// <param name="rules">Правила состава.</param>
        /// <param name="result">Колода для боя или null.</param>
        /// <param name="validation">Итог проверки (причины отказа).</param>
        /// <returns>True, если колода допустима.</returns>
        public static bool TryCreate(DeckList deck, CardRegistry registry, CardCollection collection, DeckRules rules,
                                     out BattleDeck result, out DeckValidationResult validation)
        {
            validation = new DeckValidator(rules, registry).Validate(deck, collection);
            if (!validation.IsValid)
            {
                result = null;
                return false;
            }

            List<CardDefinition> expanded = deck.ExpandCards(registry);
            result = new BattleDeck(PersonalTitle, MostCommonFaction(expanded), expanded);
            return true;
        }

        /// <summary>Выбирает преобладающую фракцию в развёрнутом списке колоды.</summary>
        /// <param name="expanded">Список карт с учётом каждой копии.</param>
        private static Faction MostCommonFaction(List<CardDefinition> expanded)
        {
            var counts = new Dictionary<Faction, int>();
            Faction best = expanded.Count > 0 ? expanded[0].Faction : Faction.ItSpecialists;
            int bestCount = 0;
            foreach (CardDefinition card in expanded)
            {
                counts.TryGetValue(card.Faction, out int count);
                counts[card.Faction] = ++count;
                if (count > bestCount)
                {
                    best = card.Faction;
                    bestCount = count;
                }
            }

            return best;
        }
    }
}
