using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Проверки ключевых правил боя без запуска сцены.
    /// </summary>
    public sealed class BattleRulesTests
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

        // ---------------------------------------------------------------- Раздача из колоды (круговорот — DeckCycleTests)

        [Test]
        public void Start_DealsStartingHandBeforeFirstTurn_ThenDrawsOneForFirstTurn()
        {
            CardDefinition fighter = kit.Card("Боец", 1, 1, 2);
            BattleConfig config = kit.Config(kit.Deck("A", BattleTestKit.Repeat(fighter, 6)), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)), null,
                                             kit.Consumable(ConsumableType.Heal, 3), kit.Consumable(ConsumableType.EnergySnack, 2));
            var engine = new BattleEngine(config, null, 7);
            engine.StartBattle();
            List<BattleEvent> events = engine.DrainEvents();

            int roundStart = events.FindIndex(e => e.Type == BattleEventType.RoundStarted);
            Assert.AreEqual(3, events.Take(roundStart).Count(e => e.Type == BattleEventType.CardDrawn && e.Side == BattleSide.Player), "Стартовая рука — до первого хода");
            Assert.AreEqual(1, events.Skip(roundStart).Count(e => e.Type == BattleEventType.CardDrawn && e.Side == BattleSide.Player), "Добор первого хода");

            Assert.AreEqual(1, engine.Round);
            Assert.AreEqual(BattlePhase.PlayerTurn, engine.Phase);
            Assert.AreEqual(4, engine.Player.Hand.Count);
            Assert.AreEqual(12 - 4, engine.Player.Deck.Count);
            Assert.AreEqual(4, engine.Boss.Hand.Count, "У босса та же раздача: 3 + 1");
            Assert.AreEqual(12 - 4, engine.Boss.Deck.Count);
            Assert.AreEqual(0, engine.Player.Discard.Count);
            Assert.AreEqual(20, engine.Player.Health);
            Assert.AreEqual(25, engine.Boss.Health);
            Assert.AreEqual(3, engine.Player.Energy, "Добор бесплатный");
            Assert.AreEqual(2, engine.Player.Offers.Count);
            Assert.AreEqual(5, engine.Player.LaneCount);
        }

        [Test]
        public void TurnStart_DrawsOneCardAutomatically_ForBothSides_WithoutEnergy()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 9, 1, 2));

            engine.EndPlayerTurn();

            Assert.AreEqual(2, engine.Round);
            Assert.AreEqual(5, engine.Player.Hand.Count);
            Assert.AreEqual(7, engine.Player.Deck.Count);
            Assert.AreEqual(5, engine.Boss.Hand.Count, "Босс сам не добирает: только 1 карта в начале хода");
            Assert.AreEqual(7, engine.Boss.Deck.Count);
            Assert.AreEqual(3 + 2, engine.Player.Energy, "Энергия на добор не тратится");
        }

        [Test]
        public void EmptyDeck_StopsDrawing_ButBattleGoesOn()
        {
            CardDefinition fighter = kit.Card("Боец", 9, 1, 2);
            BattleConfig config = kit.Config(kit.Deck("A", fighter, fighter), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)));
            var engine = new BattleEngine(config, null, 1);
            engine.StartBattle();
            Assert.AreEqual(4, engine.Player.Hand.Count);
            Assert.AreEqual(0, engine.Player.Deck.Count);
            engine.DrainEvents();

            Assert.IsTrue(engine.EndPlayerTurn().Success);

            List<BattleEvent> events = engine.DrainEvents();
            Assert.IsFalse(events.Any(e => e.Type == BattleEventType.CardDrawn && e.Side == BattleSide.Player));
            BattleEvent skipped = events.Single(e => e.Type == BattleEventType.DrawSkipped && e.Side == BattleSide.Player);
            StringAssert.Contains("колода пуста", skipped.Message);
            Assert.AreEqual(4, engine.Player.Hand.Count);
            Assert.AreEqual(2, engine.Round);
            Assert.AreEqual(BattlePhase.PlayerTurn, engine.Phase);
            Assert.IsFalse(engine.IsFinished, "Пустая колода не заканчивает бой и не наносит урона");
            Assert.AreEqual(20, engine.Player.Health);

            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(engine.EndPlayerTurn().Success);
            }

            Assert.AreEqual(0, engine.Player.Deck.Count);
            Assert.AreEqual(4, engine.Player.Hand.Count);
            Assert.IsFalse(engine.IsFinished);
        }

        [Test]
        public void FullHand_TurnDrawIsSkipped_CardStaysInDeck()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 9, 1, 2));
            while (engine.Player.Hand.Count < engine.Rules.MaxHandSize)
            {
                BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Лишняя", 9, 1, 1));
            }

            int deckBefore = engine.Player.Deck.Count;
            engine.EndPlayerTurn();

            Assert.AreEqual(engine.Rules.MaxHandSize, engine.Player.Hand.Count);
            Assert.AreEqual(deckBefore, engine.Player.Deck.Count, "Карта не сгорает, а остаётся в колоде");
            StringAssert.Contains("рука заполнена", engine.DrainEvents().Single(e => e.Type == BattleEventType.DrawSkipped && e.Side == BattleSide.Player).Message);
        }

        [Test]
        public void DestroyedCards_GoToDiscard_AndStayThereWhileDeckHasCards()
        {
            CardDefinition fighter = kit.Card("Боец", 1, 3, 3);
            BattleEngine engine = kit.QuietBattle(fighter);
            int deckBefore = engine.Player.Deck.Count;
            int bossDeckBefore = engine.Boss.Deck.Count;
            CardInstance mine = BattleTestKit.PutOnBoard(engine, BattleSide.Player, fighter, 1);
            CardInstance enemy = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Unplayable, 1);
            enemy.Health = 3;
            enemy.AttackBonus = 2;

            engine.EndPlayerTurn();

            Assert.IsNull(engine.Player.GetLane(1), "Бой одновременный: обе карты погибли");
            Assert.IsNull(engine.Boss.GetLane(1));
            Assert.AreEqual(-1, mine.Lane);
            CollectionAssert.AreEqual(new[] { fighter }, engine.Player.Discard.ToArray(), "Погибшая карта в сбросе");
            CollectionAssert.AreEqual(new[] { kit.Unplayable }, engine.Boss.Discard.ToArray());
            Assert.AreEqual(deckBefore - 1, engine.Player.Deck.Count, "Колода не пуста — сброс в неё не вернулся: минус добор нового хода");
            Assert.AreEqual(bossDeckBefore - 1, engine.Boss.Deck.Count);
        }

        // ---------------------------------------------------------------- Завершение боя, когда карт не осталось

        [Test]
        public void Stalemate_NoCardsAndNoFighters_EndsBattleByHeroHealth()
        {
            BattleOutcome Play(int bossHealth)
            {
                BattleConfig config = kit.Config(kit.Deck("Empty"), kit.Deck("BossEmpty"));
                var engine = new BattleEngine(config, null, 1);
                engine.StartBattle();
                engine.Boss.Health = bossHealth;
                Assert.IsTrue(engine.IsStalemate());
                Assert.IsTrue(engine.EndPlayerTurn().Success);
                Assert.IsTrue(engine.IsFinished, "Ни карт, ни бойцов — бой не тянется бесконечно");
                Assert.AreEqual(BattlePhase.Finished, engine.Phase);
                Assert.IsFalse(engine.EndPlayerTurn().Success);
                return engine.Outcome;
            }

            Assert.AreEqual(BattleOutcome.Victory, Play(10), "У игрока больше здоровья");
            Assert.AreEqual(BattleOutcome.Defeat, Play(25), "У босса больше здоровья");
            Assert.AreEqual(BattleOutcome.Defeat, Play(20), "Равенство — поражение, как при одновременной гибели героев");
        }

        [Test]
        public void Stalemate_NotDeclared_WhileFighterOrCardsRemain_ZeroAttackCardIsNotAFighter()
        {
            BattleConfig config = kit.Config(kit.Deck("Empty"), kit.Deck("BossEmpty"));
            var engine = new BattleEngine(config, null, 1);
            engine.StartBattle();
            BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Стена", 1, 0, 50), 0);
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Боец", 1, 1, 5), 0);

            engine.EndPlayerTurn();
            Assert.IsFalse(engine.IsFinished, "Боец на поле ещё может наносить урон");

            var withCards = new BattleEngine(kit.Config(kit.Deck("Empty"), kit.Deck("Boss", kit.Unplayable)), null, 1);
            withCards.StartBattle();
            withCards.EndPlayerTurn();
            Assert.IsFalse(withCards.IsFinished, "У босса остались карты в руке");

            var wallOnly = new BattleEngine(kit.Config(kit.Deck("Empty"), kit.Deck("BossEmpty")), null, 1);
            wallOnly.StartBattle();
            BattleTestKit.PutOnBoard(wallOnly, BattleSide.Boss, kit.Card("Стена", 1, 0, 50), 0);
            wallOnly.EndPlayerTurn();
            Assert.IsTrue(wallOnly.IsFinished, "Карта без атаки — не боец");
        }

        [Test]
        public void FullBattle_WithCyclingDecks_AlwaysFinishes_AndCardsAreNeverLostOrDuplicated()
        {
            CardDefinition a = kit.Card("Стажёр", 1, 1, 2, CardAbility.EnergyGenerator, 1);
            CardDefinition b = kit.Card("Богатырь", 3, 3, 4, CardAbility.GuardNeighbors, 1);
            CardDefinition c = kit.Card("Булат", 2, 2, 2, CardAbility.OpenLaneStrike, 2);
            CardDefinition boss1 = kit.Card("Вышибала", 2, 2, 4, CardAbility.Armor, 1);
            CardDefinition boss2 = kit.Card("Стрелок", 3, 3, 2, CardAbility.OpenLaneStrike, 1);
            BattleConfig config = kit.Config(kit.Deck("Player", a, b, c), kit.Deck("Boss", boss1, boss2), null,
                                             kit.Consumable(ConsumableType.EnergySnack, 2), kit.Consumable(ConsumableType.Heal, 3), kit.Consumable(ConsumableType.SmallDamage, 2));

            int Total(SideState side) => side.Deck.Count + side.Hand.Count + side.BoardCards.Count() + side.Discard.Count;

            for (int seed = 0; seed < 20; seed++)
            {
                var engine = new BattleEngine(config, null, seed);
                engine.StartBattle();
                for (int round = 0; round < 60 && !engine.IsFinished; round++)
                {
                    foreach (CardInstance card in engine.Player.Hand.ToList())
                    {
                        for (int lane = 0; lane < 5; lane++)
                        {
                            if (engine.PlayCard(card, lane).Success)
                            {
                                break;
                            }
                        }
                    }

                    Assert.AreEqual(6, Total(engine.Player), $"Зерно {seed}: карты игрока не теряются и не размножаются");
                    Assert.AreEqual(4, Total(engine.Boss), $"Зерно {seed}: карты босса не теряются и не размножаются");
                    if (!engine.IsFinished)
                    {
                        Assert.IsTrue(engine.EndPlayerTurn().Success);
                    }
                }

                Assert.IsTrue(engine.IsFinished, $"Бой с зерном {seed} должен закончиться за 60 раундов");
                Assert.AreEqual(BattlePhase.Finished, engine.Phase);
            }
        }

        // ---------------------------------------------------------------- Розыгрыш

        [Test]
        public void Play_RefusedOnOccupiedLaneAndWithoutEnergy()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 2, 1, 2));
            CardInstance first = engine.Player.Hand[0];
            CardInstance second = engine.Player.Hand[1];

            Assert.IsTrue(engine.PlayCard(first, 2).Success);
            Assert.AreEqual(1, engine.Player.Energy);

            engine.Player.Energy = 10;
            ActionResult occupied = engine.CanPlayAt(second, 2);
            Assert.IsFalse(occupied.Success);
            StringAssert.Contains("занята", occupied.Reason);
            engine.Player.Energy = 1;

            ActionResult noEnergy = engine.PlayCard(second, 3);
            Assert.IsFalse(noEnergy.Success);
            StringAssert.Contains("энергии", noEnergy.Reason);
            Assert.AreEqual(1, engine.Player.Energy, "Отказ не тратит энергию");
            Assert.IsTrue(engine.Player.Hand.Contains(second));
        }

        [Test]
        public void Play_LimitedToFivePerRound()
        {
            CardDefinition cheap = kit.Card("Дешёвый", 0, 1, 1);
            BattleEngine engine = kit.QuietBattle(cheap);
            engine.Player.Energy = 10;
            while (engine.Player.Hand.Count < 6)
            {
                BattleTestKit.GiveToHand(engine, BattleSide.Player, cheap);
            }

            for (int lane = 0; lane < 5; lane++)
            {
                Assert.IsTrue(engine.PlayCard(engine.Player.Hand[0], lane).Success, $"Розыгрыш {lane + 1}");
            }

            // Освобождаем линию, чтобы отказ был именно из-за лимита.
            engine.Player.MutableLanes[0].Lane = -1;
            engine.Player.MutableLanes[0] = null;
            ActionResult sixth = engine.CanPlay(engine.Player.Hand[0]);
            Assert.IsFalse(sixth.Success);
            StringAssert.Contains("Лимит", sixth.Reason);
        }

        // ---------------------------------------------------------------- Бой

        [Test]
        public void NewCard_DoesNotAttackThisRound_ButCanBeAttacked_AttacksNextRound()
        {
            CardDefinition fighter = kit.Card("Боец", 1, 3, 5);
            BattleEngine engine = kit.QuietBattle(fighter);
            CardInstance enemy = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 1, 2, 10), 0);

            Assert.IsTrue(engine.PlayCard(engine.Player.Hand[0], 0).Success);
            CardInstance mine = engine.Player.GetLane(0);
            Assert.IsFalse(engine.CanAttackThisRound(mine));

            engine.EndPlayerTurn();
            Assert.AreEqual(3, mine.Health, "Враг ударил новую карту сразу");
            Assert.AreEqual(10, enemy.Health, "Новая карта не атаковала в раунде выставления");

            engine.EndPlayerTurn();
            Assert.AreEqual(7, enemy.Health, "На следующий раунд карта атакует");
        }

        [Test]
        public void Combat_EmptyLaneHitsHero_AndVictoryStopsBattle()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 2));
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Силач", 1, 30, 5), 4);

            engine.EndPlayerTurn();

            Assert.AreEqual(0, engine.Boss.Health);
            Assert.AreEqual(BattleOutcome.Victory, engine.Outcome);
            Assert.AreEqual(BattlePhase.Finished, engine.Phase);
            Assert.IsFalse(engine.CanPlay(engine.Player.Hand[0]).Success);
            Assert.IsFalse(engine.EndPlayerTurn().Success);
        }

        [Test]
        public void Combat_PlayerHeroDeath_IsDefeat()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 2));
            CardInstance enemy = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Unplayable, 2);
            enemy.AttackBonus = 40;

            engine.EndPlayerTurn();

            Assert.AreEqual(BattleOutcome.Defeat, engine.Outcome);
            Assert.AreEqual(0, engine.Player.Health);
        }

        // ---------------------------------------------------------------- Энергия и способности

        [Test]
        public void Generator_StartsNextRound_StopsWhenDestroyed()
        {
            CardDefinition intern = kit.Card("Стажёр", 1, 1, 2, CardAbility.EnergyGenerator, 1);
            BattleEngine engine = kit.QuietBattle(intern);

            Assert.IsTrue(engine.PlayCard(engine.Player.Hand[0], 0).Success);
            Assert.AreEqual(2, engine.Player.Energy);
            engine.EndPlayerTurn();
            Assert.AreEqual(2 + 2 + 1, engine.Player.Energy, "Восстановление + генератор со следующего раунда");

            CardInstance generator = engine.Player.GetLane(0);
            CardInstance killer = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Unplayable, 0);
            killer.AttackBonus = 10;
            int before = engine.Player.Energy;
            engine.EndPlayerTurn();
            Assert.IsFalse(generator.IsOnBoard);
            Assert.AreEqual(before + 2, engine.Player.Energy, "Уничтоженный генератор больше не даёт энергию");
        }

        [Test]
        public void Energy_NeverExceedsMaximum()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 9, 0, 5));
            for (int i = 0; i < 8; i++)
            {
                engine.EndPlayerTurn();
            }

            Assert.AreEqual(engine.Rules.MaxEnergy, engine.Player.Energy);
        }

        [Test]
        public void Abilities_GuardArmorAndAura_ModifyCombat()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 2));
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Добрыня", 1, 0, 9, CardAbility.GuardNeighbors, 1), 1);
            CardInstance armored = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Щит", 1, 0, 9, CardAbility.Armor, 1), 2);
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Тимлид", 1, 0, 9, CardAbility.AllyAttackAura, 1), 3);
            CardInstance attacker = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 1, 4, 20), 2);

            Assert.AreEqual(2, engine.GetDamageReduction(armored));
            engine.EndPlayerTurn();
            Assert.AreEqual(7, armored.Health, "4 урона - 1 броня - 1 защита соседа");
            Assert.AreEqual(19, attacker.Health, "0 атаки + 1 от тимлида");
        }

        [Test]
        public void MobileCard_MovesOncePerRoundToAdjacentEmptyLane()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Айдар", 1, 2, 1, CardAbility.Mobile));
            Assert.IsTrue(engine.PlayCard(engine.Player.Hand[0], 2).Success);
            CardInstance aidar = engine.Player.GetLane(2);

            Assert.IsFalse(engine.CanMove(aidar, 4).Success);
            Assert.IsTrue(engine.MoveCard(aidar, 3).Success);
            Assert.AreEqual(3, aidar.Lane);
            Assert.IsFalse(engine.MoveCard(aidar, 2).Success, "Только раз в раунд");
        }

        // ---------------------------------------------------------------- Расходники и предметы

        [Test]
        public void ChakChak_AddsTwoCapped_OnlyOneConsumablePerRound_OffersExpire()
        {
            ConsumableDefinition chakChak = kit.Consumable(ConsumableType.EnergySnack, 2);
            ConsumableDefinition heal = kit.Consumable(ConsumableType.Heal, 3);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 2), null, chakChak, heal);
            int index = engine.Player.Offers.ToList().IndexOf(chakChak);
            engine.Player.Energy = 9;

            Assert.IsTrue(engine.UseConsumable(BattleSide.Player, index, null).Success);
            Assert.AreEqual(10, engine.Player.Energy, "Не выше максимума");
            Assert.AreEqual(0, engine.Player.Offers.Count, "Второй вариант исчезает после применения");
            Assert.IsFalse(engine.CanUseConsumable(BattleSide.Player, 0, null).Success);

            engine.EndPlayerTurn();
            Assert.AreEqual(2, engine.Player.Offers.Count, "Новый раунд — новые варианты");
            Assert.IsFalse(engine.Player.ConsumableUsedThisRound);
        }

        [Test]
        public void Consumables_ValidateTargets()
        {
            ConsumableDefinition knife = kit.Consumable(ConsumableType.SmallDamage, 2);
            ConsumableDefinition protect = kit.Consumable(ConsumableType.Protect, 2);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 2), null, knife, protect);
            CardInstance mine = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Мой", 1, 1, 3), 0);
            CardInstance enemy = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 1, 1, 3), 1);
            int knifeIndex = engine.Player.Offers.ToList().IndexOf(knife);
            int protectIndex = engine.Player.Offers.ToList().IndexOf(protect);

            Assert.IsFalse(engine.CanUseConsumable(BattleSide.Player, knifeIndex, mine).Success, "Нож — только по врагу");
            Assert.IsFalse(engine.CanUseConsumable(BattleSide.Player, protectIndex, enemy).Success, "Защита — только своей карте");
            Assert.IsTrue(engine.UseConsumable(BattleSide.Player, knifeIndex, enemy).Success);
            Assert.AreEqual(1, enemy.Health);
        }

        [Test]
        public void ActiveItem_RespectsCooldown()
        {
            ActiveItemDefinition whetstone = kit.Item("whetstone", ActiveItemType.Whetstone, 1, 2);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 2), whetstone);
            CardInstance mine = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Мой", 1, 1, 3), 0);

            Assert.IsTrue(engine.UseActiveItem(BattleSide.Player, mine).Success);
            Assert.AreEqual(2, engine.GetAttack(mine));
            Assert.AreEqual(3, engine.GetActiveItemCooldown(BattleSide.Player));
            Assert.IsFalse(engine.CanUseActiveItem(BattleSide.Player, mine).Success);

            engine.EndPlayerTurn();
            engine.EndPlayerTurn();
            Assert.IsFalse(engine.CanUseActiveItem(BattleSide.Player, mine).Success);
            engine.EndPlayerTurn();
            Assert.IsTrue(engine.CanUseActiveItem(BattleSide.Player, mine).Success);
        }

        [Test]
        public void ActiveItem_CanBeChangedOnlyInFirstRoundBeforeUse()
        {
            ActiveItemDefinition whetstone = kit.Item("whetstone", ActiveItemType.Whetstone, 1, 2);
            ActiveItemDefinition cover = kit.Item("cover", ActiveItemType.SaloonCover, 2, 2);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 2), whetstone);
            CardInstance mine = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Мой", 1, 1, 3), 0);

            Assert.IsTrue(engine.ChangeActiveItem(cover).Success);
            Assert.IsTrue(engine.UseActiveItem(BattleSide.Player, mine).Success);
            Assert.AreEqual(2, mine.Shield);
            Assert.IsFalse(engine.ChangeActiveItem(whetstone).Success, "После применения смена запрещена");
        }

        // ---------------------------------------------------------------- Босс

        [Test]
        public void BossAbility_ShieldsThreatenedCard_ThenCoolsDown()
        {
            CardDefinition fighter = kit.Card("Боец", 1, 3, 5);
            BattleConfig config = kit.Config(kit.Deck("A", fighter), kit.Deck("Boss", kit.Unplayable), 3, null);
            var engine = new BattleEngine(config, null, 1);
            engine.StartBattle();
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, fighter, 0);
            CardInstance guarded = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Громила", 5, 0, 10), 0);

            engine.EndPlayerTurn();
            Assert.AreEqual(10, guarded.Health, "Щит 3 поглотил удар 3");
            Assert.AreEqual(0, guarded.Shield, "Щит снимается в конце раунда");
            Assert.AreEqual(2, engine.GetBossAbilityCooldown(), "Готова снова через 2 раунда");

            engine.EndPlayerTurn();
            Assert.AreEqual(7, guarded.Health, "Способность на перезарядке");
        }

        [Test]
        public void BossTurn_EndsWithoutEnergyOrFreeLanes()
        {
            CardDefinition bossCard = kit.Card("Громила", 3, 1, 3);
            BattleConfig config = kit.Config(kit.Deck("A", kit.Card("Боец", 1, 1, 2)), kit.Deck("Boss", bossCard, bossCard, bossCard));
            var engine = new BattleEngine(config, null, 3);
            engine.StartBattle();
            engine.Boss.Energy = 0;
            for (int lane = 0; lane < 5; lane++)
            {
                BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Стена", 1, 0, 50), lane);
            }

            Assert.IsTrue(engine.EndPlayerTurn().Success);
            Assert.AreEqual(2, engine.Round);
            Assert.AreEqual(BattlePhase.PlayerTurn, engine.Phase);
        }

        [Test]
        public void BossTurn_WithEmptyHandAndDeck_EndsAndDoesNotDraw()
        {
            BattleConfig config = kit.Config(kit.Deck("A", BattleTestKit.Repeat(kit.Card("Боец", 9, 1, 2), 6)), kit.Deck("BossEmpty"));
            var engine = new BattleEngine(config, null, 3);
            engine.StartBattle();
            Assert.AreEqual(0, engine.Boss.Hand.Count);

            Assert.IsTrue(engine.EndPlayerTurn().Success);
            Assert.AreEqual(0, engine.Boss.Hand.Count);
            Assert.AreEqual(0, engine.Boss.BoardCards.Count());
            Assert.AreEqual(2, engine.Round);
            Assert.IsFalse(engine.IsFinished, "У игрока ещё есть карты");
        }

        [Test]
        public void BossAI_PlaysCardsByTheSameRules()
        {
            CardDefinition bossCard = kit.Card("Вышибала", 2, 2, 3);
            BattleConfig config = kit.Config(kit.Deck("A", kit.Card("Боец", 1, 1, 2)), kit.Deck("Boss", bossCard));
            var engine = new BattleEngine(config, null, 5);
            engine.StartBattle();

            engine.EndPlayerTurn();

            Assert.AreEqual(1, engine.Boss.BoardCards.Count(), "3 энергии — одна карта стоимостью 2");
            Assert.LessOrEqual(engine.Boss.PlaysThisRound, engine.Rules.MaxPlaysPerRound);
        }

        // ---------------------------------------------------------------- Прогресс

        [Test]
        public void Progress_VictoryUnlocksAndPersists_DefeatKeepsUnlocks()
        {
            string path = Path.Combine(Path.GetTempPath(), "changingcard_progress_test.json");
            File.Delete(path);
            ActiveItemDefinition reward = kit.Item("cover", ActiveItemType.SaloonCover, 2, 2);
            BattleConfig config = kit.Config(kit.Deck("A", kit.Card("Боец", 1, 1, 2)), kit.Deck("Boss", kit.Unplayable), reward);

            var store = new ProgressStore(path);
            store.Load();
            BossRewardGrant grant = new BossRewards(config, store).RecordVictory(config.Boss);
            Assert.IsTrue(grant.IsFirstVictory && grant.ItemUnlocked);

            var reloaded = new ProgressStore(path);
            reloaded.Load();
            Assert.IsTrue(reloaded.IsUnlocked("cover"));
            Assert.AreEqual(config.DefaultActiveItem, reloaded.ResolveEquippedItem(config), "Открытый предмет не надевается сам — его выбирают в меню");
            Assert.AreEqual(string.Empty, reloaded.Data.equippedItemId);

            reloaded.RecordDefeat();
            var afterDefeat = new ProgressStore(path);
            afterDefeat.Load();
            Assert.IsTrue(afterDefeat.IsUnlocked("cover"));
            Assert.AreEqual(1, afterDefeat.Data.losses);
            File.Delete(path);
        }
    }
}
