using System.Linq;
using NUnit.Framework;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Реестр карт, коллекция игрока, личная колода и правила её состава — без ассетов проекта.
    /// </summary>
    public sealed class CardCollectionTests
    {
        private BattleTestKit kit;

        [SetUp]
        public void SetUp()
        {
            kit = new BattleTestKit();
        }

        [TearDown]
        public void TearDown()
        {
            kit.Dispose();
        }

        // ---------------------------------------------------------------- Идентификаторы и реестр

        [Test]
        public void IdReport_FindsMissingIds_Duplicates_AndNullEntries()
        {
            CardDefinition first = kit.Card("Первая", 1, 1, 1);
            CardDefinition twin = kit.Card("Двойник", 1, 1, 1);
            CardDefinition nameless = kit.Card("Без Id", 1, 1, 1);
            twin.AssignId(first.Id);
            nameless.AssignId(string.Empty);
            nameless.name = "Card_Nameless";

            CardIdReport report = CardIdReport.Inspect(new[] { first, twin, nameless, null, first });

            Assert.IsFalse(report.IsValid);
            CollectionAssert.AreEqual(new[] { nameless }, report.MissingIds);
            Assert.AreEqual(1, report.Duplicates.Count, "Повтор той же карты дубликатом не считается");
            CollectionAssert.AreEquivalent(new[] { first, twin }, report.Duplicates[first.Id]);
            Assert.AreEqual(1, report.NullEntries);
            string text = report.Describe();
            StringAssert.Contains("нет Id: " + nameless.name, text);
            StringAssert.Contains(first.Id, text);
        }

        [Test]
        public void IdReport_IsValid_ForUniqueIds()
        {
            CardIdReport report = CardIdReport.Inspect(new[] { kit.Card("A", 1, 1, 1), kit.Card("B", 1, 1, 1) });
            Assert.IsTrue(report.IsValid, report.Describe());
        }

        [Test]
        public void Registry_FindsById_RegardlessOfNameAndOrder()
        {
            CardDefinition a = kit.Card("Карта", 1, 1, 1);
            CardDefinition b = kit.Card("Карта", 2, 2, 2);
            a.AssignId("alpha");
            b.AssignId("beta");
            a.name = "Переименованный файл";

            CardRegistry registry = kit.Catalog(b, a).CreateRegistry();

            Assert.AreEqual(a, registry.Find("alpha"));
            Assert.AreEqual(b, registry.Find("beta"));
            Assert.IsNull(registry.Find("Карта"), "Поиск идёт по Id, а не по названию");
            Assert.IsNull(registry.Find(null));
            Assert.IsFalse(registry.Contains(string.Empty));
            Assert.AreEqual(2, registry.Count);
        }

        [Test]
        public void Registry_SkipsInvalidCards_AndReportsThem()
        {
            CardDefinition first = kit.Card("Первая", 1, 1, 1);
            CardDefinition twin = kit.Card("Двойник", 1, 1, 1);
            CardDefinition nameless = kit.Card("Без Id", 1, 1, 1);
            twin.AssignId(first.Id);
            nameless.AssignId(null);

            CardRegistry registry = kit.Catalog(first, twin, nameless, null).CreateRegistry();

            Assert.AreEqual(1, registry.Count);
            Assert.AreEqual(first, registry.Find(first.Id), "При повторе остаётся первая карта");
            Assert.IsFalse(registry.Report.IsValid);
        }

        // ---------------------------------------------------------------- Коллекция и личная колода

        [Test]
        public void Collection_FromDecks_HasEachCardOnce_AndUnlockIsIdempotent()
        {
            CardDefinition a = kit.Card("A", 1, 1, 1);
            CardDefinition b = kit.Card("B", 1, 1, 1);
            CardDefinition c = kit.Card("C", 1, 1, 1);

            CardCollection collection = CardCollection.FromDecks(new[] { kit.Deck("1", a, b), kit.Deck("2", b), null });

            CollectionAssert.AreEqual(new[] { a.Id, b.Id }, collection.Ids);
            Assert.IsFalse(collection.Contains(c.Id));
            Assert.IsTrue(collection.Unlock(c.Id));
            Assert.IsFalse(collection.Unlock(c.Id), "Повторное открытие ничего не меняет");
            Assert.IsFalse(collection.Unlock(string.Empty));
            Assert.AreEqual(3, collection.Count);
        }

        [Test]
        public void DeckList_FromTemplate_KeepsCopies_AndExpandsToBattleCards()
        {
            CardDefinition a = kit.Card("A", 1, 1, 1);
            CardDefinition b = kit.Card("B", 1, 1, 1);
            DeckDefinition template = kit.Deck("Шаблон", a, b, a);

            DeckList deck = DeckList.FromDefinition(template);

            Assert.AreEqual(2, deck.Entries.Count, "Строки с одинаковой картой объединяются");
            Assert.AreEqual(4, deck.CountOf(a.Id));
            Assert.AreEqual(2, deck.CountOf(b.Id));
            Assert.AreEqual(6, deck.TotalCards);
            CollectionAssert.AreEquivalent(template.ExpandCards(), deck.ExpandCards(kit.Catalog(a, b).CreateRegistry()),
                                           "Колода для боя совпадает с развёрнутым шаблоном");
        }

        [Test]
        public void DeckList_ToEntries_ReturnsIndependentCopy()
        {
            var deck = new DeckList(new[] { new DeckCardEntry("a", 2), new DeckCardEntry("a", 1), null });
            var entries = deck.ToEntries();
            entries[0].copies = 99;

            Assert.AreEqual(1, entries.Count);
            Assert.AreEqual(3, deck.CountOf("a"));
        }

        // ---------------------------------------------------------------- Правила состава

        [Test]
        public void Validator_AcceptsDeck_WithinSizeAndCopyLimits_FromCollection()
        {
            Fixture fixture = CreateFixture(out CardDefinition[] cards);
            DeckList deck = DeckOf(cards, 2, 6);

            DeckValidationResult result = fixture.Validator.Validate(deck, fixture.Collection);

            Assert.IsTrue(result.IsValid, string.Join("; ", result.Issues.Select(issue => issue.Message)));
            Assert.AreEqual(12, result.TotalCards);
        }

        [Test]
        public void Validator_RejectsTooFewAndTooManyCards()
        {
            Fixture fixture = CreateFixture(out CardDefinition[] cards);

            DeckValidationResult small = fixture.Validator.Validate(DeckOf(cards, 2, 5), fixture.Collection);
            DeckValidationResult large = fixture.Validator.Validate(DeckOf(cards, 2, 8), fixture.Collection);

            Assert.IsTrue(small.Has(DeckIssueKind.TooFewCards));
            Assert.AreEqual(10, small.Issues[0].Actual);
            Assert.AreEqual(12, small.Issues[0].Limit);
            Assert.IsTrue(large.Has(DeckIssueKind.TooManyCards));
            Assert.AreEqual(16, large.Issues[0].Actual);
            Assert.AreEqual(14, large.Issues[0].Limit);
        }

        [Test]
        public void Validator_RejectsCopiesOverLimit_AndNonPositiveCopies()
        {
            Fixture fixture = CreateFixture(out CardDefinition[] cards);
            DeckList deck = DeckOf(cards, 2, 5);
            deck.Add(cards[0].Id, 1);
            deck.Add(cards[5].Id, -2);
            deck.Add(cards[6].Id, 2);
            deck.Add(cards[7].Id, 0);

            DeckValidationResult result = fixture.Validator.Validate(deck, fixture.Collection);

            DeckIssue tooMany = result.Issues.Single(issue => issue.Kind == DeckIssueKind.TooManyCopies);
            Assert.AreEqual(cards[0].Id, tooMany.CardId);
            Assert.AreEqual(3, tooMany.Actual);
            Assert.AreEqual(2, tooMany.Limit);
            CollectionAssert.AreEquivalent(new[] { cards[5].Id, cards[7].Id },
                                           result.Issues.Where(issue => issue.Kind == DeckIssueKind.InvalidCopies).Select(issue => issue.CardId));
        }

        [Test]
        public void Validator_RejectsCardsMissingFromCollection_AndUnknownIds()
        {
            Fixture fixture = CreateFixture(out CardDefinition[] cards);
            CardDefinition locked = cards[7];
            DeckList deck = DeckOf(cards, 2, 5);
            deck.Add(locked.Id, 1);
            deck.Add("no_such_card", 1);
            deck.Add(string.Empty, 1);

            DeckValidationResult result = fixture.Validator.Validate(deck, fixture.Collection.WithLocked(locked.Id));

            Assert.AreEqual(locked.Id, result.Issues.Single(issue => issue.Kind == DeckIssueKind.NotInCollection).CardId);
            Assert.AreEqual("no_such_card", result.Issues.Single(issue => issue.Kind == DeckIssueKind.UnknownCard).CardId);
            Assert.IsTrue(result.Has(DeckIssueKind.MissingCardId));
            Assert.IsFalse(result.Has(DeckIssueKind.TooFewCards), "13 карт в пределах 12–14");
            StringAssert.Contains(locked.DisplayName, result.Issues.Single(issue => issue.Kind == DeckIssueKind.NotInCollection).Message);
        }

        [Test]
        public void Validator_TakesLimitsFromRules()
        {
            Fixture fixture = CreateFixture(out CardDefinition[] cards);
            DeckList deck = DeckOf(cards, 3, 2);
            var loose = new DeckValidator(new DeckRules(4, 6, 3), fixture.Registry);

            Assert.IsFalse(fixture.Validator.Validate(deck, fixture.Collection).IsValid, "По правилам 12–14 / 2 копии колода из 6 недопустима");
            Assert.IsTrue(loose.Validate(deck, fixture.Collection).IsValid, "По правилам 4–6 / 3 копии та же колода допустима");
            Assert.AreEqual(6, new DeckRules(6, 3, 0).MaxDeckSize, "Максимум не меньше минимума");
            Assert.AreEqual(1, new DeckRules(6, 3, 0).MaxCopiesPerCard);
        }

        // ---------------------------------------------------------------- Подготовка

        private sealed class Fixture
        {
            public CardRegistry Registry;
            public CardCollection Collection;
            public DeckValidator Validator;
        }

        /// <summary>
        /// 8 карт в реестре и коллекции; правила: 12–14 карт, не больше 2 копий.
        /// </summary>
        private Fixture CreateFixture(out CardDefinition[] cards)
        {
            cards = Enumerable.Range(0, 8).Select(index => kit.Card($"Карта {index}", 1, 1, 1)).ToArray();
            CardRegistry registry = kit.Catalog(cards).CreateRegistry();
            return new Fixture
            {
                Registry = registry,
                Collection = new CardCollection(cards.Select(card => card.Id)),
                Validator = new DeckValidator(new DeckRules(12, 14, 2), registry)
            };
        }

        private static DeckList DeckOf(CardDefinition[] cards, int copies, int distinct)
        {
            var deck = new DeckList();
            for (int i = 0; i < distinct; i++)
            {
                deck.Add(cards[i].Id, copies);
            }

            return deck;
        }
    }

    internal static class CardCollectionTestExtensions
    {
        /// <summary>Копия коллекции без указанной карты.</summary>
        public static CardCollection WithLocked(this CardCollection collection, string cardId)
        {
            return new CardCollection(collection.Ids.Where(id => id != cardId));
        }
    }
}
