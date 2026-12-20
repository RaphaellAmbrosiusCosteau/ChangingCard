using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Награды боссов без сцены: первая победа открывает тематический набор (его карты попадают в коллекцию и редактор колоды)
    /// и уникальный предмет, повторная ничего не дублирует, выбранный предмет не меняется, всё переживает перезапуск,
    /// старые сохранения получают награды уже побеждённых боссов, некорректные идентификаторы не ломают загрузку.
    /// Каждый тест пишет сохранение во временную папку; настоящее сохранение игры не затрагивается.
    /// </summary>
    public sealed class BossRewardTests
    {
        private BattleTestKit kit;
        private string directory;
        private string path;
        private CardDefinition[] cards;
        private CardDefinition[] saloonCards;
        private CardDefinition trainCard;
        private CardSetDefinition saloonSet;
        private CardSetDefinition trainSet;
        private ActiveItemDefinition whetstone;
        private ActiveItemDefinition cover;
        private ActiveItemDefinition spur;
        private BossDefinition first;
        private BossDefinition second;
        private BattleConfig config;

        [SetUp]
        public void SetUp()
        {
            kit = new BattleTestKit();
            directory = Path.Combine(Path.GetTempPath(), "changingcard_reward_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, ProgressStore.DefaultFileName);

            cards = Enumerable.Range(0, 6).Select(index => kit.Card($"Карта {index}", 1 + index % 3, 1, 2)).ToArray();
            saloonCards = Enumerable.Range(0, 3).Select(index => kit.Card($"Завсегдатай {index}", 2, 2, 2)).ToArray();
            trainCard = kit.Card("Проводник", 3, 3, 3);
            whetstone = kit.Item("whetstone", ActiveItemType.Whetstone, 1, 2);
            cover = kit.Item("cover", ActiveItemType.SaloonCover, 2, 2);
            spur = kit.Item("spur", ActiveItemType.Whetstone, 2, 3);

            // Набор босса ссылается на те же определения карт, что и его колода: копий карт нет.
            DeckDefinition saloonDeck = kit.Deck("Салун", saloonCards);
            saloonSet = kit.CardSet("saloon_set", "Салун", saloonCards);
            trainSet = kit.CardSet("train_set", "Поезд", trainCard);
            first = kit.Boss("boss_first", "Первый", saloonDeck, null);
            first.ConfigureReward("first_reward", saloonSet, cover, "Награда первого");
            second = kit.Boss("boss_second", "Второй", kit.Deck("Поезд", trainCard), null, first);
            second.ConfigureReward("second_reward", trainSet, spur, "Награда второго");

            DeckDefinition starter = kit.Deck("Стартовая", cards);
            config = kit.Config(starter, saloonDeck);
            config.Configure(starter, new ConsumableDefinition[0], first, whetstone, new[] { whetstone, cover, spur });
            config.ConfigureBosses(new[] { first, second });
            config.ConfigureCollection(kit.Catalog(cards.Concat(saloonCards).Concat(new[] { trainCard }).ToArray()), new[] { starter });
        }

        [TearDown]
        public void TearDown()
        {
            kit.Dispose();
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }

        // ---------------------------------------------------------------- Данные

        [Test]
        public void Config_ListsRewardSets_FindsThemById_AndKnowsTheirBoss()
        {
            CollectionAssert.AreEqual(new[] { saloonSet, trainSet }, config.CardSets.ToArray(), "Наборы наград входят в список без отдельной настройки");
            Assert.AreSame(trainSet, config.FindCardSet("train_set"));
            Assert.IsNull(config.FindCardSet("no_such_set"));
            Assert.IsNull(config.FindCardSet(null));
            Assert.AreSame(first, config.FindRewardGiver(saloonSet));
            Assert.AreSame(second, config.FindRewardGiver(trainSet));
            Assert.IsTrue(saloonSet.Cards.All(card => first.Deck.ExpandCards().Contains(card)), "Набор ссылается на карты колоды босса");

            var boss = kit.Boss("plain", "Без Id награды", first.Deck, cover);
            Assert.AreEqual("plain.reward", boss.RewardId, "Пустой Id награды заменяется Id босса");
        }

        // ---------------------------------------------------------------- Первая победа

        [Test]
        public void FirstVictory_UnlocksCardSet_AndAllItsCardsAppearInCollectionAndDeckEditor()
        {
            ProgressStore store = NewStore();
            BossRewardGrant grant = new BossRewards(config, store).RecordVictory(first);

            Assert.IsTrue(grant.IsFirstVictory && grant.IsNewReward && grant.ShowsRewardScreen);
            Assert.AreSame(saloonSet, grant.CardSet);
            Assert.IsTrue(grant.CardSetUnlocked);
            CollectionAssert.AreEqual(saloonCards, grant.NewCards.ToArray());
            Assert.AreEqual("Награда первого", grant.Description);
            Assert.IsTrue(store.IsCardSetUnlocked(saloonSet.Id));

            CardCollection collection = store.CreateCollection();
            DeckEditor editor = Editor(store);
            foreach (CardDefinition card in saloonCards)
            {
                Assert.IsTrue(collection.Contains(card.Id), card.DisplayName);
                Assert.AreEqual(DeckCardStatus.NotInDeck, editor.StatusOf(card.Id), card.DisplayName);
                Assert.IsTrue(editor.Add(card.Id).Success, "Карту набора можно взять в колоду");
            }

            CardSetOption option = new CardSetLibrary(config, store).Of(saloonCards[0]);
            Assert.AreSame(saloonSet, option.Set);
            Assert.IsTrue(option.IsUnlocked);
            Assert.AreEqual(string.Empty, option.UnlockHint);
        }

        [Test]
        public void FirstVictory_UnlocksUniqueItem_WhichAppearsInItemChoice()
        {
            ProgressStore store = NewStore();
            Assert.IsFalse(new ActiveItemLoadout(config, store).Options.Single(option => option.Item == cover).IsUnlocked);

            BossRewardGrant grant = new BossRewards(config, store).RecordVictory(first);

            Assert.AreSame(cover, grant.Item);
            Assert.IsTrue(grant.ItemUnlocked);
            Assert.IsTrue(store.IsUnlocked(cover.Id));
            var loadout = new ActiveItemLoadout(config, store);
            Assert.IsTrue(loadout.Options.Single(option => option.Item == cover).IsUnlocked, "Предмет появился в выборе");
            Assert.IsTrue(loadout.CanEquip(cover.Id).Success);
            Assert.IsFalse(loadout.Options.Single(option => option.Item == spur).IsUnlocked, "Предмет другого босса закрыт");
        }

        [Test]
        public void Victory_DoesNotChangeChosenItem()
        {
            ProgressStore store = NewStore();
            var rewards = new BossRewards(config, store);
            rewards.RecordVictory(first);
            Assert.AreSame(whetstone, new ActiveItemLoadout(config, store).Equipped, "Новый предмет не надевается сам");

            Assert.IsTrue(new ActiveItemLoadout(config, store).Equip(cover.Id).Success);
            BossRewardGrant grant = rewards.RecordVictory(second);

            Assert.IsTrue(grant.ItemUnlocked);
            Assert.AreSame(cover, new ActiveItemLoadout(config, NewStore()).Equipped, "Выбранный ранее предмет остался");
            Assert.AreEqual(cover.Id, NewStore().Data.equippedItemId);
        }

        // ---------------------------------------------------------------- Повторная победа

        [Test]
        public void RepeatVictory_GrantsNothing_AndDuplicatesNothing()
        {
            ProgressStore store = NewStore();
            var rewards = new BossRewards(config, store);
            rewards.RecordVictory(first);
            string[] cardsBefore = store.Data.unlockedCardIds.ToArray();

            BossRewardGrant repeat = rewards.RecordVictory(first);

            Assert.IsFalse(repeat.IsFirstVictory);
            Assert.IsFalse(repeat.IsNewReward);
            Assert.IsFalse(repeat.ShowsRewardScreen, "Экрана новой награды нет");
            Assert.IsFalse(repeat.HasChanges);
            Assert.IsNull(repeat.CardSet);
            Assert.IsNull(repeat.Item);
            CollectionAssert.IsEmpty(repeat.NewCards);
            Assert.IsTrue(rewards.IsClaimed(first));

            BattleProgressData data = NewStore().Data;
            Assert.AreEqual(2, data.wins);
            CollectionAssert.AreEqual(cardsBefore, data.unlockedCardIds);
            CollectionAssert.AreEqual(new[] { first.Id }, data.defeatedBossIds);
            CollectionAssert.AreEqual(new[] { saloonSet.Id }, data.unlockedCardSetIds);
            CollectionAssert.AreEqual(new[] { cover.Id }, data.unlockedItemIds);
            CollectionAssert.AreEqual(new[] { first.RewardId }, data.claimedRewardIds);
        }

        // ---------------------------------------------------------------- Закрытый контент

        [Test]
        public void LockedSetCards_AreNotInAvailableCollection_AndShowTheirCondition()
        {
            ProgressStore store = NewStore();
            AssertLocked(store, saloonCards);
            AssertLocked(store, trainCard);
            Assert.IsFalse(new CardSetLibrary(config, store).Options.Any(option => option.IsUnlocked));

            new BossRewards(config, store).RecordVictory(first);

            AssertLocked(NewStore(), trainCard);
            CardSetOption train = new CardSetLibrary(config, store).Of(trainCard);
            Assert.IsFalse(train.IsUnlocked);
            Assert.AreSame(second, train.Giver);
            StringAssert.Contains("Второй", train.UnlockHint);
            Assert.IsNull(new CardSetLibrary(config, store).Of(cards[0]), "Стартовая карта не входит в наборы");
        }

        // ---------------------------------------------------------------- Перезапуск и старые сохранения

        [Test]
        public void Rewards_SurviveRestart_AndAreNotGrantedAgain()
        {
            new BossRewards(config, NewStore()).RecordVictory(first);

            ProgressStore reloaded = NewStore();
            Assert.AreEqual(ProgressLoadStatus.Loaded, reloaded.LoadStatus);
            Assert.IsTrue(reloaded.IsBossDefeated(first.Id));
            Assert.IsTrue(reloaded.IsCardSetUnlocked(saloonSet.Id));
            Assert.IsTrue(reloaded.IsUnlocked(cover.Id));
            Assert.IsTrue(reloaded.IsRewardClaimed(first.RewardId));
            Assert.IsTrue(saloonCards.All(card => reloaded.CreateCollection().Contains(card.Id)));
            CollectionAssert.IsEmpty(new BossRewards(config, reloaded).RestoreEarned(), "После перезапуска восстанавливать нечего");

            BossRewardGrant again = new BossRewards(config, reloaded).RecordVictory(first);
            Assert.IsFalse(again.ShowsRewardScreen);
        }

        [Test]
        public void LegacySave_WithDefeatedBoss_GetsItsRewardSilently_AndKeepsProgress()
        {
            File.WriteAllText(path, "{\"unlockedItemIds\": [\"cover\"], \"defeatedBossIds\": [\"boss_first\"], \"equippedItemId\": \"cover\", \"wins\": 4, \"losses\": 2}");
            var store = new ProgressStore(path);
            Assert.AreEqual(ProgressLoadStatus.Migrated, store.Load(ProgressDefaults.FromConfig(config)));

            var rewards = new BossRewards(config, store);
            BossRewardGrant restored = rewards.RestoreEarned().Single();

            Assert.AreSame(first, restored.Boss);
            Assert.IsFalse(restored.ShowsRewardScreen, "Экран награды для прошлых побед не показывается");
            Assert.IsFalse(restored.ItemUnlocked, "Предмет уже был открыт");
            CollectionAssert.AreEqual(saloonCards, restored.NewCards.ToArray());
            Assert.AreEqual(4, store.Data.wins);
            Assert.AreEqual(2, store.Data.losses);
            Assert.AreEqual("cover", store.Data.equippedItemId, "Выбранный предмет сохранён");
            Assert.IsTrue(cards.All(card => store.CreateCollection().Contains(card.Id)), "Стартовая коллекция на месте");
            Assert.IsFalse(rewards.RecordVictory(first).ShowsRewardScreen, "Победа над уже побеждённым боссом — без новой награды");
        }

        [Test]
        public void Version1Save_WithoutRewardFields_Loads()
        {
            File.WriteAllText(path, "{\"saveVersion\": 1, \"wins\": 1, \"unlockedItemIds\": [], \"defeatedBossIds\": [], \"unlockedCardIds\": [\"" + cards[0].Id + "\"], "
                                    + "\"deckCards\": [], \"selectedBossId\": \"boss_first\"}");
            var store = new ProgressStore(path);

            Assert.AreEqual(ProgressLoadStatus.Loaded, store.Load(ProgressDefaults.FromConfig(config)));
            CollectionAssert.IsEmpty(store.Data.unlockedCardSetIds);
            CollectionAssert.IsEmpty(store.Data.claimedRewardIds);
            CollectionAssert.IsEmpty(new BossRewards(config, store).RestoreEarned());
            Assert.IsTrue(new BossRewards(config, store).RecordVictory(first).ShowsRewardScreen);
        }

        [Test]
        public void InvalidIds_DoNotBreakLoading_AndAreIgnored()
        {
            File.WriteAllText(path, "{\"saveVersion\": 1, \"wins\": 3, \"unlockedItemIds\": [\"ghost_item\", \"\", \"cover\", \"cover\"], \"defeatedBossIds\": [\"ghost_boss\", \"\"], "
                                    + "\"equippedItemId\": \"ghost_item\", \"selectedBossId\": \"ghost_boss\", \"unlockedCardIds\": [\"" + cards[0].Id + "\", \"ghost_card\", \"\"], "
                                    + "\"deckCards\": [], \"unlockedCardSetIds\": [\"ghost_set\", \"\", \"ghost_set\"], \"claimedRewardIds\": [\"ghost_reward\"]}");
            var store = new ProgressStore(path);

            Assert.AreEqual(ProgressLoadStatus.Loaded, store.Load(ProgressDefaults.FromConfig(config)));
            Assert.IsNull(store.LoadError);
            CollectionAssert.AreEqual(new[] { "ghost_item", "cover" }, store.Data.unlockedItemIds, "Пустые Id и повторы убраны, неизвестные сохранены");
            CollectionAssert.AreEqual(new[] { "ghost_set" }, store.Data.unlockedCardSetIds);
            CollectionAssert.AreEqual(new[] { "ghost_boss" }, store.Data.defeatedBossIds);
            CollectionAssert.IsEmpty(new BossRewards(config, store).RestoreEarned(), "Неизвестные боссы и наборы ничего не выдают");
            Assert.IsFalse(new CardSetLibrary(config, store).Options.Any(option => option.IsUnlocked));
            Assert.AreSame(whetstone, new ActiveItemLoadout(config, store).Equipped, "Неизвестный предмет заменён стартовым");
            Assert.AreSame(first, new BossRoster(config, store).Selected, "Неизвестный противник заменён боссом по умолчанию");
            AssertLocked(store, saloonCards);

            Assert.IsTrue(new BossRewards(config, store).RecordVictory(first).ShowsRewardScreen, "Чужой Id награды не мешает выдаче");
        }

        [Test]
        public void UnlockedSet_GainsCardsAddedLater_AndSkipsCardsMissingFromRegistry()
        {
            ProgressStore store = NewStore();
            new BossRewards(config, store).RecordVictory(first);
            CardDefinition unknown = kit.Card("Вне реестра", 1, 1, 1);
            saloonSet.Configure(saloonSet.Id, saloonSet.DisplayName, saloonSet.Description, saloonCards.Concat(new[] { trainCard, unknown }));

            LogAssert.Expect(LogType.Warning, new Regex("не найдена в реестре"));
            BossRewardGrant added = new BossRewards(config, store).RestoreEarned().Single();

            CollectionAssert.AreEqual(new[] { trainCard }, added.NewCards.ToArray());
            Assert.IsTrue(store.CreateCollection().Contains(trainCard.Id));
            Assert.IsFalse(store.CreateCollection().Contains(unknown.Id));
        }

        [Test]
        public void Reset_ClearsRewards_SoTheyCanBeEarnedAgain()
        {
            ProgressStore store = NewStore();
            new BossRewards(config, store).RecordVictory(first);

            Assert.IsTrue(store.ResetProgress(ProgressDefaults.FromConfig(config), out string error), error);

            ProgressStore reloaded = NewStore();
            AssertLocked(reloaded, saloonCards);
            Assert.IsFalse(reloaded.IsCardSetUnlocked(saloonSet.Id));
            Assert.IsTrue(new BossRewards(config, reloaded).RecordVictory(first).ShowsRewardScreen);
        }

        private void AssertLocked(ProgressStore store, params CardDefinition[] locked)
        {
            CardCollection collection = store.CreateCollection();
            DeckEditor editor = Editor(store);
            foreach (CardDefinition card in locked)
            {
                Assert.IsFalse(collection.Contains(card.Id), card.DisplayName);
                Assert.AreEqual(DeckCardStatus.Locked, editor.StatusOf(card.Id), card.DisplayName);
                Assert.IsFalse(editor.Add(card.Id).Success, $"Закрытую «{card.DisplayName}» нельзя взять в колоду");
            }
        }

        private DeckEditor Editor(ProgressStore store)
        {
            return new DeckEditor(config.CardCatalog.CreateRegistry(), store.CreateCollection(), config.DeckRules, store.CreateDeck());
        }

        private ProgressStore NewStore()
        {
            var store = new ProgressStore(path);
            store.Load(ProgressDefaults.FromConfig(config));
            return store;
        }
    }
}
