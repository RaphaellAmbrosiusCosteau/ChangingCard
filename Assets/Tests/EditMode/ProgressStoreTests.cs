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
    /// Версия формата сохранения, перенос старого JSON, запись и чтение нового формата, нечитаемые файлы.
    /// Каждый тест работает в собственной временной папке; настоящее сохранение игры не затрагивается.
    /// </summary>
    public sealed class ProgressStoreTests
    {
        /// <summary>Файл в формате, который игра писала до появления коллекции (поля как в настоящем сохранении).</summary>
        private const string LegacyJson = "{\n    \"unlockedItemIds\": [\n        \"saloon_cover\"\n    ],\n    \"defeatedBossIds\": [\n        \"saloon_owner\"\n    ],\n" +
                                          "    \"equippedItemId\": \"saloon_cover\",\n    \"wins\": 2,\n    \"losses\": 3\n}";

        private string directory;
        private string path;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "changingcard_progress_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, ProgressStore.DefaultFileName);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>Отказ записи сохраняет старый выбор и удаляет временный JSON.</summary>
        [Test]
        public void FailedSavePreservesPreviousSelection()
        {
            string directory = Path.Combine(Path.GetTempPath(), System.Guid.NewGuid().ToString("N"));
            string occupiedPath = Path.Combine(directory, "progress.json");
            Directory.CreateDirectory(occupiedPath);
            try
            {
                var store = new ProgressStore(occupiedPath);
                store.Data.equippedItemId = "current-item";
                store.Data.selectedBossId = "current-boss";

                LogAssert.Expect(LogType.Error, new Regex("could not save"));
                Assert.That(store.Equip("new-item"), Is.False);
                LogAssert.Expect(LogType.Error, new Regex("could not save"));
                Assert.That(store.SelectBoss("new-boss"), Is.False);
                Assert.That(store.Data.equippedItemId, Is.EqualTo("current-item"));
                Assert.That(store.Data.selectedBossId, Is.EqualTo("current-boss"));
                Assert.That(Directory.GetFiles(directory), Is.Empty);
            }
            finally
            {
                Directory.Delete(occupiedPath);
                Directory.Delete(directory);
            }
        }

        [Test]
        public void LegacyFile_IsMigrated_WithoutLosingWinsLossesBossesOrItems()
        {
            File.WriteAllText(path, LegacyJson);
            var store = new ProgressStore(path);

            Assert.AreEqual(ProgressLoadStatus.Migrated, store.Load(Defaults()));

            BattleProgressData data = store.Data;
            Assert.AreEqual(BattleProgressData.CurrentVersion, data.saveVersion);
            Assert.AreEqual(2, data.wins);
            Assert.AreEqual(3, data.losses);
            CollectionAssert.AreEqual(new[] { "saloon_owner" }, data.defeatedBossIds);
            CollectionAssert.AreEqual(new[] { "saloon_cover" }, data.unlockedItemIds);
            Assert.AreEqual("saloon_cover", data.equippedItemId);
            CollectionAssert.AreEqual(new[] { "card_a", "card_b", "card_c" }, data.unlockedCardIds);
            Assert.AreEqual(2, store.CreateDeck().CountOf("card_a"));
            Assert.AreEqual(4, store.CreateDeck().TotalCards);
            Assert.IsNull(store.LoadError);
            Assert.AreEqual(LegacyJson, File.ReadAllText(path), "Загрузка сама файл не перезаписывает");
        }

        [Test]
        public void MigratedFile_FirstSave_KeepsBackupOfOriginal_ThenLoadsAsCurrentFormat()
        {
            File.WriteAllText(path, LegacyJson);
            var store = new ProgressStore(path);
            store.Load(Defaults());

            store.RecordDefeat();

            Assert.IsNotNull(store.BackupPath);
            Assert.AreEqual(LegacyJson, File.ReadAllText(store.BackupPath), "Копия — исходный файл старого формата");
            StringAssert.Contains(".v0-", Path.GetFileName(store.BackupPath));
            string[] backups = Directory.GetFiles(directory, "battle_progress.*");
            Assert.AreEqual(2, backups.Length, "Сохранение и одна копия; временного файла не осталось");

            store.RecordDefeat();
            Assert.AreEqual(2, Directory.GetFiles(directory).Length, "Следующие записи копий не плодят");

            var reloaded = new ProgressStore(path);
            Assert.AreEqual(ProgressLoadStatus.Loaded, reloaded.Load(Defaults()));
            Assert.AreEqual(5, reloaded.Data.losses);
            Assert.AreEqual(2, reloaded.Data.wins);
            CollectionAssert.AreEqual(new[] { "saloon_cover" }, reloaded.Data.unlockedItemIds);
            CollectionAssert.AreEqual(new[] { "card_a", "card_b", "card_c" }, reloaded.Data.unlockedCardIds);
        }

        [Test]
        public void CurrentFormat_SaveAndLoad_RoundTripsCollectionAndDeck()
        {
            var store = new ProgressStore(path);
            Assert.AreEqual(ProgressLoadStatus.Created, store.Load(Defaults()));
            Assert.IsFalse(File.Exists(path), "Новый прогресс не пишется на диск до первого сохранения");

            store.Data.unlockedCardIds.Add("card_boss");
            var deck = new DeckList(new[] { new DeckCardEntry("card_b", 2), new DeckCardEntry("card_boss", 1) });
            Assert.IsTrue(store.SetDeck(deck));
            store.Equip("whetstone");

            string json = File.ReadAllText(path);
            StringAssert.Contains("\"saveVersion\": 1", json);
            StringAssert.Contains("\"unlockedCardIds\"", json);
            StringAssert.Contains("\"deckCards\"", json);

            var reloaded = new ProgressStore(path);
            Assert.AreEqual(ProgressLoadStatus.Loaded, reloaded.Load(Defaults()));
            CollectionAssert.AreEqual(new[] { "card_a", "card_b", "card_c", "card_boss" }, reloaded.CreateCollection().Ids);
            DeckList loadedDeck = reloaded.CreateDeck();
            Assert.AreEqual(2, loadedDeck.Entries.Count);
            Assert.AreEqual(2, loadedDeck.CountOf("card_b"));
            Assert.AreEqual(1, loadedDeck.CountOf("card_boss"));
            Assert.AreEqual(0, loadedDeck.CountOf("card_a"), "Сохранённая колода не заменяется стартовой");
            Assert.AreEqual("whetstone", reloaded.Data.equippedItemId);
            Assert.AreEqual(0, Directory.GetFiles(directory, "*-*").Length, "Для файла текущего формата копии не создаются");
        }

        [Test]
        public void UnreadableFile_IsBackedUp_ReportedAsError_AndNotOverwrittenOnLoad()
        {
            const string broken = "{ \"wins\": 7, \"losses\": ";
            File.WriteAllText(path, broken);
            var store = new ProgressStore(path);

            LogAssert.Expect(LogType.Error, new Regex("не прочитано"));
            Assert.AreEqual(ProgressLoadStatus.Unreadable, store.Load(Defaults()));

            Assert.AreEqual(broken, File.ReadAllText(path), "Исходный файл при загрузке не тронут");
            Assert.IsNotNull(store.BackupPath);
            Assert.AreEqual(broken, File.ReadAllText(store.BackupPath));
            StringAssert.Contains(store.BackupPath, store.LoadError);
            Assert.IsTrue(store.CanSave, "Копия снята — следующее сохранение может заменить файл");
            Assert.AreEqual(0, store.Data.wins);
            CollectionAssert.AreEqual(new[] { "card_a", "card_b", "card_c" }, store.Data.unlockedCardIds);
        }

        [Test]
        public void EmptyFile_IsTreatedAsUnreadable()
        {
            File.WriteAllText(path, "   ");
            var store = new ProgressStore(path);

            LogAssert.Expect(LogType.Error, new Regex("не прочитано"));
            Assert.AreEqual(ProgressLoadStatus.Unreadable, store.Load(Defaults()));
            Assert.IsNotNull(store.BackupPath);
        }

        [Test]
        public void NewerFormat_IsNeverOverwritten()
        {
            string newer = "{ \"saveVersion\": 99, \"wins\": 4 }";
            File.WriteAllText(path, newer);
            var store = new ProgressStore(path);

            LogAssert.Expect(LogType.Error, new Regex("не прочитано"));
            Assert.AreEqual(ProgressLoadStatus.NewerVersion, store.Load(Defaults()));
            Assert.IsFalse(store.CanSave);

            LogAssert.Expect(LogType.Error, new Regex("прогресс не записан"));
            store.RecordDefeat();

            Assert.AreEqual(newer, File.ReadAllText(path));
        }

        [Test]
        public void WithoutDefaults_LegacyFileStaysLegacy_SoCollectionIsAddedLater()
        {
            File.WriteAllText(path, LegacyJson);
            var store = new ProgressStore(path);

            Assert.AreEqual(ProgressLoadStatus.Loaded, store.Load());
            Assert.AreEqual(0, store.Data.saveVersion);
            store.RecordDefeat();
            Assert.AreEqual(0, Directory.GetFiles(directory, "*-*").Length);

            var withDefaults = new ProgressStore(path);
            Assert.AreEqual(ProgressLoadStatus.Migrated, withDefaults.Load(Defaults()));
            Assert.AreEqual(4, withDefaults.Data.losses);
            Assert.AreEqual(3, withDefaults.Data.unlockedCardIds.Count);
        }

        [Test]
        public void IncompleteDefaults_AreNotWrittenIntoProgress()
        {
            File.WriteAllText(path, LegacyJson);
            var store = new ProgressStore(path);

            Assert.AreEqual(ProgressLoadStatus.Loaded, store.Load(new ProgressDefaults(new string[0], new DeckList())));
            Assert.AreEqual(0, store.Data.saveVersion);
            Assert.AreEqual(0, store.Data.unlockedCardIds.Count);
            Assert.IsFalse(new ProgressDefaults(new[] { "a" }, new DeckList(new[] { new DeckCardEntry(string.Empty, 2) })).IsUsable);
        }

        [Test]
        public void Defaults_FromConfig_AreStarterDeckCards_AndCurrentPlayerDeck()
        {
            var kit = new BattleTestKit();
            try
            {
                CardDefinition a = kit.Card("A", 1, 1, 1);
                CardDefinition b = kit.Card("B", 1, 1, 1);
                CardDefinition boss = kit.Card("Босс", 1, 1, 1);
                DeckDefinition playerDeck = kit.Deck("Игрок", a);
                BattleConfig config = kit.Config(playerDeck, kit.Deck("Босс", boss));
                config.ConfigureCollection(kit.Catalog(a, b, boss), new[] { playerDeck, kit.Deck("Второй", b) });

                ProgressDefaults defaults = ProgressDefaults.FromConfig(config);

                CollectionAssert.AreEqual(new[] { a.Id, b.Id }, defaults.UnlockedCardIds, "Карты босса в начальную коллекцию не входят");
                Assert.AreEqual(2, defaults.Deck.CountOf(a.Id));
                Assert.AreEqual(2, defaults.Deck.TotalCards);
                Assert.IsTrue(defaults.IsUsable);
            }
            finally
            {
                kit.Dispose();
            }
        }

        private static ProgressDefaults Defaults()
        {
            return new ProgressDefaults(new[] { "card_a", "card_b", "card_c" },
                                        new DeckList(new[] { new DeckCardEntry("card_a", 2), new DeckCardEntry("card_b", 2) }));
        }
    }
}
