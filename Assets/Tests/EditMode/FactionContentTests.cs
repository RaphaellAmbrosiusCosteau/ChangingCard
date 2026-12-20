using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Стартовые фракции «Лесные существа» и «Воины» на настоящих ассетах: обе доступны и открыты сразу, их карты свободно
    /// смешиваются в одной колоде, старые сохранения с картами прежних фракций переносятся на новые карты без повторов
    /// и сохраняются заново, способности новых карт работают в бою, награда босса совместима с новой коллекцией.
    /// Сохранения — только во временных папках; настоящее сохранение игры не затрагивается.
    /// </summary>
    public sealed class FactionContentTests
    {
        private const string ConfigPath = "Assets/Battle/Data/BattleConfig.asset";

        private BattleConfig config;
        private CardRegistry registry;
        private BattleTestKit kit;
        private string directory;
        private string path;

        [SetUp]
        public void SetUp()
        {
            config = AssetDatabase.LoadAssetAtPath<BattleConfig>(ConfigPath);
            registry = config.CardCatalog.CreateRegistry();
            kit = new BattleTestKit();
            directory = Path.Combine(Path.GetTempPath(), "changingcard_faction_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, ProgressStore.DefaultFileName);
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

        // ---------------------------------------------------------------- 1–2. Доступность и открытие

        [Test]
        public void NewPlayer_BothStarterFactionsAvailable_EveryStarterCardUnlocked()
        {
            var store = new ProgressStore(path);
            Assert.AreEqual(ProgressLoadStatus.Created, store.Load(ProgressDefaults.FromConfig(config)));
            CardCollection collection = store.CreateCollection();

            List<CardDefinition> forest = Cards(Faction.ForestCreatures);
            List<CardDefinition> warriors = Cards(Faction.Warriors);
            Assert.That(forest.Count, Is.InRange(8, 10));
            Assert.That(warriors.Count, Is.InRange(8, 10));
            Assert.IsTrue(forest.Concat(warriors).All(card => collection.Contains(card.Id)), "Все карты обеих фракций открыты с первого запуска");
            Assert.IsFalse(Cards(Faction.Saloon).Any(card => collection.Contains(card.Id)), "Карты босса — только наградой");
            Assert.AreEqual(forest.Count + warriors.Count, collection.Count);
        }

        [Test]
        public void ExistingSave_GetsStarterCardsItDidNotHave()
        {
            File.WriteAllText(path, "{\"saveVersion\": 1, \"wins\": 2, \"unlockedCardIds\": [\"fr_drowned\"], \"deckCards\": []}");
            var store = new ProgressStore(path);
            Assert.AreEqual(ProgressLoadStatus.Loaded, store.Load(ProgressDefaults.FromConfig(config)));

            Assert.IsTrue(Cards(Faction.ForestCreatures).Concat(Cards(Faction.Warriors)).All(card => store.CreateCollection().Contains(card.Id)));
            Assert.AreEqual(1, store.Data.unlockedCardIds.Count(id => id == "fr_drowned"), "Без повторов");
            Assert.AreEqual(2, store.Data.wins);
        }

        // ---------------------------------------------------------------- 3–4. Смешивание и колода

        [Test]
        public void DeckEditor_MixesBothFactionsFreely_IntoAValidBattleDeck()
        {
            CardCollection collection = CardCollection.FromDecks(config.StarterDecks);
            var editor = new DeckEditor(registry, collection, config.DeckRules, new DeckList());
            string[] picks = { "fr_drowned", "fr_witch", "fr_vodyanoy", "wr_recruit", "wr_shieldbearer", "wr_fallen_knight", "fr_leshy" };
            foreach (string id in picks)
            {
                Assert.IsTrue(editor.Add(id).Success, id);
                Assert.IsTrue(editor.Add(id).Success, id);
            }

            Assert.IsFalse(editor.Add("fr_drowned").Success, "Третья копия запрещена правилами колоды, а не фракцией");
            Assert.AreEqual(14, editor.TotalCards);
            Assert.IsTrue(editor.Validate().IsValid, string.Join("; ", editor.Validate().Issues.Select(issue => issue.Message)));

            BattleDeck deck = editor.PrepareBattleDeck(out ActionResult result);
            Assert.IsTrue(result.Success, result.Reason);
            Assert.IsTrue(deck.Cards.Any(card => card.Faction == Faction.ForestCreatures) && deck.Cards.Any(card => card.Faction == Faction.Warriors));

            var engine = new BattleEngine(config, config.DefaultActiveItem, 3, deck);
            engine.StartBattle();
            Assert.AreEqual(14, engine.Player.AllCards.Count(), "Бой со смешанной колодой начинается");
        }

        [Test]
        public void DeckRules_StillApply_ToMixedDecks()
        {
            CardCollection collection = CardCollection.FromDecks(config.StarterDecks);
            var validator = new DeckValidator(config.DeckRules, registry);

            var tooSmall = new DeckList(new[] { new DeckCardEntry("fr_drowned", 2), new DeckCardEntry("wr_recruit", 2) });
            Assert.IsFalse(validator.Validate(tooSmall, collection).IsValid, "Меньше 12 карт");

            var locked = new DeckList(Cards(Faction.Warriors).Take(6).Select(card => new DeckCardEntry(card.Id, 2)).Append(new DeckCardEntry("sl_brute", 2)));
            Assert.IsFalse(validator.Validate(locked, collection).IsValid, "Карта босса не открыта");

            var fine = new DeckList(Cards(Faction.Warriors).Take(4).Concat(Cards(Faction.ForestCreatures).Take(4)).Select(card => new DeckCardEntry(card.Id, 2)));
            Assert.IsTrue(validator.Validate(fine, collection).IsValid);
            Assert.AreEqual(16, fine.TotalCards);
        }

        // ---------------------------------------------------------------- 5–6. Перенос сохранений

        [Test]
        public void OldSave_RetiredCardsReplaced_NoDuplicates_DeckKeepsItsSize()
        {
            // Состав как у сохранения до смены фракций, плюс карта-замена, уже открытая раньше, и повтор в колоде.
            File.WriteAllText(path, "{\"saveVersion\": 1, \"wins\": 1, \"losses\": 10, \"unlockedItemIds\": [\"saloon_cover\"], \"defeatedBossIds\": [\"saloon_owner\"],"
                                    + " \"unlockedCardIds\": [\"it_intern\", \"bg_ilya_muromets\", \"wr_fallen_knight\", \"bg_ratibor\", \"tt_tagir\", \"sl_brute\", \"sl_barmaid\", \"future_card\"],"
                                    + " \"deckCards\": [{\"cardId\": \"bg_ilya_muromets\", \"copies\": 2}, {\"cardId\": \"bg_dobrynya_nikitich\", \"copies\": 2},"
                                    + " {\"cardId\": \"bg_alyosha_popovich\", \"copies\": 2}, {\"cardId\": \"bg_ratibor\", \"copies\": 2}, {\"cardId\": \"bg_svetozar\", \"copies\": 2},"
                                    + " {\"cardId\": \"bg_mikula_selyaninovich\", \"copies\": 2}, {\"cardId\": \"tt_tagir\", \"copies\": 2}, {\"cardId\": \"it_engineer\", \"copies\": 2},"
                                    + " {\"cardId\": \"sl_brute\", \"copies\": 2}, {\"cardId\": \"sl_barmaid\", \"copies\": 2}],"
                                    + " \"unlockedCardSetIds\": [\"saloon_regulars\"], \"claimedRewardIds\": [\"saloon_owner_reward\"]}");
            var store = new ProgressStore(path);

            Assert.AreEqual(ProgressLoadStatus.Migrated, store.Load(ProgressDefaults.FromConfig(config)));

            string[] retired = config.CardCatalog.RetiredCards.Select(entry => entry.OldId).ToArray();
            List<string> unlocked = store.Data.unlockedCardIds;
            Assert.IsFalse(unlocked.Any(retired.Contains), "В коллекции не осталось прежних Id");
            Assert.AreEqual(unlocked.Count, unlocked.Distinct().Count(), "Старая и новая версии одной карты не появились вместе");
            Assert.AreEqual(1, unlocked.Count(id => id == "wr_fallen_knight"));
            CollectionAssert.Contains(unlocked, "sl_brute", "Карты наград не тронуты");
            CollectionAssert.Contains(unlocked, "future_card", "Неизвестные Id не удаляются");

            DeckList deck = store.CreateDeck();
            Assert.IsFalse(deck.Entries.Any(entry => retired.Contains(entry.cardId)));
            Assert.AreEqual(deck.Entries.Count, deck.Entries.Select(entry => entry.cardId).Distinct().Count());
            Assert.AreEqual(20, deck.TotalCards, "Каждая прежняя карта заменена своей — колода того же размера");
            Assert.AreEqual(2, deck.CountOf("wr_fallen_knight"));
            Assert.AreEqual(2, deck.CountOf("fr_navka"));

            DeckResolution resolution = PlayerDeckResolver.Resolve(deck, DeckList.FromDefinition(config.PlayerDeck), registry, store.CreateCollection(), config.DeckRules);
            Assert.AreEqual(DeckSource.Saved, resolution.Source);
            Assert.IsEmpty(resolution.Notes, "Перенесённая колода не требует исправлений");
            Assert.IsTrue(new DeckValidator(config.DeckRules, registry).Validate(resolution.Deck, store.CreateCollection()).IsValid);
            Assert.AreEqual(1, store.Data.wins);
            Assert.AreEqual(10, store.Data.losses);
            CollectionAssert.AreEqual(new[] { "saloon_owner_reward" }, store.Data.claimedRewardIds);
        }

        [Test]
        public void MigratedSave_SavesAndLoads_KeepingBackupOfOriginal_AndIsStable()
        {
            const string original = "{\"saveVersion\": 1, \"wins\": 3, \"unlockedCardIds\": [\"tt_aidar\", \"tt_kamil\"],"
                                  + " \"deckCards\": [{\"cardId\": \"tt_aidar\", \"copies\": 2}, {\"cardId\": \"tt_kamil\", \"copies\": 1}]}";
            File.WriteAllText(path, original);
            var store = new ProgressStore(path);
            Assert.AreEqual(ProgressLoadStatus.Migrated, store.Load(ProgressDefaults.FromConfig(config)));
            Assert.IsTrue(store.Save());

            Assert.IsNotNull(store.BackupPath, "Перед перезаписью снята копия");
            Assert.AreEqual(original, File.ReadAllText(store.BackupPath));
            string json = File.ReadAllText(path);
            StringAssert.DoesNotContain("tt_aidar", json);
            StringAssert.Contains("fr_leshy", json);
            StringAssert.Contains("\"saveVersion\": 1", json, "Формат файла не изменился");

            var reloaded = new ProgressStore(path);
            Assert.AreEqual(ProgressLoadStatus.Loaded, reloaded.Load(ProgressDefaults.FromConfig(config)), "Повторный перенос не нужен");
            CollectionAssert.AreEqual(store.Data.unlockedCardIds, reloaded.Data.unlockedCardIds);
            Assert.AreEqual(2, reloaded.CreateDeck().CountOf("fr_leshy"));
            Assert.AreEqual(1, reloaded.CreateDeck().CountOf("fr_kikimora"));
            Assert.AreEqual(3, reloaded.Data.wins);
            Assert.AreEqual(1, Directory.GetFiles(directory, "*.json").Count(file => file != path), "Одна резервная копия");
        }

        [Test]
        public void LegacySave_WithoutCollection_GetsNewStarterContent()
        {
            File.WriteAllText(path, "{\"unlockedItemIds\": [\"saloon_cover\"], \"defeatedBossIds\": [], \"wins\": 2, \"losses\": 3}");
            var store = new ProgressStore(path);
            Assert.AreEqual(ProgressLoadStatus.Migrated, store.Load(ProgressDefaults.FromConfig(config)));

            Assert.AreEqual(20, store.Data.unlockedCardIds.Count);
            Assert.AreEqual(18, store.CreateDeck().TotalCards, "Личная колода — смешанная стартовая");
            Assert.IsTrue(store.Data.unlockedCardIds.All(id => id.StartsWith("fr_", StringComparison.Ordinal) || id.StartsWith("wr_", StringComparison.Ordinal)));
        }

        [Test]
        public void ReplaceRetiredCards_MergesDeckRows_AndDropsCardsWithoutReplacement()
        {
            var data = new BattleProgressData
            {
                saveVersion = 1,
                unlockedCardIds = new List<string> { "old_a", "new_a", "old_gone" },
                deckCards = new List<DeckCardEntry> { new DeckCardEntry("old_a", 1), new DeckCardEntry("new_a", 1), new DeckCardEntry("old_gone", 2) }
            };
            var retired = new[] { new RetiredCardId("old_a", "new_a"), new RetiredCardId("old_gone", string.Empty) };

            Assert.IsTrue(ProgressStore.ReplaceRetiredCards(data, retired));
            CollectionAssert.AreEqual(new[] { "new_a" }, data.unlockedCardIds);
            Assert.AreEqual(1, data.deckCards.Count);
            Assert.AreEqual(2, data.deckCards[0].copies, "Строки одной карты объединены (лишние копии отрежет проверка колоды)");
            Assert.IsFalse(ProgressStore.ReplaceRetiredCards(data, retired), "Повторный перенос ничего не меняет");
        }

        // ---------------------------------------------------------------- 7. Способности новых карт

        [Test]
        public void ForestAbilities_PoisonHealTrapReturnAoePushWeaken()
        {
            BattleEngine engine = Quiet();
            CardInstance target = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Чучело", 1, 0, 9), 1);
            CardInstance bog = BattleTestKit.PutOnBoard(engine, BattleSide.Player, Card("fr_bog_dweller"), 1);
            CardInstance herbalist = BattleTestKit.PutOnBoard(engine, BattleSide.Player, Card("fr_herbalist"), 2);
            bog.Health = 1;
            engine.EndPlayerTurn();
            Assert.AreEqual(9 - 2 - 1, target.Health, "Болотник: удар 2 и трясина 1 в конце раунда");
            Assert.AreEqual(2, bog.Health, "Знахарка лечит соседа на 1");
            Assert.AreEqual(4, herbalist.Health);

            CardInstance kikimora = BattleTestKit.GiveToHand(engine, BattleSide.Player, Card("fr_kikimora"));
            Assert.IsTrue(engine.PlayCard(kikimora, 0, AbilityChoice.ForLane(3)).Success);
            Assert.IsNotNull(engine.Boss.GetTrap(3), "Кикимора ставит силок на выбранную линию противника");

            CardInstance fallen = BattleTestKit.GiveToHand(engine, BattleSide.Player, Card("fr_drowned"));
            Assert.IsTrue(engine.PlayCard(fallen, 3).Success);
            fallen.Health = 0;
            engine.RemoveDeadCards();
            CardInstance navka = BattleTestKit.GiveToHand(engine, BattleSide.Player, Card("fr_navka"));
            engine.Player.Energy = 10;
            Assert.IsTrue(engine.PlayCard(navka, 4, AbilityChoice.ForCard(fallen)).Success);
            Assert.AreEqual(CardZone.Hand, engine.Player.ZoneOf(fallen), "Навка возвращает карту из сброса");

            engine.EndPlayerTurn();
            engine.Player.Energy = 10;
            CardInstance other = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Пугало", 1, 3, 5), 2);
            int before = target.Health;
            Assert.IsTrue(engine.PlayCard(BattleTestKit.GiveToHand(engine, BattleSide.Player, Card("fr_vodyanoy")), 3).Success);
            Assert.AreEqual(before - 1, target.Health, "Водяной: 1 урона всем врагам");
            Assert.AreEqual(4, other.Health);

            CardInstance pushed = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Пришлый", 1, 2, 5), 4);
            engine.Player.SendToDiscard(4);
            Assert.IsTrue(engine.PlayCard(BattleTestKit.GiveToHand(engine, BattleSide.Player, Card("fr_rusalka")), 4).Success);
            Assert.AreEqual(3, pushed.Lane, "Русалка сманивает врага напротив в соседнюю пустую линию");

            CardInstance witch = BattleTestKit.GiveToHand(engine, BattleSide.Player, Card("fr_witch"));
            engine.Player.SendToDiscard(0);
            Assert.IsTrue(engine.PlayCard(witch, 0, AbilityChoice.ForCard(other)).Success);
            Assert.AreEqual(1, engine.GetAttack(other), "Ведьма: -2 атаки выбранному врагу");
        }

        [Test]
        public void WarriorAbilities_FormationCounterAndConditionalStrikes()
        {
            BattleEngine engine = Quiet();
            CardInstance shield = BattleTestKit.PutOnBoard(engine, BattleSide.Player, Card("wr_shieldbearer"), 1);
            CardInstance armored = BattleTestKit.PutOnBoard(engine, BattleSide.Player, Card("wr_man_at_arms"), 2);
            CardInstance banner = BattleTestKit.PutOnBoard(engine, BattleSide.Player, Card("wr_standard_bearer"), 3);
            Assert.AreEqual(1 + 1, engine.GetDamageReduction(armored), "Латник: броня 1 и защита щитоносца 1 — не больше");
            Assert.AreEqual(3 + 1, engine.GetAttack(armored), "Знаменосец усиливает соседа");

            CardInstance knight = BattleTestKit.PutOnBoard(engine, BattleSide.Player, Card("wr_fallen_knight"), 0);
            CardInstance attacker = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Громила", 1, 3, 9), 0);
            CardInstance archer = BattleTestKit.PutOnBoard(engine, BattleSide.Player, Card("wr_archer"), 4);
            int bossBefore = engine.Boss.Health;
            engine.EndPlayerTurn();

            Assert.AreEqual(9 - 4 - 2, attacker.Health, "Падший рыцарь: удар 4 и контратака 2 после полученного удара");
            Assert.AreEqual(6 - (3 - 1), knight.Health, "Щитоносец рядом снимает 1 урона");
            Assert.AreEqual(bossBefore - (1 + 4 + 2 + 5), engine.Boss.Health,
                            "Через пустые линии: щитоносец 1, латник 3+1 (знамя), знаменосец 2, лучник 2+1 (знамя) +2 за пустую линию");
            Assert.IsTrue(shield.IsOnBoard && banner.IsOnBoard && archer.IsOnBoard);
        }

        [Test]
        public void WarriorAbilities_SpearmanRobberAndLeshyMove()
        {
            BattleEngine engine = Quiet();
            CardInstance giant = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Великан", 1, 4, 9), 0);
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, Card("wr_spearman"), 0);
            BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Стена", 1, 0, 9), 2);
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, Card("wr_robber"), 2);
            int bossBefore = engine.Boss.Health;
            engine.EndPlayerTurn();

            Assert.AreEqual(9 - (2 + 2), giant.Health, "Копейщик: +2 по более сильному врагу");
            Assert.AreEqual(bossBefore - 2, engine.Boss.Health, "Разбойник бьёт босса в обход стены напротив");

            CardInstance leshy = BattleTestKit.PutOnBoard(engine, BattleSide.Player, Card("fr_leshy"), 4);
            Assert.IsTrue(engine.MoveCard(leshy, 3).Success, "Леший переходит в соседнюю пустую линию");
            Assert.AreEqual(3, leshy.Lane);
        }

        // ---------------------------------------------------------------- 9. Награды боссов

        [Test]
        public void BossReward_AddsSaloonSet_OnTopOfStarterFactions_WithoutDuplicates()
        {
            var store = new ProgressStore(path);
            store.Load(ProgressDefaults.FromConfig(config));
            int starter = store.Data.unlockedCardIds.Count;

            BossRewardGrant grant = new BossRewards(config, store).RecordVictory(config.Boss);

            Assert.IsTrue(grant.IsNewReward);
            CollectionAssert.AreEquivalent(config.Boss.RewardCardSet.Cards, grant.NewCards, "Набор босса выдаётся целиком");
            Assert.AreEqual(starter + config.Boss.RewardCardSet.Cards.Count, store.Data.unlockedCardIds.Count);
            Assert.AreEqual(store.Data.unlockedCardIds.Count, store.Data.unlockedCardIds.Distinct().Count());
            Assert.IsTrue(new CardSetLibrary(config, store).Of(Card("sl_brute")).IsUnlocked);
            Assert.IsNull(new CardSetLibrary(config, store).Of(Card("fr_drowned")), "Стартовые карты не входят в наборы-награды");

            var mixed = new DeckList(new[] { "fr_witch", "fr_werewolf", "wr_swordsman", "wr_archer", "sl_brute", "sl_gunslinger" }.Select(id => new DeckCardEntry(id, 2)));
            Assert.IsTrue(new DeckValidator(config.DeckRules, registry).Validate(mixed, store.CreateCollection()).IsValid, "Карты награды смешиваются со стартовыми");
        }

        [Test]
        public void FutureBoss_CanGrantANewFactionSet_WithoutArchitectureChanges()
        {
            CardDefinition newcomer = kit.Card("Пришелец", 2, 2, 2);
            CardSetDefinition set = kit.CardSet("future_set", "Новая фракция", newcomer);
            BossDefinition boss = kit.Boss("future_boss", "Будущий босс", config.Boss.Deck, null);
            boss.ConfigureReward("future_reward", set, null, "Новая фракция");
            BattleConfig testConfig = kit.Config(config.PlayerDeck, config.Boss.Deck);
            testConfig.ConfigureBosses(new[] { boss });
            testConfig.ConfigureCollection(kit.Catalog(Cards(Faction.ForestCreatures).Concat(Cards(Faction.Warriors)).Append(newcomer).ToArray()), config.StarterDecks);

            var store = new ProgressStore(path);
            store.Load(ProgressDefaults.FromConfig(testConfig));
            BossRewardGrant grant = new BossRewards(testConfig, store).RecordVictory(boss);

            CollectionAssert.AreEqual(new[] { newcomer }, grant.NewCards);
            Assert.IsTrue(store.CreateCollection().Contains(newcomer.Id));
            Assert.IsTrue(store.IsCardSetUnlocked("future_set"));
        }

        // ---------------------------------------------------------------- Оформление

        [Test]
        public void Portraits_OfTheTwoFactions_LookClearlyDifferent()
        {
            Color forest = MeanColor(Cards(Faction.ForestCreatures));
            Color warriors = MeanColor(Cards(Faction.Warriors));
            Assert.Greater(warriors.grayscale - forest.grayscale, 0.1f, $"Лес темнее воинов: {forest} / {warriors}");
            Assert.Greater(forest.g, forest.r, "В лесу преобладает зелень");
            Assert.Greater(warriors.r, warriors.g * 0.95f, "У воинов — тёплые землистые тона");
        }

        // ---------------------------------------------------------------- Helpers

        private List<CardDefinition> Cards(Faction faction)
        {
            return registry.Cards.Where(card => card.Faction == faction).ToList();
        }

        private CardDefinition Card(string id)
        {
            CardDefinition card = registry.Find(id);
            Assert.IsNotNull(card, id);
            return card;
        }

        /// <summary>
        /// Бой без играбельных карт в руках (у игрока много энергии), босс — одна фаза без механик.
        /// </summary>
        private BattleEngine Quiet()
        {
            BattleConfig quiet = kit.Config(kit.Deck("A", BattleTestKit.Repeat(kit.Unplayable, 6)), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)));
            quiet.Boss.ConfigurePhases(new[] { new BossPhaseDefinition("Фаза", "Тест", 40) });
            var engine = new BattleEngine(quiet, null, 5);
            engine.StartBattle();
            engine.Player.Energy = 10;
            return engine;
        }

        private static Color MeanColor(IEnumerable<CardDefinition> cards)
        {
            Color sum = Color.clear;
            int count = 0;
            foreach (CardDefinition card in cards)
            {
                var texture = new Texture2D(2, 2);
                texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(card.Portrait)));
                Color[] pixels = texture.GetPixels();
                for (int i = 0; i < pixels.Length; i += 37)
                {
                    sum += pixels[i];
                    count++;
                }

                Object.DestroyImmediate(texture);
            }

            return sum / Mathf.Max(1, count);
        }
    }
}
