using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Логика главного меню без сцены: выбор противника и активного предмета с проверкой доступности и сохранением,
    /// сброс прогресса, пометки карт на экране колоды и то, что бой получает выбранных босса, колоду и предмет.
    /// Каждый тест пишет сохранение во временную папку; настоящее сохранение игры не затрагивается.
    /// </summary>
    public sealed class MainMenuLoadoutTests
    {
        private BattleTestKit kit;
        private string directory;
        private string path;
        private CardDefinition[] cards;
        private CardDefinition lockedCard;
        private ActiveItemDefinition whetstone;
        private ActiveItemDefinition cover;
        private BossDefinition first;
        private BossDefinition second;
        private DeckDefinition starter;
        private BattleConfig config;

        [SetUp]
        public void SetUp()
        {
            kit = new BattleTestKit();
            directory = Path.Combine(Path.GetTempPath(), "changingcard_menu_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, ProgressStore.DefaultFileName);

            cards = Enumerable.Range(0, 8).Select(index => kit.Card($"Карта {index}", 1 + index % 3, 1, 2)).ToArray();
            lockedCard = kit.Card("Карта босса", 2, 2, 2);
            whetstone = kit.Item("whetstone", ActiveItemType.Whetstone, 1, 2);
            cover = kit.Item("cover", ActiveItemType.SaloonCover, 2, 2);
            DeckDefinition bossDeck = kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6));
            first = kit.Boss("boss_first", "Первый", bossDeck, cover);
            second = kit.Boss("boss_second", "Второй", bossDeck, null, first);

            // Стартовая колода — 12 карт: шесть карт по две копии.
            starter = kit.Deck("Стартовая", cards.Take(6).ToArray());
            config = kit.Config(starter, bossDeck);
            config.Configure(starter, new ConsumableDefinition[0], first, whetstone, new[] { whetstone, cover });
            config.ConfigureBosses(new[] { first, second });
            config.ConfigureCollection(kit.Catalog(cards.Concat(new[] { lockedCard }).ToArray()), new[] { kit.Deck("Коллекция", cards) });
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

        // ---------------------------------------------------------------- Выбор противника

        [Test]
        public void Boss_NewPlayer_FightsDefaultBoss_LockedBossShowsCondition()
        {
            ProgressStore store = NewStore();
            var roster = new BossRoster(config, store);

            Assert.AreSame(first, roster.Selected);
            IReadOnlyList<BossOption> options = roster.Options;
            CollectionAssert.AreEqual(new[] { first, second }, options.Select(option => option.Boss));
            Assert.IsTrue(options[0].IsUnlocked && options[0].IsSelected);
            Assert.IsFalse(options[1].IsUnlocked);
            StringAssert.Contains("Первый", options[1].LockReason, "Показано условие открытия");
        }

        [Test]
        public void Boss_LockedOrUnknownChoice_IsRefused_AndNothingIsSaved()
        {
            ProgressStore store = NewStore();
            var roster = new BossRoster(config, store);

            Assert.IsFalse(roster.Select(second.Id).Success);
            Assert.IsFalse(roster.Select("no_such_boss").Success);
            Assert.AreEqual(string.Empty, store.Data.selectedBossId);
            Assert.IsFalse(File.Exists(path), "Отклонённый выбор не записывается");
        }

        [Test]
        public void Boss_UnlockedAfterVictory_ChoiceIsSaved_AndSurvivesRestart()
        {
            ProgressStore store = NewStore();
            Assert.IsTrue(store.RecordVictory(first.Id), "Первая победа над боссом");
            Assert.IsFalse(store.RecordVictory(first.Id), "Повторная победа — не первая");
            var roster = new BossRoster(config, store);

            Assert.IsTrue(roster.IsUnlocked(second));
            Assert.IsTrue(roster.Select(second.Id).Success);

            ProgressStore reloaded = NewStore();
            Assert.AreEqual(second.Id, reloaded.Data.selectedBossId);
            Assert.AreSame(second, new BossRoster(config, reloaded).Selected);
        }

        [Test]
        public void Boss_SavedChoiceThatIsUnknownOrLocked_FallsBackToDefault()
        {
            ProgressStore store = NewStore();
            store.Data.selectedBossId = "removed_boss";
            Assert.AreSame(first, new BossRoster(config, store).Selected);

            store.Data.selectedBossId = second.Id;
            Assert.AreSame(first, new BossRoster(config, store).Selected, "Закрытый босс не выбирается даже из файла");
        }

        // ---------------------------------------------------------------- Выбор предмета

        [Test]
        public void Item_StarterIsAlwaysOpen_LockedItemIsRefused()
        {
            ProgressStore store = NewStore();
            var loadout = new ActiveItemLoadout(config, store);

            Assert.AreSame(whetstone, loadout.Equipped);
            CollectionAssert.AreEqual(new[] { whetstone, cover }, loadout.Options.Select(option => option.Item));
            Assert.IsTrue(loadout.Options[0].IsUnlocked && loadout.Options[0].IsEquipped);
            Assert.IsFalse(loadout.Options[1].IsUnlocked);
            StringAssert.Contains("Первый", loadout.Options[1].UnlockHint);

            Assert.IsFalse(loadout.Equip(cover.Id).Success);
            Assert.IsFalse(loadout.Equip("no_such_item").Success);
            Assert.AreSame(whetstone, loadout.Equipped);
        }

        [Test]
        public void Item_UnlockedByVictory_IsNotEquippedAutomatically_ButCanBeChosen_AndPersists()
        {
            ProgressStore store = NewStore();
            Assert.IsTrue(new BossRewards(config, store).RecordVictory(first).ItemUnlocked);
            var loadout = new ActiveItemLoadout(config, store);

            Assert.AreSame(whetstone, loadout.Equipped, "После победы предмет не надевается сам");
            Assert.IsTrue(loadout.Options[1].IsUnlocked);
            Assert.IsTrue(loadout.Equip(cover.Id).Success);

            ProgressStore reloaded = NewStore();
            Assert.AreSame(cover, new ActiveItemLoadout(config, reloaded).Equipped);
            Assert.IsTrue(new ActiveItemLoadout(config, reloaded).Equip(whetstone.Id).Success, "Стартовый предмет можно выбрать обратно");
        }

        // ---------------------------------------------------------------- Сброс прогресса

        [Test]
        public void Reset_RestoresStarterProgress_InTheSameFile_AfterBackup()
        {
            ProgressStore store = NewStore();
            new BossRewards(config, store).RecordVictory(first);
            store.RecordDefeat();
            store.Data.unlockedCardIds.Add(lockedCard.Id);
            store.SetDeck(new DeckList(new[] { new DeckCardEntry(lockedCard.Id, 2), new DeckCardEntry(cards[7].Id, 2) }));
            new ActiveItemLoadout(config, store).Equip(cover.Id);
            new BossRoster(config, store).Select(second.Id);
            string before = File.ReadAllText(path);

            Assert.IsTrue(store.ResetProgress(ProgressDefaults.FromConfig(config), out string error), error);

            ProgressStore reloaded = NewStore();
            BattleProgressData data = reloaded.Data;
            Assert.AreEqual(BattleProgressData.CurrentVersion, data.saveVersion);
            Assert.AreEqual(0, data.wins);
            Assert.AreEqual(0, data.losses);
            CollectionAssert.IsEmpty(data.defeatedBossIds);
            CollectionAssert.IsEmpty(data.unlockedItemIds);
            CollectionAssert.IsEmpty(data.claimedRewardIds);
            CollectionAssert.IsEmpty(data.unlockedCardSetIds);
            Assert.AreEqual(string.Empty, data.equippedItemId);
            Assert.AreEqual(string.Empty, data.selectedBossId);
            CollectionAssert.AreEquivalent(cards.Select(card => card.Id), data.unlockedCardIds, "Стартовая коллекция");
            CollectionAssert.AreEqual(DeckList.FromDefinition(starter).ToEntries().Select(entry => entry.cardId + entry.copies),
                                      reloaded.CreateDeck().Entries.Select(entry => entry.cardId + entry.copies), "Стартовая колода");
            Assert.AreSame(whetstone, new ActiveItemLoadout(config, reloaded).Equipped);
            Assert.AreSame(first, new BossRoster(config, reloaded).Selected);
            Assert.IsFalse(new BossRoster(config, reloaded).IsUnlocked(second), "Открытые боссы закрыты снова");

            Assert.IsNotNull(store.BackupPath);
            StringAssert.Contains(".reset-", Path.GetFileName(store.BackupPath));
            Assert.AreEqual(before, File.ReadAllText(store.BackupPath), "Копия — прогресс до сброса");
            Assert.AreEqual(2, Directory.GetFiles(directory).Length, "Один файл сохранения и одна копия");
        }

        [Test]
        public void Reset_IsRefused_WhenSaveCannotBeOverwritten()
        {
            const string newer = "{\"saveVersion\": 99, \"wins\": 7}";
            File.WriteAllText(path, newer);
            LogAssert.Expect(LogType.Error, new Regex("новее поддерживаемой"));
            var store = new ProgressStore(path);
            store.Load(ProgressDefaults.FromConfig(config));

            Assert.IsFalse(store.ResetProgress(ProgressDefaults.FromConfig(config), out string error));
            Assert.IsNotEmpty(error);
            Assert.AreEqual(newer, File.ReadAllText(path), "Файл новой версии не изменён");
        }

        [Test]
        public void SaveVersion1_WithoutSelectedBossField_LoadsWithDefaultBoss()
        {
            File.WriteAllText(path, "{\"saveVersion\": 1, \"wins\": 1, \"unlockedCardIds\": [\"" + cards[0].Id + "\"], \"deckCards\": []}");
            ProgressStore store = NewStore();

            Assert.AreEqual(ProgressLoadStatus.Loaded, store.LoadStatus);
            Assert.AreEqual(string.Empty, store.Data.selectedBossId);
            Assert.AreEqual(1, store.Data.wins);
            Assert.AreSame(first, new BossRoster(config, store).Selected);
        }

        // ---------------------------------------------------------------- Пометки экрана колоды

        [Test]
        public void DeckEditor_Status_MarksLockedMissingInDeckAndMaximum()
        {
            CardRegistry registry = config.CardCatalog.CreateRegistry();
            var collection = new CardCollection(cards.Select(card => card.Id));
            var deck = new DeckList(new[] { new DeckCardEntry(cards[0].Id, 1), new DeckCardEntry(cards[1].Id, 2) });
            var editor = new DeckEditor(registry, collection, new DeckRules(12, 20, 2), deck);

            Assert.AreEqual(DeckCardStatus.InDeck, editor.StatusOf(cards[0].Id));
            Assert.AreEqual(DeckCardStatus.AtMaximum, editor.StatusOf(cards[1].Id));
            Assert.AreEqual(DeckCardStatus.NotInDeck, editor.StatusOf(cards[2].Id));
            Assert.AreEqual(DeckCardStatus.Locked, editor.StatusOf(lockedCard.Id));
            Assert.AreEqual(DeckCardStatus.Unknown, editor.StatusOf("no_such_card"));
            Assert.IsFalse(editor.Add(lockedCard.Id).Success, "Закрытую карту добавить нельзя");
        }

        // ---------------------------------------------------------------- Переход в бой

        [Test]
        public void BattleSetup_EngineGetsSelectedBoss_SavedDeck_AndChosenItem()
        {
            ProgressStore store = NewStore();
            new BossRewards(config, store).RecordVictory(first);
            Assert.IsTrue(new BossRoster(config, store).Select(second.Id).Success);
            Assert.IsTrue(new ActiveItemLoadout(config, store).Equip(cover.Id).Success);
            var saved = new DeckList(cards.Skip(2).Select(card => new DeckCardEntry(card.Id, 2)));
            Assert.IsTrue(store.SetDeck(saved));

            BattleSetup setup = BattleSetup.Resolve(config, NewStore());
            Assert.IsTrue(setup.IsReady, setup.DeckProblem);
            BattleEngine engine = setup.CreateEngine(5);
            engine.StartBattle();

            Assert.AreSame(second, engine.BossDefinition);
            Assert.AreSame(cover, engine.Player.ActiveItem);
            Assert.AreEqual(12, engine.Player.Hand.Count + engine.Player.Deck.Count);
            foreach (CardDefinition card in cards.Skip(2))
            {
                Assert.AreEqual(2, engine.Player.Hand.Count(instance => instance.Definition == card) + engine.Player.Deck.CountOf(card), card.DisplayName);
            }

            Assert.AreEqual(0, engine.Player.Hand.Count(instance => instance.Definition == cards[0]), "Карт вне сохранённой колоды в бою нет");
        }

        [Test]
        public void BattleSetup_DeckBelowMinimum_IsNotReady_AndNamesTheProblem()
        {
            ProgressStore store = NewStore();
            store.SetDeck(new DeckList(cards.Take(5).Select(card => new DeckCardEntry(card.Id, 2)).Concat(new[] { new DeckCardEntry(cards[5].Id, 1) })));

            BattleSetup setup = BattleSetup.Resolve(config, NewStore());

            Assert.IsFalse(setup.IsReady);
            Assert.IsNull(setup.Deck);
            Assert.AreEqual(11, setup.DeckSize);
            StringAssert.Contains("11", setup.DeckProblem);
            Assert.AreSame(first, setup.Boss, "Противник и предмет определены, бой не начинается только из-за колоды");
        }

        [Test]
        public void BattleSetup_NewPlayer_GetsValidStarterDeck()
        {
            BattleSetup setup = BattleSetup.Resolve(config, NewStore());

            Assert.IsTrue(setup.IsReady, setup.DeckProblem);
            Assert.AreEqual(12, setup.Deck.Cards.Count);
            Assert.AreSame(first, setup.Boss);
            Assert.AreSame(whetstone, setup.Item);
        }

        private ProgressStore NewStore()
        {
            var store = new ProgressStore(path);
            store.Load(ProgressDefaults.FromConfig(config));
            return store;
        }
    }
}
