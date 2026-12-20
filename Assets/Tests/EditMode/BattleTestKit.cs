using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Построение небольших боёв в памяти для проверки отдельных правил.
    /// Ассеты создаются через ScriptableObject.CreateInstance и уничтожаются в <see cref="Dispose"/>.
    /// </summary>
    internal sealed class BattleTestKit
    {
        private readonly List<Object> created = new List<Object>();
        private int cardCounter;

        /// <summary>Карта, которую босс никогда не может разыграть (стоимость выше максимума энергии).</summary>
        public CardDefinition Unplayable { get; }

        public BattleTestKit()
        {
            Unplayable = Card("Неиграбельная", 50, 1, 1);
        }

        public CardDefinition Card(string name, int cost, int attack, int health, CardAbility ability = CardAbility.None, int value = 0)
        {
            var card = Track(ScriptableObject.CreateInstance<CardDefinition>());
            card.Configure(name, "Тест", Faction.ItSpecialists, cost, attack, health, ability, value);
            card.AssignId($"test_card_{++cardCounter}");
            return card;
        }

        /// <summary>
        /// Карта без основной способности, но со способностями из данных.
        /// </summary>
        public CardDefinition CardWith(string name, int cost, int attack, int health, params CardAbilitySpec[] abilities)
        {
            CardDefinition card = Card(name, cost, attack, health);
            card.ConfigureAbilities(abilities);
            return card;
        }

        public DeckDefinition Deck(string name, params CardDefinition[] cards)
        {
            var deck = Track(ScriptableObject.CreateInstance<DeckDefinition>());
            var entries = new List<DeckDefinition.Entry>();
            foreach (CardDefinition card in cards)
            {
                entries.Add(new DeckDefinition.Entry(card, 2));
            }

            deck.Configure(name, Faction.ItSpecialists, entries);
            return deck;
        }

        public CardCatalog Catalog(params CardDefinition[] cards)
        {
            var catalog = Track(ScriptableObject.CreateInstance<CardCatalog>());
            catalog.Configure(cards);
            return catalog;
        }

        public ConsumableDefinition Consumable(ConsumableType type, int amount)
        {
            var item = Track(ScriptableObject.CreateInstance<ConsumableDefinition>());
            item.Configure(type.ToString(), "Тест", type, amount);
            return item;
        }

        public ActiveItemDefinition Item(string id, ActiveItemType type, int amount, int cooldown)
        {
            var item = Track(ScriptableObject.CreateInstance<ActiveItemDefinition>());
            item.Configure(id, id, "Тест", type, amount, 1, cooldown);
            return item;
        }

        public BattleConfig Config(DeckDefinition playerDeck, DeckDefinition bossDeck, ActiveItemDefinition reward = null, params ConsumableDefinition[] pool)
        {
            return Config(playerDeck, bossDeck, 0, reward, pool);
        }

        /// <summary>
        /// Босс для выбора противника; required — боссы, которых нужно победить, чтобы открыть этого.
        /// </summary>
        public BossDefinition Boss(string id, string name, DeckDefinition deck, ActiveItemDefinition reward, params BossDefinition[] required)
        {
            var boss = Track(ScriptableObject.CreateInstance<BossDefinition>());
            boss.Configure(id, name, "Тест", 25, deck, "Защита", "Тест", 0, 2, reward);
            boss.ConfigureMenu($"Описание {name}", "Saloon", required);
            return boss;
        }

        /// <summary>
        /// Тематический набор из существующих карт.
        /// </summary>
        public CardSetDefinition CardSet(string id, string name, params CardDefinition[] cards)
        {
            var set = Track(ScriptableObject.CreateInstance<CardSetDefinition>());
            set.Configure(id, name, $"Описание {name}", cards);
            return set;
        }

        /// <summary>
        /// Настройка боя; bossShield — сила способности босса (0 — способность ни на что не влияет).
        /// </summary>
        public BattleConfig Config(DeckDefinition playerDeck, DeckDefinition bossDeck, int bossShield, ActiveItemDefinition reward, params ConsumableDefinition[] pool)
        {
            var boss = Track(ScriptableObject.CreateInstance<BossDefinition>());
            boss.Configure("test_boss", "Босс", "Тест", 25, bossDeck, "Защита", "Тест", bossShield, 2, reward);
            var config = Track(ScriptableObject.CreateInstance<BattleConfig>());
            config.Configure(playerDeck, pool, boss, null, reward != null ? new[] { reward } : new ActiveItemDefinition[0]);
            return config;
        }

        /// <summary>
        /// Бой, где у игрока колода из 12 копий одной карты, а у босса — 12 карт, которые он никогда не может разыграть
        /// (щитов он тоже не ставит). После старта: в руке игрока 3 карты стартовой руки и 1 карта добора первого хода.
        /// </summary>
        public BattleEngine QuietBattle(CardDefinition playerCard, ActiveItemDefinition item = null, params ConsumableDefinition[] pool)
        {
            BattleConfig config = Config(Deck("A", Repeat(playerCard, 6)), Deck("Boss", Repeat(Unplayable, 6)), null, pool);
            var engine = new BattleEngine(config, item, 7);
            engine.StartBattle();
            engine.DrainEvents();
            return engine;
        }

        /// <summary>
        /// Бой как <see cref="QuietBattle"/>, но босс сражается фазами с указанным здоровьем (оформление по умолчанию).
        /// </summary>
        public BattleEngine PhasedBattle(CardDefinition playerCard, params int[] phaseHealths)
        {
            return PhasedBattle(playerCard, Phases(phaseHealths));
        }

        /// <summary>
        /// Бой как <see cref="QuietBattle"/>, но босс сражается указанными фазами.
        /// </summary>
        public BattleEngine PhasedBattle(CardDefinition playerCard, BossPhaseDefinition[] phases)
        {
            BattleConfig config = Config(Deck("A", Repeat(playerCard, 6)), Deck("Boss", Repeat(Unplayable, 6)));
            config.Boss.ConfigurePhases(phases);
            var engine = new BattleEngine(config, null, 7);
            engine.StartBattle();
            engine.DrainEvents();
            return engine;
        }

        /// <summary>
        /// Фазы босса с указанным здоровьем: «Фаза 1», «Фаза 2»…
        /// </summary>
        public static BossPhaseDefinition[] Phases(params int[] healths)
        {
            var phases = new BossPhaseDefinition[healths.Length];
            for (int i = 0; i < healths.Length; i++)
            {
                phases[i] = new BossPhaseDefinition($"Фаза {i + 1}", "Тест", healths[i]);
            }

            return phases;
        }

        /// <summary>
        /// Повторяет карту указанное число раз (для колод: каждая строка состава даёт две копии).
        /// </summary>
        public static CardDefinition[] Repeat(CardDefinition card, int times)
        {
            var cards = new CardDefinition[times];
            for (int i = 0; i < times; i++)
            {
                cards[i] = card;
            }

            return cards;
        }

        /// <summary>
        /// Ставит карту на поле напрямую (подготовка сценария теста).
        /// </summary>
        public static CardInstance PutOnBoard(BattleEngine engine, BattleSide side, CardDefinition definition, int lane, int placedRound = 0)
        {
            SideState state = engine.GetSide(side);
            var card = new CardInstance(1000 + lane + (side == BattleSide.Boss ? 100 : 0), definition, side)
            {
                Lane = lane,
                PlacedRound = placedRound
            };
            state.MutableLanes[lane] = card;
            return card;
        }

        /// <summary>
        /// Добавляет карту в руку напрямую, минуя колоду (подготовка сценария теста).
        /// </summary>
        public static CardInstance GiveToHand(BattleEngine engine, BattleSide side, CardDefinition definition)
        {
            SideState state = engine.GetSide(side);
            var card = new CardInstance(2000 + state.Hand.Count + (side == BattleSide.Boss ? 100 : 0), definition, side);
            state.MutableHand.Add(card);
            return card;
        }

        public void Dispose()
        {
            foreach (Object asset in created)
            {
                Object.DestroyImmediate(asset);
            }

            created.Clear();
        }

        private T Track<T>(T asset) where T : Object
        {
            created.Add(asset);
            return asset;
        }
    }
}
