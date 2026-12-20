using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Сборка личной колоды перед боем: добавление и удаление карт по правилам, запрет боя с недопустимой колодой,
    /// сохранение и загрузка состава, безопасная обработка некорректных Id и передача колоды в бой.
    /// Правила как в настройке игры: 12–20 карт, не больше 2 копий одной карты.
    /// </summary>
    public sealed class DeckBuildingTests
    {
        private BattleTestKit kit;
        private CardDefinition[] cards;
        private CardDefinition locked;
        private CardRegistry registry;
        private CardCollection collection;
        private DeckRules rules;

        [SetUp]
        public void SetUp()
        {
            kit = new BattleTestKit();
            cards = Enumerable.Range(0, 12).Select(index => kit.Card($"Карта {index}", 1 + index % 4, 1, 2)).ToArray();
            locked = kit.Card("Закрытая", 1, 1, 1);
            registry = kit.Catalog(cards.Concat(new[] { locked }).ToArray()).CreateRegistry();
            collection = new CardCollection(cards.Select(card => card.Id));
            rules = new DeckRules(12, 20, 2);
        }

        [TearDown]
        public void TearDown()
        {
            kit.Dispose();
        }

        // ---------------------------------------------------------------- Добавление и удаление

        [Test]
        public void Add_PutsCopyIntoDeck_AndMarksChanges()
        {
            DeckEditor editor = Editor(new DeckList());

            Assert.IsTrue(editor.Add(cards[0].Id).Success);
            Assert.IsTrue(editor.Add(cards[0].Id).Success);
            Assert.IsTrue(editor.Add(cards[1].Id).Success);

            Assert.AreEqual(2, editor.CountOf(cards[0].Id));
            Assert.AreEqual(1, editor.CountOf(cards[1].Id));
            Assert.AreEqual(3, editor.TotalCards);
            Assert.IsTrue(editor.IsDirty);
        }

        [Test]
        public void Remove_TakesCopyOut_AndDropsEmptyLine()
        {
            DeckEditor editor = Editor(DeckOf(6, 2));

            Assert.IsTrue(editor.Remove(cards[0].Id).Success);
            Assert.AreEqual(1, editor.CountOf(cards[0].Id));
            Assert.IsTrue(editor.Remove(cards[0].Id).Success);

            Assert.AreEqual(0, editor.CountOf(cards[0].Id));
            Assert.IsFalse(editor.Entries.Any(entry => entry.cardId == cards[0].Id), "Строка без копий не остаётся в колоде");
            Assert.IsFalse(editor.Remove(cards[0].Id).Success, "Карты, которой нет, не убрать");
            Assert.AreEqual(10, editor.TotalCards);
        }

        [Test]
        public void Add_LockedOrUnknownCard_IsRefused()
        {
            DeckEditor editor = Editor(new DeckList());

            ActionResult lockedResult = editor.Add(locked.Id);
            ActionResult unknownResult = editor.Add("no_such_card");

            Assert.IsFalse(lockedResult.Success);
            StringAssert.Contains("не открыта", lockedResult.Reason);
            Assert.IsFalse(unknownResult.Success);
            Assert.IsFalse(editor.Add(null).Success);
            Assert.AreEqual(0, editor.TotalCards);
            Assert.IsFalse(editor.IsDirty, "Отказ ничего не меняет");
        }

        [Test]
        public void Add_ThirdCopy_IsRefused()
        {
            DeckEditor editor = Editor(new DeckList());
            editor.Add(cards[0].Id);
            editor.Add(cards[0].Id);

            ActionResult third = editor.Add(cards[0].Id);

            Assert.IsFalse(third.Success);
            StringAssert.Contains("не больше 2 копий", third.Reason);
            Assert.AreEqual(2, editor.CountOf(cards[0].Id));
        }

        [Test]
        public void Add_BeyondMaximumSize_IsRefused()
        {
            DeckEditor editor = Editor(DeckOf(10, 2));
            Assert.AreEqual(20, editor.TotalCards);

            ActionResult result = editor.Add(cards[10].Id);

            Assert.IsFalse(result.Success);
            StringAssert.Contains("20", result.Reason);
            Assert.AreEqual(20, editor.TotalCards);
        }

        // ---------------------------------------------------------------- Проверка перед боем

        [Test]
        public void DeckBelowMinimum_CannotBeSaved_OrTakenIntoBattle()
        {
            DeckEditor editor = Editor(DeckOf(5, 2));

            ActionResult confirm = editor.CanConfirm();
            BattleDeck battleDeck = editor.PrepareBattleDeck(out ActionResult prepare);

            Assert.IsFalse(confirm.Success);
            StringAssert.Contains("не меньше 12", confirm.Reason);
            Assert.IsNull(battleDeck);
            Assert.IsFalse(prepare.Success);
            Assert.IsFalse(BattleDeck.TryCreate(DeckOf(5, 2), registry, collection, rules, out _, out DeckValidationResult validation));
            Assert.IsTrue(validation.Has(DeckIssueKind.TooFewCards));
        }

        [Test]
        public void ValidDeck_PassesValidation_AndIsPrepared()
        {
            DeckEditor editor = Editor(DeckOf(6, 2));
            editor.Add(cards[6].Id);

            Assert.IsTrue(editor.Validate().IsValid);
            Assert.IsTrue(editor.CanConfirm().Success);
            BattleDeck battleDeck = editor.PrepareBattleDeck(out ActionResult result);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(13, battleDeck.Cards.Count);
            Assert.AreEqual(BattleDeck.PersonalTitle, battleDeck.Title);
        }

        [Test]
        public void ValidDeck_WithLockedCardSmuggledIn_IsNotPrepared()
        {
            DeckList deck = DeckOf(6, 2);
            deck.Add(locked.Id, 1);

            Assert.IsFalse(BattleDeck.TryCreate(deck, registry, collection, rules, out BattleDeck battleDeck, out DeckValidationResult validation));
            Assert.IsNull(battleDeck);
            Assert.IsTrue(validation.Has(DeckIssueKind.NotInCollection));
        }

        // ---------------------------------------------------------------- Сохранение и загрузка

        [Test]
        public void SavedDeck_IsLoadedBack_AfterRestart()
        {
            string directory = Path.Combine(Path.GetTempPath(), "changingcard_deck_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, ProgressStore.DefaultFileName);
            try
            {
                var defaults = new ProgressDefaults(collection.Ids, DeckOf(6, 2));
                var store = new ProgressStore(path);
                store.Load(defaults);
                DeckEditor editor = Editor(store.CreateDeck());
                editor.Remove(cards[0].Id);
                editor.Add(cards[7].Id);
                editor.Add(cards[8].Id);
                Assert.IsTrue(editor.CanConfirm().Success);
                Assert.IsTrue(store.SetDeck(editor.Snapshot()));

                var reloaded = new ProgressStore(path);
                Assert.AreEqual(ProgressLoadStatus.Loaded, reloaded.Load(defaults));
                DeckResolution resolution = PlayerDeckResolver.Resolve(reloaded.CreateDeck(), defaults.Deck, registry, reloaded.CreateCollection(), rules);

                Assert.AreEqual(DeckSource.Saved, resolution.Source);
                Assert.AreEqual(0, resolution.Notes.Count);
                Assert.AreEqual(13, resolution.Deck.TotalCards);
                Assert.AreEqual(1, resolution.Deck.CountOf(cards[0].Id));
                Assert.AreEqual(1, resolution.Deck.CountOf(cards[7].Id));
                Assert.AreEqual(1, resolution.Deck.CountOf(cards[8].Id));
                StringAssert.Contains($"\"cardId\": \"{cards[7].Id}\"", File.ReadAllText(path), "Колода хранится по постоянным Id карт");
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        // ---------------------------------------------------------------- Некорректные Id

        [Test]
        public void SavedDeck_WithInvalidEntries_IsCleanedSafely()
        {
            var saved = new DeckList(new[]
            {
                new DeckCardEntry(cards[0].Id, 2),
                new DeckCardEntry("removed_card", 2),
                new DeckCardEntry(string.Empty, 1),
                new DeckCardEntry(locked.Id, 1),
                new DeckCardEntry(cards[1].Id, 3),
                new DeckCardEntry(cards[2].Id, -1)
            });

            DeckResolution resolution = PlayerDeckResolver.Resolve(saved, DeckOf(6, 2), registry, collection, rules);

            Assert.AreEqual(DeckSource.Saved, resolution.Source, "Оставшиеся карты игрока сохраняются");
            Assert.AreEqual(2, resolution.Deck.CountOf(cards[0].Id));
            Assert.AreEqual(2, resolution.Deck.CountOf(cards[1].Id), "Лишняя копия срезана до лимита");
            Assert.AreEqual(0, resolution.Deck.CountOf(locked.Id), "Закрытая карта не попадает в колоду");
            Assert.AreEqual(0, resolution.Deck.CountOf("removed_card"));
            Assert.AreEqual(2, resolution.Deck.Entries.Count);
            Assert.AreEqual(5, resolution.Notes.Count, resolution.Notes.FirstOrDefault());
            Assert.IsTrue(resolution.Notes.Any(note => note.Contains("removed_card")));
        }

        [Test]
        public void SavedDeck_OverMaximum_IsTrimmed()
        {
            DeckList saved = DeckOf(12, 2);

            DeckList cleaned = PlayerDeckResolver.Sanitize(saved, registry, collection, rules, new List<string>());

            Assert.AreEqual(20, cleaned.TotalCards);
            Assert.IsTrue(new DeckValidator(rules, registry).Validate(cleaned, collection).IsValid);
        }

        [Test]
        public void EmptyOrFullyInvalidSave_FallsBackToStarterDeck_ThenToCollection()
        {
            var garbage = new DeckList(new[] { new DeckCardEntry("gone", 2), new DeckCardEntry(locked.Id, 2) });

            DeckResolution starter = PlayerDeckResolver.Resolve(garbage, DeckOf(6, 2), registry, collection, rules);
            DeckResolution generated = PlayerDeckResolver.Resolve(new DeckList(), new DeckList(new[] { new DeckCardEntry("gone", 12) }),
                                                                  registry, collection, rules);

            Assert.AreEqual(DeckSource.Starter, starter.Source);
            Assert.AreEqual(12, starter.Deck.TotalCards);
            Assert.AreEqual(DeckSource.Generated, generated.Source);
            Assert.IsTrue(new DeckValidator(rules, registry).Validate(generated.Deck, collection).IsValid, "Собранная колода допустима");
            Assert.IsTrue(generated.Deck.Entries.All(entry => collection.Contains(entry.cardId)));
        }

        [Test]
        public void InvalidIds_InSaveFile_AreHandledWithoutErrors()
        {
            string directory = Path.Combine(Path.GetTempPath(), "changingcard_deck_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, ProgressStore.DefaultFileName);
            try
            {
                File.WriteAllText(path, "{ \"saveVersion\": 1, \"wins\": 1, \"unlockedCardIds\": [\"" + cards[0].Id + "\", \"ghost\"], " +
                                        "\"deckCards\": [ { \"cardId\": \"ghost\", \"copies\": 2 }, { \"cardId\": \"" + cards[0].Id + "\", \"copies\": 2 }, { \"copies\": 1 } ] }");
                var store = new ProgressStore(path);
                Assert.AreEqual(ProgressLoadStatus.Loaded, store.Load());

                DeckResolution resolution = PlayerDeckResolver.Resolve(store.CreateDeck(), DeckOf(6, 2), registry, store.CreateCollection(), rules);

                Assert.AreEqual(DeckSource.Saved, resolution.Source);
                Assert.AreEqual(2, resolution.Deck.TotalCards, "Осталась только открытая существующая карта");
                Assert.AreEqual(2, resolution.Notes.Count);
                DeckEditor editor = Editor(resolution.Deck, store.CreateCollection());
                Assert.IsFalse(editor.CanConfirm().Success, "Слишком маленькую колоду в бой не взять, пока игрок её не дополнит");
                Assert.AreEqual(1, store.Data.wins, "Остальной прогресс не тронут");
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        // ---------------------------------------------------------------- Передача в бой

        [Test]
        public void Battle_UsesExactlyThePreparedDeck()
        {
            DeckList chosen = DeckOf(5, 2);
            chosen.Add(cards[9].Id, 2);
            chosen.Add(cards[10].Id, 1);
            chosen.Add(cards[11].Id, 1);
            Assert.IsTrue(BattleDeck.TryCreate(chosen, registry, collection, rules, out BattleDeck battleDeck, out _));
            DeckDefinition defaultDeck = kit.Deck("По умолчанию", BattleTestKit.Repeat(kit.Card("Чужая", 1, 1, 1), 6));
            BattleConfig config = kit.Config(defaultDeck, kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)));

            var engine = new BattleEngine(config, null, 3, battleDeck);
            engine.StartBattle();

            Assert.AreEqual(14, engine.Player.Hand.Count + engine.Player.Deck.Count, "В бою ровно 14 карт выбранной колоды");
            foreach (CardInstance card in engine.Player.Hand)
            {
                Assert.IsTrue(chosen.CountOf(card.Definition.Id) > 0, $"{card.Definition.DisplayName} — из выбранной колоды");
            }

            foreach (DeckCardEntry entry in chosen.Entries)
            {
                CardDefinition card = registry.Find(entry.cardId);
                int inHand = engine.Player.Hand.Count(instance => instance.Definition == card);
                Assert.AreEqual(entry.copies, inHand + engine.Player.Deck.CountOf(card), card.DisplayName);
            }

            Assert.AreEqual(BattleDeck.PersonalTitle, engine.Player.Deck.DisplayName);
            Assert.AreEqual(12 - 4, engine.Boss.Deck.Count, "Колода босса не изменилась");
        }

        [Test]
        public void Battle_WithoutPreparedDeck_StillUsesConfigDeck()
        {
            CardDefinition fighter = kit.Card("Боец", 1, 1, 2);
            BattleConfig config = kit.Config(kit.Deck("По умолчанию", BattleTestKit.Repeat(fighter, 6)), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)));

            var engine = new BattleEngine(config, null, 3);
            engine.StartBattle();

            Assert.AreEqual(12, engine.Player.Hand.Count + engine.Player.Deck.Count);
            Assert.AreEqual(8, engine.Player.Deck.CountOf(fighter));
            Assert.AreEqual("По умолчанию", engine.Player.Deck.DisplayName);
        }

        // ---------------------------------------------------------------- Подготовка

        private DeckEditor Editor(DeckList initial, CardCollection owned = null)
        {
            return new DeckEditor(registry, owned ?? collection, rules, initial);
        }

        /// <summary>Первые distinct карт по copies копий.</summary>
        private DeckList DeckOf(int distinct, int copies)
        {
            var deck = new DeckList();
            for (int i = 0; i < distinct; i++)
            {
                deck.Add(cards[i].Id, copies);
            }

            return deck;
        }
    }
}
