using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Всё, с чем начинается бой, по сохранённому прогрессу: выбранный противник (<see cref="BossRoster"/>),
    /// личная колода, проверенная правилами (<see cref="PlayerDeckResolver"/> и <see cref="BattleDeck.TryCreate"/>),
    /// и выбранный активный предмет (<see cref="ActiveItemLoadout"/>).
    /// Главное меню по нему решает, можно ли начинать бой, а сцена боя создаёт по нему <see cref="BattleEngine"/>,
    /// поэтому обе стороны видят одни и те же данные.
    /// </summary>
    public sealed class BattleSetup
    {
        private readonly BattleConfig config;
        private readonly List<string> notes;

        /// <summary>Фиксирует проверенную конфигурацию следующего боя.</summary>
        /// <param name="config">Настройка боя.</param>
        /// <param name="boss">Определение противника.</param>
        /// <param name="item">Определение предмета.</param>
        /// <param name="deck">Колода или её состав.</param>
        /// <param name="deckSize">Количество карт в колоде.</param>
        /// <param name="deckProblem">Причина, по которой колода не прошла проверку.</param>
        /// <param name="notes">Сообщения о сделанном выборе и доступных заменах.</param>
        private BattleSetup(BattleConfig config, BossDefinition boss, ActiveItemDefinition item, BattleDeck deck, int deckSize, string deckProblem, List<string> notes)
        {
            this.config = config;
            Boss = boss;
            Item = item;
            Deck = deck;
            DeckSize = deckSize;
            DeckProblem = deckProblem;
            this.notes = notes;
        }

        /// <summary>Противник.</summary>
        public BossDefinition Boss { get; }

        /// <summary>Активный предмет игрока (может быть null, если предметов нет).</summary>
        public ActiveItemDefinition Item { get; }

        /// <summary>Личная колода для боя; null — сохранённая колода не проходит проверку (<see cref="DeckProblem"/>).</summary>
        public BattleDeck Deck { get; }

        /// <summary>Сколько карт в личной колоде (после очистки от недопустимых строк).</summary>
        public int DeckSize { get; }

        /// <summary>Почему колоду нельзя взять в бой (null — колода готова).</summary>
        public string DeckProblem { get; }

        /// <summary>Что пришлось исправить при чтении сохранённой колоды.</summary>
        public IReadOnlyList<string> Notes => notes;

        /// <summary>Можно ли начинать бой: есть противник и колода готова.</summary>
        public bool IsReady => Boss != null && Deck != null;

        /// <summary>
        /// Определяет противника, колоду и предмет по настройке и прогрессу. Прогресс не изменяется.
        /// </summary>
        /// <param name="config">Настройка боя.</param>
        /// <param name="progress">Хранилище или данные прогресса игрока.</param>
        public static BattleSetup Resolve(BattleConfig config, ProgressStore progress)
        {
            BossDefinition boss = new BossRoster(config, progress).Selected;
            ActiveItemDefinition item = new ActiveItemLoadout(config, progress).Equipped;
            var notes = new List<string>();
            if (config.CardCatalog == null)
            {
                return new BattleSetup(config, boss, item, null, 0, "Реестр карт не настроен", notes);
            }

            CardRegistry registry = config.CardCatalog.CreateRegistry();
            CardCollection collection = progress.CreateCollection();
            DeckRules rules = config.DeckRules;
            DeckResolution resolution = PlayerDeckResolver.Resolve(progress.CreateDeck(), DeckList.FromDefinition(config.PlayerDeck), registry, collection, rules);
            notes.AddRange(resolution.Notes);

            BattleDeck.TryCreate(resolution.Deck, registry, collection, rules, out BattleDeck deck, out DeckValidationResult validation);
            string problem = deck == null ? (validation.Issues.Count > 0 ? validation.Issues[0].Message : "Колода не прошла проверку") : null;
            return new BattleSetup(config, boss, item, deck, resolution.Deck.TotalCards, problem, notes);
        }

        /// <summary>
        /// Создаёт бой с этим противником, колодой и предметом.
        /// </summary>
        /// <param name="seed">Зерно случайности.</param>
        /// <param name="fallbackDeck">Колода на случай, если личная не готова (null — колода по умолчанию настройки).</param>
        public BattleEngine CreateEngine(int seed, BattleDeck fallbackDeck = null)
        {
            return new BattleEngine(config, Item, seed, Deck ?? fallbackDeck, Boss);
        }
    }
}
