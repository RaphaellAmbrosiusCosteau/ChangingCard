using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Проверки круговорота карт стороны (<see cref="SideState"/>): колода → рука → поле → сброс → колода.
    /// Добор берёт ту же карту боя из колоды, погибшая карта уходит в сброс, в начале раунда пустая колода пополняется
    /// перемешанным сбросом — у игрока и босса независимо; карты не дублируются, не теряются и не создаются заново.
    /// </summary>
    public sealed class DeckCycleTests
    {
        private BattleTestKit kit;
        private CardDefinition fighter;

        [SetUp]
        public void SetUp()
        {
            kit = new BattleTestKit();
            fighter = kit.Card("Боец", 1, 1, 3);
        }

        [TearDown]
        public void TearDown()
        {
            kit.Dispose();
        }

        // 1
        [Test]
        public void Draw_MovesTheSameCardFromDeckToHand()
        {
            BattleEngine engine = kit.QuietBattle(fighter);
            Assert.AreEqual(12, engine.Player.AllCards.Count(), "Все карты колоды созданы в начале боя");
            List<CardInstance> deckBefore = engine.Player.Deck.Cards.ToList();
            int handBefore = engine.Player.Hand.Count;

            engine.EndPlayerTurn();

            BattleEvent drawn = engine.DrainEvents().Single(e => e.Type == BattleEventType.CardDrawn && e.Side == BattleSide.Player);
            CollectionAssert.Contains(deckBefore, drawn.Card, "В руку пришла карта из колоды, а не новая");
            Assert.AreEqual(CardZone.Hand, engine.Player.ZoneOf(drawn.Card));
            Assert.IsFalse(engine.Player.Deck.Contains(drawn.Card), "Взятая карта покинула колоду");
            Assert.AreEqual(deckBefore.Count - 1, engine.Player.Deck.Count);
            Assert.AreEqual(drawn.Amount, engine.Player.Deck.Count);
            Assert.AreEqual(handBefore + 1, engine.Player.Hand.Count);
            Assert.AreEqual(12, engine.Player.AllCards.Count());
            AssertEachCardInOneZone(engine, "После добора");
        }

        // 2
        [Test]
        public void Play_MovesCardFromHandToBoard_AndItStaysThereBetweenRounds()
        {
            BattleEngine engine = kit.QuietBattle(fighter);
            CardInstance card = engine.Player.Hand[0];

            Assert.IsTrue(engine.PlayCard(card, 2).Success);

            Assert.AreEqual(CardZone.Board, engine.Player.ZoneOf(card));
            Assert.AreSame(card, engine.Player.GetLane(2));
            Assert.AreEqual(2, card.Lane);
            Assert.AreEqual(1, card.PlacedRound);
            CollectionAssert.DoesNotContain(engine.Player.Hand.ToList(), card);
            Assert.IsFalse(engine.Player.Deck.Contains(card));
            Assert.IsEmpty(engine.Player.DiscardCards);

            engine.EndPlayerTurn();
            engine.EndPlayerTurn();

            Assert.AreEqual(3, engine.Round);
            Assert.AreSame(card, engine.Player.GetLane(2), "Выжившая карта остаётся на поле между раундами");
            Assert.AreEqual(CardZone.Board, engine.Player.ZoneOf(card));
            AssertEachCardInOneZone(engine, "После двух раундов");
        }

        // 3
        [Test]
        public void DestroyedCard_GoesToDiscard_LosingOnlyBoardEffects()
        {
            BattleEngine engine = kit.QuietBattle(fighter);
            CardInstance card = engine.Player.Hand[0];
            engine.PlayCard(card, 1);
            engine.ApplyShield(card, 2);
            engine.GrantEvade(card, 1);
            card.AttackBonus = 2;
            engine.DrainEvents();

            Kill(engine, card);

            BattleEvent destroyed = engine.DrainEvents().Single(e => e.Type == BattleEventType.CardDestroyed);
            Assert.AreSame(card, destroyed.Card);
            Assert.AreEqual(1, destroyed.Lane);
            Assert.AreEqual(CardZone.Discard, engine.Player.ZoneOf(card));
            CollectionAssert.AreEqual(new[] { card }, engine.Player.DiscardCards.ToArray());
            Assert.IsNull(engine.Player.GetLane(1));
            Assert.AreEqual(-1, card.Lane);
            Assert.AreEqual(0, card.Shield, "Щит действует только на поле");
            Assert.AreEqual(0, card.EvadeCharges, "Уклонение действует только на поле");
            Assert.AreEqual(2, card.AttackBonus, "Пока карта в сбросе, её состояние сохраняется");
            AssertEachCardInOneZone(engine, "После гибели");
        }

        // 4
        [Test]
        public void RoundStart_EmptyDeck_ShufflesDiscardIntoDeck_BeforeDraw()
        {
            BattleEngine engine = SmallBattle();
            Assert.AreEqual(0, engine.Player.Deck.Count, "Все 4 карты уже в руке");
            CardInstance first = engine.Player.Hand[0];
            CardInstance second = engine.Player.Hand[1];
            engine.PlayCard(first, 0);
            engine.PlayCard(second, 1);
            Kill(engine, first, second);

            Assert.AreEqual(0, engine.Player.Deck.Count, "Посреди раунда сброс в колоду не возвращается");
            Assert.AreEqual(2, engine.Player.DiscardCards.Count);
            engine.DrainEvents();

            engine.EndPlayerTurn();

            List<BattleEvent> events = engine.DrainEvents();
            int roundStart = events.FindIndex(e => e.Type == BattleEventType.RoundStarted);
            BattleEvent reshuffle = events.Single(e => e.Type == BattleEventType.DeckReshuffled && e.Side == BattleSide.Player);
            BattleEvent draw = events.Single(e => e.Type == BattleEventType.CardDrawn && e.Side == BattleSide.Player);
            Assert.Greater(events.IndexOf(reshuffle), roundStart, "Перемешивание — в начале нового раунда");
            Assert.Greater(events.IndexOf(draw), events.IndexOf(reshuffle), "Сначала сброс становится колодой, потом добор");
            Assert.AreEqual(2, reshuffle.Amount);
            Assert.AreEqual(2, reshuffle.ValueAfter);

            CollectionAssert.Contains(new[] { first, second }, draw.Card, "Добрана карта бывшего сброса");
            CardInstance other = draw.Card == first ? second : first;
            Assert.AreEqual(CardZone.Deck, engine.Player.ZoneOf(other));
            Assert.AreEqual(1, engine.Player.Deck.Count);
            Assert.IsEmpty(engine.Player.DiscardCards);
            Assert.AreEqual(4, engine.Player.AllCards.Count(), "Новых карт не появилось");
            AssertEachCardInOneZone(engine, "После перемешивания");
        }

        [Test]
        public void RoundStart_DeckNotEmpty_DiscardStaysInDiscard()
        {
            BattleEngine engine = kit.QuietBattle(fighter);
            CardInstance card = engine.Player.Hand[0];
            engine.PlayCard(card, 0);
            Kill(engine, card);
            engine.DrainEvents();

            engine.EndPlayerTurn();

            Assert.IsFalse(engine.DrainEvents().Any(e => e.Type == BattleEventType.DeckReshuffled));
            Assert.AreEqual(CardZone.Discard, engine.Player.ZoneOf(card));
            Assert.AreEqual(12 - 4 - 1, engine.Player.Deck.Count);
        }

        // 5
        [Test]
        public void DeckAndDiscardEmpty_NoCardsAppear_NoFatigue()
        {
            BattleConfig config = kit.Config(kit.Deck("A", fighter), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)));
            var engine = new BattleEngine(config, null, 3);
            engine.StartBattle();
            engine.DrainEvents();
            Assert.AreEqual(2, engine.Player.Hand.Count, "Колода из двух карт: стартовая рука неполная");
            Assert.AreEqual(0, engine.Player.Deck.Count);
            Assert.IsEmpty(engine.Player.DiscardCards);

            for (int i = 0; i < 3; i++)
            {
                engine.EndPlayerTurn();
                List<BattleEvent> events = engine.DrainEvents();
                Assert.IsFalse(events.Any(e => e.Side == BattleSide.Player && (e.Type == BattleEventType.CardDrawn || e.Type == BattleEventType.DeckReshuffled
                                                                                || e.Type == BattleEventType.CardCreated)));
                StringAssert.Contains("колода пуста", events.Single(e => e.Type == BattleEventType.DrawSkipped && e.Side == BattleSide.Player).Message);
            }

            Assert.AreEqual(2, engine.Player.AllCards.Count());
            Assert.AreEqual(2, engine.Player.Hand.Count);
            Assert.AreEqual(20, engine.Player.Health, "Пустая колода не наносит урона");
            Assert.IsFalse(engine.IsFinished);
        }

        // 6
        [Test]
        public void PlayerAndBossDecks_CycleIndependently()
        {
            // Пуста колода игрока: перемешивается только его сброс.
            var engine = new BattleEngine(kit.Config(kit.Deck("A", fighter, fighter), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6))), null, 1);
            engine.StartBattle();
            Assert.AreEqual(0, engine.Player.Deck.Count);
            Assert.AreEqual(8, engine.Boss.Deck.Count);
            CardInstance mine = engine.Player.Hand[0];
            engine.PlayCard(mine, 0);
            CardInstance theirs = engine.Boss.Hand[0];
            engine.Boss.PlaceFromHand(theirs, 3, engine.Round);
            Kill(engine, mine, theirs);
            int bossDeck = engine.Boss.Deck.Count;
            engine.DrainEvents();

            engine.EndPlayerTurn();

            List<BattleEvent> events = engine.DrainEvents();
            Assert.AreEqual(1, events.Single(e => e.Type == BattleEventType.DeckReshuffled).Amount);
            Assert.AreEqual(BattleSide.Player, events.Single(e => e.Type == BattleEventType.DeckReshuffled).Side);
            Assert.AreEqual(CardZone.Hand, engine.Player.ZoneOf(mine), "Единственная карта колоды игрока снова добрана");
            Assert.AreEqual(CardZone.Discard, engine.Boss.ZoneOf(theirs), "Колода босса не пуста — его сброс не тронут");
            Assert.AreEqual(bossDeck - 1, engine.Boss.Deck.Count);

            // Пуста колода босса: перемешивается только его сброс.
            BattleConfig config = kit.Config(kit.Deck("A", BattleTestKit.Repeat(fighter, 6)), kit.Deck("Boss", kit.Unplayable, kit.Unplayable));
            var mirror = new BattleEngine(config, null, 5);
            mirror.StartBattle();
            Assert.AreEqual(0, mirror.Boss.Deck.Count);
            CardInstance myCard = mirror.Player.Hand[0];
            mirror.PlayCard(myCard, 0);
            CardInstance bossCard = mirror.Boss.Hand[0];
            mirror.Boss.PlaceFromHand(bossCard, 3, mirror.Round);
            Kill(mirror, myCard, bossCard);
            mirror.DrainEvents();

            mirror.EndPlayerTurn();

            BattleEvent bossReshuffle = mirror.DrainEvents().Single(e => e.Type == BattleEventType.DeckReshuffled);
            Assert.AreEqual(BattleSide.Boss, bossReshuffle.Side);
            Assert.AreEqual(1, bossReshuffle.Amount);
            Assert.AreEqual(CardZone.Hand, mirror.Boss.ZoneOf(bossCard));
            Assert.AreEqual(CardZone.Discard, mirror.Player.ZoneOf(myCard));
            AssertEachCardInOneZone(engine, "Колода игрока");
            AssertEachCardInOneZone(mirror, "Колода босса");
        }

        // 7
        [Test]
        public void LongBattles_CardsCycle_NeverDuplicatedLostOrCreated()
        {
            CardDefinition a = kit.Card("Стажёр", 1, 2, 2);
            CardDefinition b = kit.Card("Богатырь", 2, 3, 3);
            CardDefinition bossA = kit.Card("Вышибала", 1, 2, 2);
            CardDefinition bossB = kit.Card("Стрелок", 2, 3, 2);
            BattleConfig config = kit.Config(kit.Deck("Player", a, b), kit.Deck("Boss", bossA, bossB));
            int reshuffles = 0;

            for (int seed = 0; seed < 10; seed++)
            {
                var engine = new BattleEngine(config, null, seed);
                engine.StartBattle();
                // Герои не падают — бой длится, и карты успевают пройти круг несколько раз.
                engine.Player.Health = 1000;
                engine.Boss.Health = 1000;
                var playerCards = new HashSet<CardInstance>(engine.Player.AllCards);
                var bossCards = new HashSet<CardInstance>(engine.Boss.AllCards);
                Assert.AreEqual(4, playerCards.Count);
                Assert.AreEqual(4, bossCards.Count);

                for (int round = 0; round < 30 && !engine.IsFinished; round++)
                {
                    foreach (CardInstance card in engine.Player.Hand.ToList())
                    {
                        for (int lane = 0; lane < engine.Player.LaneCount; lane++)
                        {
                            if (engine.PlayCard(card, lane).Success)
                            {
                                break;
                            }
                        }
                    }

                    engine.EndPlayerTurn();
                    reshuffles += engine.DrainEvents().Count(e => e.Type == BattleEventType.DeckReshuffled);
                    string where = $"Зерно {seed}, раунд {engine.Round}";
                    AssertEachCardInOneZone(engine, where);
                    CollectionAssert.AreEquivalent(playerCards, engine.Player.AllCards.ToList(), $"{where}: у игрока те же карты боя");
                    CollectionAssert.AreEquivalent(bossCards, engine.Boss.AllCards.ToList(), $"{where}: у босса те же карты боя");
                }
            }

            Assert.Greater(reshuffles, 0, "Сброс действительно возвращался в колоду");
        }

        // 8
        [Test]
        public void CardState_KeptOnBoardAndInDiscard_FreshAfterReturningToDeck()
        {
            // Активируемая способность сама не срабатывает: её счётчик меняет только тест.
            var recall = new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.ReturnFromDiscard, AbilityTarget.ChosenOwnDiscard).WithLimits(2);
            CardDefinition medic = kit.CardWith("Знахарь", 1, 1, 3, recall);
            BattleConfig config = kit.Config(kit.Deck("A", medic, medic), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)));
            var engine = new BattleEngine(config, null, 2);
            engine.StartBattle();
            CardInstance card = engine.Player.Hand[0];
            int id = card.Id;
            Assert.IsNotEmpty(card.Abilities);

            engine.PlayCard(card, 0);
            card.AttackBonus = 2;
            card.Weakness = 1;
            engine.ApplyShield(card, 1);
            card.Abilities[0].UsesThisBattle = 1;
            engine.EndPlayerTurn();

            Assert.AreSame(card, engine.Player.GetLane(0));
            Assert.AreEqual(2, card.AttackBonus, "Усиление на поле сохраняется между раундами");
            Assert.AreEqual(1, card.Weakness);
            Assert.AreEqual(0, card.Shield, "Щит до конца раунда снят");
            Assert.AreEqual(1, card.Abilities[0].UsesThisBattle);

            Kill(engine, card);
            Assert.AreEqual(2, card.AttackBonus, "В сбросе состояние ещё сохранено");
            Assert.AreEqual(0, engine.Player.Deck.Count);
            engine.DrainEvents();

            engine.EndPlayerTurn();

            BattleEvent draw = engine.DrainEvents().Single(e => e.Type == BattleEventType.CardDrawn && e.Side == BattleSide.Player);
            Assert.AreSame(card, draw.Card, "Из сброса через колоду в руку вернулась та же карта боя");
            Assert.AreEqual(CardZone.Hand, engine.Player.ZoneOf(card));
            Assert.AreEqual(id, card.Id);
            Assert.AreSame(medic, card.Definition);
            Assert.AreEqual(BattleSide.Player, card.Owner);
            Assert.AreEqual(0, card.Generation);
            Assert.AreEqual(3, card.Health, "Как при возврате из сброса в руку: полное здоровье");
            Assert.AreEqual(3, card.MaxHealth);
            Assert.AreEqual(0, card.AttackBonus);
            Assert.AreEqual(0, card.Weakness);
            Assert.AreEqual(0, card.Shield);
            Assert.AreEqual(0, card.EvadeCharges);
            Assert.AreEqual(-1, card.Lane);
            Assert.AreEqual(0, card.PlacedRound);
            Assert.IsTrue(card.Abilities.All(ability => ability.UsesThisBattle == 0 && ability.UsesThisRound == 0 && ability.ReadyRound == 0),
                          "Счётчики способностей — как у взятой карты");
        }

        [Test]
        public void CopyCard_CyclesAsTheSameInstance_NoNewCopiesCreated()
        {
            BattleEngine engine = SmallBattle();
            CardInstance original = engine.Player.Hand[0];
            CardInstance copy = engine.CreateCopy(original, 1, false);
            engine.PlayCard(copy, 0);
            Kill(engine, copy);
            engine.DrainEvents();

            engine.EndPlayerTurn();

            List<BattleEvent> events = engine.DrainEvents();
            Assert.IsFalse(events.Any(e => e.Type == BattleEventType.CardCreated), "Круговорот не создаёт копий");
            Assert.AreSame(copy, events.Single(e => e.Type == BattleEventType.CardDrawn && e.Side == BattleSide.Player).Card);
            Assert.AreEqual(1, copy.Generation, "Копия остаётся копией");
            Assert.AreEqual(5, engine.Player.AllCards.Count(), "4 карты колоды и одна копия");
            AssertEachCardInOneZone(engine, "Копия прошла круг");
        }

        // 9
        [Test]
        public void AfterBossPhaseChange_ZonesKept_AndBothDecksStillCycle()
        {
            BattleConfig config = kit.Config(kit.Deck("A", fighter, fighter), kit.Deck("Boss", kit.Unplayable, kit.Unplayable));
            config.Boss.ConfigurePhases(BattleTestKit.Phases(3, 50));
            var engine = new BattleEngine(config, null, 1);
            engine.StartBattle();
            CardInstance keeper = engine.Player.Hand[0];
            engine.PlayCard(keeper, 0);
            CardInstance fallen = engine.Player.Hand[0];
            engine.PlayCard(fallen, 1);
            CardInstance bossFallen = engine.Boss.Hand[0];
            engine.Boss.PlaceFromHand(bossFallen, 2, engine.Round);
            Kill(engine, fallen, bossFallen);
            CardInstance bomb = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Динамит", 1, 0, 1, CardAbility.DirectDamageOnPlay, 10));
            engine.DrainEvents();

            Assert.IsTrue(engine.PlayCard(bomb, 3).Success);

            Assert.AreEqual(1, engine.BossPhases.CurrentIndex, "Началась вторая фаза");
            Assert.AreEqual(CardZone.Discard, engine.Player.ZoneOf(fallen), "Переход фазы не трогает сброс");
            Assert.AreEqual(CardZone.Discard, engine.Boss.ZoneOf(bossFallen));
            Assert.AreEqual(0, engine.Player.Deck.Count);
            Assert.AreEqual(0, engine.Boss.Deck.Count);
            engine.DrainEvents();

            engine.EndPlayerTurn();

            List<BattleEvent> events = engine.DrainEvents();
            Assert.AreEqual(1, events.Single(e => e.Type == BattleEventType.DeckReshuffled && e.Side == BattleSide.Player).Amount);
            Assert.AreEqual(1, events.Single(e => e.Type == BattleEventType.DeckReshuffled && e.Side == BattleSide.Boss).Amount);
            Assert.IsFalse(engine.IsFinished);
            Assert.AreEqual(1, engine.BossPhases.CurrentIndex, "Круговорот не меняет фазу");
            Assert.AreSame(keeper, engine.Player.GetLane(0), "Карта на поле пережила переход фазы и новый раунд");
            Assert.AreSame(bomb, engine.Player.GetLane(3));
            Assert.AreEqual(CardZone.Hand, engine.Player.ZoneOf(fallen));
            Assert.AreEqual(CardZone.Hand, engine.Boss.ZoneOf(bossFallen));
            AssertEachCardInOneZone(engine, "После фазы и перемешивания");
        }

        [Test]
        public void Stalemate_NotDeclared_WhileDiscardCanReturnToDeck()
        {
            BattleConfig config = kit.Config(kit.Deck("Empty"), kit.Deck("BossEmpty"));
            var engine = new BattleEngine(config, null, 1);
            engine.StartBattle();
            CardInstance card = BattleTestKit.GiveToHand(engine, BattleSide.Player, fighter);
            engine.PlayCard(card, 0);
            Kill(engine, card);
            Assert.IsFalse(engine.IsStalemate(), "Колода и рука пусты, но сброс вернётся в колоду");

            engine.EndPlayerTurn();

            Assert.IsFalse(engine.IsFinished);
            Assert.AreEqual(CardZone.Hand, engine.Player.ZoneOf(card), "Карта вернулась через колоду");
        }

        /// <summary>
        /// Колоды по 4 карты: после старта (3 + 1) у обеих сторон колода пуста и всё в руке. Босс своих карт не разыгрывает.
        /// </summary>
        private BattleEngine SmallBattle()
        {
            BattleConfig config = kit.Config(kit.Deck("A", fighter, fighter), kit.Deck("Boss", kit.Unplayable, kit.Unplayable));
            var engine = new BattleEngine(config, null, 1);
            engine.StartBattle();
            engine.DrainEvents();
            return engine;
        }

        private static void Kill(BattleEngine engine, params CardInstance[] cards)
        {
            foreach (CardInstance card in cards)
            {
                card.Health = 0;
            }

            engine.RemoveDeadCards();
        }

        /// <summary>
        /// Каждая карта стороны лежит ровно в одной своей зоне и не попадает к противнику.
        /// </summary>
        private static void AssertEachCardInOneZone(BattleEngine engine, string where)
        {
            foreach (SideState side in new[] { engine.Player, engine.Boss })
            {
                List<CardInstance> all = side.AllCards.ToList();
                Assert.AreEqual(all.Count, all.Distinct().Count(), $"{where}: карта не лежит в двух зонах сразу ({side.Side})");
                SideState opponent = engine.GetOpponent(side.Side);
                foreach (CardInstance card in all)
                {
                    Assert.AreEqual(side.Side, card.Owner, $"{where}: {card} лежит у своего владельца");
                    Assert.AreNotEqual(CardZone.None, side.ZoneOf(card), $"{where}: {card}");
                    Assert.AreEqual(CardZone.None, opponent.ZoneOf(card), $"{where}: {card} не попала к противнику");
                    Assert.AreEqual(side.ZoneOf(card) == CardZone.Board, card.IsOnBoard, $"{where}: {card} — линия соответствует зоне");
                }
            }
        }
    }
}
