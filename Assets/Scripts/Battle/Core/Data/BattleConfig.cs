using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Настройка боя: правила, колода игрока, пул расходников, боссы и активные предметы,
    /// а также данные коллекции: реестр карт, тематические наборы, начальные колоды и правила состава личной колоды.
    /// Главная точка балансировки — меняется в Inspector без изменения кода.
    /// </summary>
    [CreateAssetMenu(fileName = "BattleConfig", menuName = "ChangingCard/Battle/Battle Config")]
    public sealed class BattleConfig : ScriptableObject
    {
        [Tooltip("Числовые правила боя.")]
        [SerializeField] private BattleRules rules = new BattleRules();

        [Tooltip("Стартовая колода игрока (смешанная, из карт обеих стартовых фракций): личная колода нового игрока и запасная, если сохранённой нет. В бой идёт личная колода, собранная перед боем.")]
        [SerializeField] private DeckDefinition playerDeck;

        [Tooltip("Расходуемые предметы, из которых случайно выбираются варианты раунда.")]
        [SerializeField] private List<ConsumableDefinition> consumablePool = new List<ConsumableDefinition>();

        [Tooltip("Босс по умолчанию: выбран у нового игрока и используется, если выбранный босс недоступен.")]
        [SerializeField] private BossDefinition boss;

        [Tooltip("Все боссы в порядке показа при выборе противника. Пусто — только босс по умолчанию.")]
        [SerializeField] private List<BossDefinition> bosses = new List<BossDefinition>();

        [Tooltip("Активный предмет, доступный игроку с самого начала.")]
        [SerializeField] private ActiveItemDefinition defaultActiveItem;

        [Tooltip("Все активные предметы, которые могут быть открыты (для восстановления по сохранённому Id).")]
        [SerializeField] private List<ActiveItemDefinition> activeItems = new List<ActiveItemDefinition>();

        [Header("Collection")]
        [Tooltip("Реестр всех карт игры (для восстановления коллекции и колоды по сохранённым Id).")]
        [SerializeField] private CardCatalog cardCatalog;

        [Tooltip("Тематические наборы карт в порядке показа. Наборы из наград боссов входят всегда, даже если их здесь нет.")]
        [SerializeField] private List<CardSetDefinition> cardSets = new List<CardSetDefinition>();

        [Tooltip("Шаблонные колоды, карты которых открыты у нового игрока (начальная коллекция: все карты стартовых фракций). Это не обязательные колоды — карты смешиваются свободно.")]
        [SerializeField] private List<DeckDefinition> starterDecks = new List<DeckDefinition>();

        [Tooltip("Правила состава личной колоды.")]
        [SerializeField] private DeckRules deckRules = new DeckRules();

        /// <summary>Правила.</summary>
        public BattleRules Rules => rules;

        /// <summary>Стартовая колода игрока (колода по умолчанию для боя без подготовленной колоды).</summary>
        public DeckDefinition PlayerDeck => playerDeck;

        /// <summary>Пул расходников.</summary>
        public IReadOnlyList<ConsumableDefinition> ConsumablePool => consumablePool;

        /// <summary>Босс по умолчанию.</summary>
        public BossDefinition Boss => boss;

        /// <summary>
        /// Все боссы в порядке показа (без пустых ссылок и повторов); босс по умолчанию входит всегда.
        /// </summary>
        public IReadOnlyList<BossDefinition> Bosses
        {
            get
            {
                var result = new List<BossDefinition>();
                foreach (BossDefinition candidate in bosses)
                {
                    if (candidate != null && !result.Contains(candidate))
                    {
                        result.Add(candidate);
                    }
                }

                if (boss != null && !result.Contains(boss))
                {
                    result.Insert(0, boss);
                }

                return result;
            }
        }

        /// <summary>Стартовый активный предмет.</summary>
        public ActiveItemDefinition DefaultActiveItem => defaultActiveItem;

        /// <summary>Все известные активные предметы.</summary>
        public IReadOnlyList<ActiveItemDefinition> ActiveItems => activeItems;

        /// <summary>Реестр всех карт.</summary>
        public CardCatalog CardCatalog => cardCatalog;

        /// <summary>
        /// Все тематические наборы (без пустых ссылок и повторов): сначала перечисленные в настройке,
        /// затем наборы из наград боссов, которых в списке нет.
        /// </summary>
        public IReadOnlyList<CardSetDefinition> CardSets
        {
            get
            {
                var result = new List<CardSetDefinition>();
                foreach (CardSetDefinition set in cardSets)
                {
                    if (set != null && !result.Contains(set))
                    {
                        result.Add(set);
                    }
                }

                foreach (BossDefinition candidate in Bosses)
                {
                    CardSetDefinition set = candidate.RewardCardSet;
                    if (set != null && !result.Contains(set))
                    {
                        result.Add(set);
                    }
                }

                return result;
            }
        }

        /// <summary>Шаблонные колоды начальной коллекции.</summary>
        public IReadOnlyList<DeckDefinition> StarterDecks => starterDecks;

        /// <summary>Правила состава личной колоды.</summary>
        public DeckRules DeckRules => deckRules;

        /// <summary>
        /// Находит активный предмет по идентификатору.
        /// </summary>
        /// <param name="itemId">Идентификатор предмета.</param>
        /// <returns>Предмет или null.</returns>
        public ActiveItemDefinition FindActiveItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return null;
            }

            foreach (ActiveItemDefinition item in activeItems)
            {
                if (item != null && item.Id == itemId)
                {
                    return item;
                }
            }

            return defaultActiveItem != null && defaultActiveItem.Id == itemId ? defaultActiveItem : null;
        }

        /// <summary>
        /// Находит босса по идентификатору.
        /// </summary>
        /// <param name="bossId">Идентификатор босса.</param>
        /// <returns>Босс или null.</returns>
        public BossDefinition FindBoss(string bossId)
        {
            if (string.IsNullOrEmpty(bossId))
            {
                return null;
            }

            foreach (BossDefinition candidate in Bosses)
            {
                if (candidate.Id == bossId)
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>
        /// Находит тематический набор по идентификатору.
        /// </summary>
        /// <param name="setId">Идентификатор набора.</param>
        /// <returns>Набор или null.</returns>
        public CardSetDefinition FindCardSet(string setId)
        {
            if (string.IsNullOrEmpty(setId))
            {
                return null;
            }

            foreach (CardSetDefinition set in CardSets)
            {
                if (set.Id == setId)
                {
                    return set;
                }
            }

            return null;
        }

        /// <summary>
        /// Находит босса, в награду за которого открывается набор (первого по списку боссов).
        /// </summary>
        /// <returns>Босс или null, если набор не входит ни в одну награду.</returns>
        /// <param name="set">Тематический набор карт.</param>
        public BossDefinition FindRewardGiver(CardSetDefinition set)
        {
            if (set == null)
            {
                return null;
            }

            foreach (BossDefinition candidate in Bosses)
            {
                if (candidate.RewardCardSet == set)
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>
        /// Задаёт содержимое настройки. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="deck">Колода или её состав.</param>
        /// <param name="consumables">Доступные расходуемые предметы.</param>
        /// <param name="newBoss">Определение противника.</param>
        /// <param name="newDefaultItem">Новый стартовый активный предмет.</param>
        /// <param name="items">Предметы, участвующие в операции.</param>
        public void Configure(DeckDefinition deck, IEnumerable<ConsumableDefinition> consumables, BossDefinition newBoss,
                              ActiveItemDefinition newDefaultItem, IEnumerable<ActiveItemDefinition> items)
        {
            playerDeck = deck;
            consumablePool = new List<ConsumableDefinition>(consumables);
            boss = newBoss;
            defaultActiveItem = newDefaultItem;
            activeItems = new List<ActiveItemDefinition>(items);
        }

        /// <summary>
        /// Задаёт список боссов для выбора противника. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="allBosses">Полный список настроенных противников.</param>
        public void ConfigureBosses(IEnumerable<BossDefinition> allBosses)
        {
            bosses = new List<BossDefinition>(allBosses);
        }

        /// <summary>
        /// Задаёт список тематических наборов. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="sets">Тематические наборы карт.</param>
        public void ConfigureCardSets(IEnumerable<CardSetDefinition> sets)
        {
            cardSets = new List<CardSetDefinition>(sets);
        }

        /// <summary>
        /// Задаёт стартовую колоду игрока. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="deck">Колода или её состав.</param>
        public void ConfigurePlayerDeck(DeckDefinition deck)
        {
            playerDeck = deck;
        }

        /// <summary>
        /// Задаёт данные коллекции. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="catalog">Каталог определений карт.</param>
        /// <param name="decks">Подготовленные определения колод.</param>
        public void ConfigureCollection(CardCatalog catalog, IEnumerable<DeckDefinition> decks)
        {
            cardCatalog = catalog;
            starterDecks = new List<DeckDefinition>(decks);
        }
    }
}
