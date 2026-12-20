using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Проверки ИИ босса (<see cref="BossAI"/>) и ограничений розыгрыша фазы (<see cref="BossBehaviour"/>):
    /// лимит розыгрышей за раунд и карт на поле проверяет движок, поэтому их не обходят ни ИИ, ни способности;
    /// ИИ выбирает выгодные линии, отказывается от невыгодных розыгрышей, не кормит картами живучего защитника,
    /// оставляет игроку открытые линии, копит энергию, применяет способности и меняет поведение вместе с фазой.
    /// Руку и колоду игрока ИИ не видит.
    /// </summary>
    public sealed class BossAITests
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

        // ---------------------------------------------------------------- 1. Лимит розыгрышей за раунд

        [Test]
        public void PlayLimit_BossPlaysNoMoreCardsPerRoundThanItsPhaseAllows()
        {
            BattleEngine engine = Battle(new BossBehaviour(2, 0));
            Give(engine, kit.Card("Ковбой", 1, 2, 3), 6);
            engine.Boss.Energy = 10;

            Assert.AreEqual(2, engine.GetPlayLimit(BattleSide.Boss));
            Assert.AreEqual(engine.Rules.MaxPlaysPerRound, engine.GetPlayLimit(BattleSide.Player), "Игроку лимит фазы босса не касается");

            engine.EndPlayerTurn();

            Assert.AreEqual(2, BossPlays(engine.DrainEvents()), "Выгодных карт 6 и энергии хватает, но фаза разрешает 2");
            Assert.AreEqual(2, engine.Boss.BoardCards.Count());
        }

        [Test]
        public void PlayLimit_IsEnforcedByEngine_EvenForBossThatTriesToPlayEverything()
        {
            BattleEngine engine = Battle(new BossBehaviour(2, 0));
            Give(engine, kit.Card("Ковбой", 1, 2, 3), 6);
            engine.Boss.Energy = 10;
            var refusals = new List<string>();
            engine.BossTurn = e => refusals.AddRange(PlayEverything(e));

            engine.EndPlayerTurn();

            Assert.AreEqual(2, engine.Boss.BoardCards.Count());
            Assert.IsTrue(refusals.Any(reason => reason.Contains("Лимит розыгрышей исчерпан (2 за раунд)")), string.Join("; ", refusals));
        }

        [Test]
        public void BoardLimit_BossNeverHoldsMoreCardsOnBoardThanItsPhaseAllows()
        {
            BattleEngine engine = Battle(new BossBehaviour(0, 3));
            Give(engine, kit.Card("Ковбой", 1, 2, 3), 8);
            var refusals = new List<string>();
            engine.BossTurn = e => refusals.AddRange(PlayEverything(e));

            for (int round = 0; round < 3; round++)
            {
                engine.Boss.Energy = 10;
                engine.EndPlayerTurn();
                Assert.AreEqual(3, engine.Boss.BoardCards.Count(), $"Раунд {round + 1}: три карты, две линии свободны");
            }

            Assert.AreEqual(3, engine.GetBoardLimit(BattleSide.Boss));
            Assert.AreEqual(5, engine.GetBoardLimit(BattleSide.Player));
            Assert.IsTrue(refusals.Any(reason => reason.Contains("На поле уже максимум карт (3)")), string.Join("; ", refusals));
        }

        // ---------------------------------------------------------------- 2. Энергия

        [Test]
        public void Energy_BossSpendsOnlyWhatItHas_AndCannotPlayUnaffordableCards()
        {
            BattleEngine engine = Battle(new BossBehaviour());
            CardDefinition card = kit.Card("Вышибала", 2, 2, 4);
            Give(engine, card, 3);
            engine.Boss.Energy = 3;

            engine.EndPlayerTurn();
            List<BattleEvent> events = engine.DrainEvents();

            Assert.AreEqual(1, BossPlays(events), "3 энергии — одна карта стоимостью 2");
            Assert.IsTrue(events.Where(e => e.Type == BattleEventType.EnergyChanged && e.Side == BattleSide.Boss).All(e => e.ValueAfter >= 0));
            Assert.AreEqual(1 + engine.Rules.EnergyPerRound, engine.Boss.Energy, "Остаток 1 + восстановление нового раунда");

            engine.Boss.Energy = 1;
            var refusals = new List<string>();
            engine.BossTurn = e => refusals.AddRange(PlayEverything(e));
            engine.EndPlayerTurn();
            Assert.AreEqual(1, engine.Boss.BoardCards.Count(), "Без энергии новых карт нет");
            Assert.IsTrue(refusals.Any(reason => reason.StartsWith("Не хватает энергии")), string.Join("; ", refusals));
        }

        [Test]
        public void Energy_BossSavesForStrongerCard_InsteadOfSpendingOnFiller()
        {
            BattleEngine engine = Battle(new BossBehaviour());
            BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Стена", 1, 0, 9), 4);
            CardInstance filler = Give(engine, kit.Card("Пьяница", 1, 1, 2), 1)[0];
            CardInstance strong = Give(engine, kit.Card("Громила", 5, 5, 6), 1)[0];
            engine.Boss.Energy = 3;

            engine.EndPlayerTurn();
            Assert.AreEqual(0, BossPlays(engine.DrainEvents()), "Мелкая карта съела бы энергию, нужную в следующем раунде");
            Assert.AreEqual(5, engine.Boss.Energy, "Энергия накоплена: 3 + 2");

            engine.EndPlayerTurn();
            Assert.IsTrue(strong.IsOnBoard, "Накопив энергию, босс разыгрывает сильную карту");
            Assert.IsFalse(filler.IsOnBoard);
        }

        // ---------------------------------------------------------------- 3. Выгодная линия

        [Test]
        public void LaneChoice_BossAttacksTheLaneWhereItWinsTheExchange()
        {
            BattleEngine engine = Battle(new BossBehaviour());
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, Wall(), 0);
            CardInstance weak = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Хлюпик", 2, 2, 2), 2);
            CardInstance fighter = Give(engine, kit.Card("Боец", 2, 3, 5), 1)[0];
            engine.Boss.Energy = 3;

            float vsWeak = BossAI.EvaluatePlay(engine, fighter, 2);
            float vsWall = BossAI.EvaluatePlay(engine, fighter, 0);
            float open = BossAI.EvaluatePlay(engine, fighter, 3);
            Assert.Greater(vsWeak, vsWall, "Карту, которую боец убьёт и переживёт, выгоднее закрыть, чем живучую стену");
            Assert.Greater(vsWeak, open);

            engine.EndPlayerTurn();
            Assert.AreEqual(2, fighter.Lane, "Боец встал напротив слабой карты");

            engine.EndPlayerTurn();
            Assert.AreEqual(CardZone.Discard, engine.Player.ZoneOf(weak), "И убил её в бою следующего раунда, пережив ответный удар");
            Assert.IsTrue(fighter.IsOnBoard);
        }

        // ---------------------------------------------------------------- 4. Отказ от невыгодного розыгрыша

        [Test]
        public void Refusal_BossKeepsCardsAndEnergy_WhenEveryPlayIsUnprofitable()
        {
            BattleEngine engine = Battle(new BossBehaviour());
            CardDefinition palisade = kit.Card("Частокол", 3, 0, 8);
            for (int lane = 0; lane < 5; lane++)
            {
                BattleTestKit.PutOnBoard(engine, BattleSide.Player, palisade, lane);
            }

            CardDefinition drunkard = kit.Card("Пьяница", 1, 1, 2);
            Give(engine, drunkard, 3);
            engine.Boss.Energy = 6;

            engine.EndPlayerTurn();

            Assert.AreEqual(0, BossPlays(engine.DrainEvents()), "Свободные линии и энергия есть, но выгоды нет: босс не обязан играть");
            Assert.AreEqual(3, engine.Boss.Hand.Count(card => card.Definition == drunkard));
            Assert.AreEqual(6 + engine.Rules.EnergyPerRound, engine.Boss.Energy);
        }

        // ---------------------------------------------------------------- 5. Сильная защитная карта

        [Test]
        public void StrongDefender_BossDoesNotFeedCardsIntoRegeneratingWall_AndPressesOpenLanes()
        {
            BattleEngine engine = Battle(new BossBehaviour(3, 0));
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, Wall(), 2);
            Give(engine, kit.Card("Ковбой", 1, 2, 3), 3);
            engine.Boss.Energy = 10;

            engine.EndPlayerTurn();

            Assert.IsNull(engine.Boss.GetLane(2), "Карта, которую стена убьёт первым же ударом, не встаёт напротив неё");
            Assert.AreEqual(3, engine.Boss.BoardCards.Count(), "Босс занимает открытые линии и давит на героя");
            Assert.AreEqual(4, engine.BossPhases.Current.MaxHealth - engine.Boss.Health, "Стена бьёт босса через открытую линию — путь к победе игрока");
        }

        [Test]
        public void StrongDefender_RegenerationIsTakenIntoAccount()
        {
            BattleEngine engine = Battle(new BossBehaviour());
            CardInstance attacker = Give(engine, kit.Card("Стрелок", 3, 3, 5), 1)[0];
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Страж", 6, 0, 5), 1);
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Страж", 6, 0, 5, CardAbility.Regeneration, 3), 3);

            Assert.Greater(BossAI.EvaluatePlay(engine, attacker, 1), BossAI.EvaluatePlay(engine, attacker, 3),
                           "Обычного стража удары 3 убивают за два раунда, а лечащегося на 3 — никогда");
        }

        // ---------------------------------------------------------------- 6. Прямой урон по боссу

        [Test]
        public void DirectDamage_BoardLimitLeavesPlayerOpenLanesToHitTheBoss()
        {
            BattleEngine engine = Battle(new BossBehaviour(5, 3));
            CardDefinition raider = kit.Card("Налётчик", 2, 2, 9);
            for (int lane = 0; lane < 5; lane++)
            {
                BattleTestKit.PutOnBoard(engine, BattleSide.Player, raider, lane);
            }

            Give(engine, kit.Card("Заслон", 1, 0, 9), 6);
            engine.Boss.Energy = 10;

            engine.EndPlayerTurn();

            Assert.AreEqual(3, engine.Boss.BoardCards.Count(), "Закрыть все пять ударов боссу не позволяет фаза");
            Assert.AreEqual(2 * 2, engine.BossPhases.Current.MaxHealth - engine.Boss.Health, "Два налётчика бьют босса через открытые линии");
        }

        [Test]
        public void DirectDamage_InEveryBattle_PlayerGetsToHitTheBossHero()
        {
            CardDefinition player = kit.Card("Боец", 1, 2, 4);
            CardDefinition bossCard = kit.Card("Вышибала", 1, 2, 4, CardAbility.Armor, 1);
            BattleConfig config = kit.Config(kit.Deck("A", BattleTestKit.Repeat(player, 6)), kit.Deck("Boss", BattleTestKit.Repeat(bossCard, 6)));
            config.Boss.ConfigurePhases(new[] { new BossPhaseDefinition("Фаза", "Тест", 30, null, new BossBehaviour(2, 3)) });

            for (int seed = 0; seed < 10; seed++)
            {
                var engine = new BattleEngine(config, null, seed);
                engine.StartBattle();
                int faceHits = 0;
                for (int round = 0; round < 30 && !engine.IsFinished; round++)
                {
                    PlayEverything(engine);
                    engine.EndPlayerTurn();
                    faceHits += engine.DrainEvents().Count(e => e.Type == BattleEventType.Attack && e.Side == BattleSide.Player && e.Target == null);
                    Assert.LessOrEqual(engine.Boss.BoardCards.Count(), 3, $"Зерно {seed}");
                }

                Assert.Greater(faceHits, 0, $"Зерно {seed}: игрок хоть раз бьёт самого босса");
            }
        }

        // ---------------------------------------------------------------- 7. Переход между фазами

        [Test]
        public void PhaseChange_BossFollowsTheNewPhaseLimitsAndWeights()
        {
            BattleConfig config = kit.Config(kit.Deck("A", BattleTestKit.Repeat(kit.Unplayable, 6)), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)));
            config.Boss.ConfigurePhases(new[]
            {
                new BossPhaseDefinition("Спокойна", "Тест", 2, null, new BossBehaviour(1, 0)),
                new BossPhaseDefinition("В ярости", "Тест", 30, null, new BossBehaviour(3, 0, 1f, 2f, 0.5f))
            });
            var engine = new BattleEngine(config, null, 7);
            engine.StartBattle();
            engine.DrainEvents();
            Give(engine, kit.Card("Ковбой", 1, 2, 3), 6);

            engine.Boss.Energy = 10;
            engine.EndPlayerTurn();
            Assert.AreEqual(1, BossPlays(engine.DrainEvents()), "Фаза 1: одна карта за раунд");

            CardInstance dynamite = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Динамит", 1, 0, 1, CardAbility.DirectDamageOnPlay, 2));
            Assert.IsTrue(engine.PlayCard(dynamite, 0).Success);
            Assert.AreEqual(1, engine.BossPhases.CurrentIndex, "Началась вторая фаза");
            Assert.AreEqual(3, engine.GetPlayLimit(BattleSide.Boss));
            Assert.AreEqual(2f, engine.BossBehaviour.Aggression);

            engine.Boss.Energy = 10;
            engine.EndPlayerTurn();
            Assert.AreEqual(3, BossPlays(engine.DrainEvents()), "Фаза 2: три карты за раунд");
            Assert.AreEqual(4, engine.Boss.BoardCards.Count(), "Карты первой фазы остались на поле");
        }

        // ---------------------------------------------------------------- 8. Способности не обходят ограничения

        [Test]
        public void Abilities_DoNotBypassPlayOrBoardLimits()
        {
            BattleEngine engine = Battle(new BossBehaviour(2, 3));
            CardDefinition palisade = kit.Card("Частокол", 3, 9, 50);
            for (int lane = 0; lane < 4; lane++)
            {
                BattleTestKit.PutOnBoard(engine, BattleSide.Player, palisade, lane);
            }

            CardDefinition banker = kit.CardWith("Банкир", 0, 1, 3,
                new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.GainEnergy, AbilityTarget.Owner, 5),
                new CardAbilitySpec(AbilityTrigger.RoundStart, AbilityEffectType.CostDiscount, AbilityTarget.Owner, 5));
            CardDefinition breeder = kit.CardWith("Плодовитый", 0, 2, 3,
                new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.CopySelfToHand, AbilityTarget.Self).WithCopyGenerations(10),
                new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.CopySelfToHand, AbilityTarget.Self).WithCopyGenerations(10));
            BattleTestKit.PutOnBoard(engine, BattleSide.Boss, banker, 4);
            Give(engine, breeder, 4);
            Give(engine, kit.Card("Ковбой", 1, 2, 3), 4);

            foreach (Action<BattleEngine> turn in new Action<BattleEngine>[] { BossAI.TakeTurn, e => PlayEverything(e) })
            {
                engine.BossTurn = e =>
                {
                    turn(e);
                    ActivateEverything(e);
                    PlayEverything(e);
                };

                for (int round = 0; round < 4; round++)
                {
                    engine.EndPlayerTurn();
                    List<BattleEvent> events = engine.DrainEvents();
                    Assert.LessOrEqual(BossPlays(events), 2, "Бесплатные карты, копии и энергия способностей не дают лишних розыгрышей");
                    Assert.LessOrEqual(engine.Boss.BoardCards.Count(), 3);
                    Assert.LessOrEqual(engine.Boss.Energy, engine.Rules.MaxEnergy);
                }
            }
        }

        // ---------------------------------------------------------------- Скрытая информация и способности

        [Test]
        public void HiddenInformation_PlayerHandDoesNotChangeBossDecisions()
        {
            var results = new List<string>();
            foreach (bool bigHand in new[] { false, true })
            {
                BattleEngine engine = Battle(new BossBehaviour(2, 3));
                BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Хлюпик", 2, 2, 2), 1);
                Give(engine, kit.Card("Ковбой", 1, 2, 3), 2);
                Give(engine, kit.Card("Громила", 3, 4, 5), 2);
                engine.Boss.Energy = 6;
                if (bigHand)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Пушка", 1, 9, 9));
                    }
                }

                engine.EndPlayerTurn();
                results.Add(string.Join(",", Enumerable.Range(0, 5).Select(lane => engine.Boss.GetLane(lane)?.Definition.DisplayName ?? "-")));
            }

            Assert.AreEqual(results[0], results[1], "Босс видит поле, но не руку игрока");
        }

        [Test]
        public void Abilities_BossActivatesUsefulAbilityOfItsCardOnBoard()
        {
            BattleEngine engine = Battle(new BossBehaviour());
            CardDefinition sniper = kit.CardWith("Снайпер", 3, 0, 4,
                new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.DamageCard, AbilityTarget.ChosenEnemy, 3).WithLimits(0, 1));
            BattleTestKit.PutOnBoard(engine, BattleSide.Boss, sniper, 0);
            CardInstance victim = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Стрелок", 2, 3, 3), 3);

            engine.EndPlayerTurn();

            Assert.AreEqual(CardZone.Discard, engine.Player.ZoneOf(victim), "Босс применил способность и убил опасную карту");
        }

        // ---------------------------------------------------------------- Helpers

        /// <summary>
        /// Бой, где у игрока и босса колоды из неиграбельных карт (руки не мешают), босс — одна фаза на 30 здоровья с поведением.
        /// </summary>
        private BattleEngine Battle(BossBehaviour behaviour)
        {
            BattleConfig config = kit.Config(kit.Deck("A", BattleTestKit.Repeat(kit.Unplayable, 6)), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)));
            config.Boss.ConfigurePhases(new[] { new BossPhaseDefinition("Фаза", "Тест", 30, null, behaviour) });
            var engine = new BattleEngine(config, null, 7);
            engine.StartBattle();
            engine.DrainEvents();
            return engine;
        }

        /// <summary>Живучая стена: 4 атаки, 7 здоровья, восстанавливает 2 в конце раунда (как богатырь с регенерацией).</summary>
        private CardDefinition Wall()
        {
            return kit.Card("Стена", 6, 4, 7, CardAbility.Regeneration, 2);
        }

        private static List<CardInstance> Give(BattleEngine engine, CardDefinition card, int count)
        {
            var given = new List<CardInstance>();
            for (int i = 0; i < count; i++)
            {
                given.Add(BattleTestKit.GiveToHand(engine, BattleSide.Boss, card));
            }

            return given;
        }

        private static int BossPlays(IEnumerable<BattleEvent> events)
        {
            return events.Count(e => e.Type == BattleEventType.CardPlayed && e.Side == BattleSide.Boss);
        }

        /// <summary>
        /// «Жадный» ход стороны, которая сейчас действует: пытается разыграть каждую карту руки в каждую линию.
        /// </summary>
        /// <returns>Причины отказов движка.</returns>
        private static List<string> PlayEverything(BattleEngine engine)
        {
            BattleSide side = engine.Phase == BattlePhase.BossTurn ? BattleSide.Boss : BattleSide.Player;
            SideState state = engine.GetSide(side);
            var refusals = new List<string>();
            foreach (CardInstance card in state.Hand.ToList())
            {
                for (int lane = 0; lane < state.LaneCount; lane++)
                {
                    ActionResult result = engine.PlayCard(card, lane, engine.SuggestPlayChoice(card, lane));
                    if (result.Success)
                    {
                        break;
                    }

                    refusals.Add(result.Reason);
                }
            }

            return refusals;
        }

        /// <summary>
        /// Активирует все способности карт босса на столе, сколько позволяют их ограничения.
        /// </summary>
        private static void ActivateEverything(BattleEngine engine)
        {
            foreach (CardInstance card in engine.Boss.BoardCards.ToList())
            {
                for (int index = 0; index < card.Abilities.Count; index++)
                {
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        engine.ActivateAbility(card, index, AbilityChoice.None);
                    }
                }
            }
        }
    }
}
