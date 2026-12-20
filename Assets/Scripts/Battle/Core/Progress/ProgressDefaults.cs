using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Стартовое содержимое прогресса: начальная коллекция карт и личная колода, а также таблица выведенных из игры карт
    /// для переноса старых сохранений. Им заполняется новый прогресс и прогресс, перенесённый из старого формата сохранения;
    /// карты стартовой коллекции добавляются и в уже существующие сохранения.
    /// </summary>
    public sealed class ProgressDefaults
    {
        private readonly List<string> unlockedCardIds;
        private readonly List<RetiredCardId> retiredCards;

        /// <summary>
        /// Создаёт стартовое содержимое.
        /// </summary>
        /// <param name="unlockedCardIds">Карты начальной коллекции.</param>
        /// <param name="deck">Начальная личная колода.</param>
        /// <param name="retired">Выведенные из игры карты и их замены (может отсутствовать).</param>
        public ProgressDefaults(IEnumerable<string> unlockedCardIds, DeckList deck, IEnumerable<RetiredCardId> retired = null)
        {
            this.unlockedCardIds = new List<string>(unlockedCardIds ?? new string[0]);
            Deck = deck ?? new DeckList();
            retiredCards = new List<RetiredCardId>(retired ?? new RetiredCardId[0]);
        }

        /// <summary>Карты начальной коллекции.</summary>
        public IReadOnlyList<string> UnlockedCardIds => unlockedCardIds;

        /// <summary>Начальная личная колода.</summary>
        public DeckList Deck { get; }

        /// <summary>Выведенные из игры карты и их замены.</summary>
        public IReadOnlyList<RetiredCardId> RetiredCards => retiredCards;

        /// <summary>
        /// Можно ли заполнять им прогресс: коллекция и колода не пусты, у всех карт колоды есть Id.
        /// Неполные данные (например, ненастроенный ассет) не записываются в сохранение.
        /// </summary>
        public bool IsUsable
        {
            get
            {
                if (unlockedCardIds.Count == 0 || Deck.TotalCards == 0)
                {
                    return false;
                }

                foreach (DeckCardEntry entry in Deck.Entries)
                {
                    if (string.IsNullOrEmpty(entry.cardId))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>
        /// Стартовое содержимое из настройки боя: коллекция — карты шаблонных колод <see cref="BattleConfig.StarterDecks"/>,
        /// личная колода — стартовая колода игрока <see cref="BattleConfig.PlayerDeck"/>, таблица выведенных карт — из реестра.
        /// </summary>
        /// <param name="config">Настройка боя.</param>
        public static ProgressDefaults FromConfig(BattleConfig config)
        {
            return new ProgressDefaults(CardCollection.FromDecks(config.StarterDecks).Ids, DeckList.FromDefinition(config.PlayerDeck),
                                        config.CardCatalog != null ? config.CardCatalog.RetiredCards : null);
        }
    }
}
