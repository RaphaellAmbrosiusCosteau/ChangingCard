using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Проверки QTE и механик фаз босса: особая атака (<see cref="QteAttackRule"/>) начинается по расписанию в начале раунда,
    /// до хода игрока; во время QTE действия недоступны и энергия не тратится; успех и провал применяются один раз;
    /// пауза останавливает таймер; конец боя и смена фазы отменяют незавершённое QTE; счётчик атак переживает смену фазы,
    /// если фаза не просит начать его заново; у каждой фазы свои клавиши, время и последствия.
    /// </summary>
    public sealed class QteTests
    {
        private BattleTestKit kit;
        private readonly List<Object> created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            kit = new BattleTestKit();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object asset in created)
            {
                Object.DestroyImmediate(asset);
            }

            created.Clear();
            kit.Dispose();
        }

        // ---------------------------------------------------------------- 1. Запуск в заданный раунд

        [Test]
        public void Start_InConfiguredRound_AfterRoundStart_BeforePlayerTurn()
        {
            BattleEngine engine = Battle(Phase(30, Rule(new SpecialEventSchedule(3, 3, 3), Shot())));
            Assert.IsNull(engine.ActiveQte, "Раунд 1");

            engine.EndPlayerTurn();
            Assert.IsNull(engine.ActiveQte, "Раунд 2");
            Assert.AreEqual(BattlePhase.PlayerTurn, engine.Phase);

            engine.DrainEvents();
            engine.EndPlayerTurn();
            List<BattleEvent> events = engine.DrainEvents();

            Assert.AreEqual(3, engine.Round);
            Assert.IsNotNull(engine.ActiveQte, "Раунд 3 — выстрел");
            Assert.AreEqual(BattlePhase.BossSpecial, engine.Phase);
            Assert.AreEqual(QteKey.Space, engine.ActiveQte.Key);
            int started = events.FindIndex(e => e.Type == BattleEventType.QteStarted);
            Assert.Greater(started, events.FindIndex(e => e.Type == BattleEventType.RoundStarted), "После начала раунда");
            Assert.Greater(started, events.FindLastIndex(e => e.Type == BattleEventType.CardDrawn), "После добора");
            Assert.Greater(started, events.FindLastIndex(e => e.Type == BattleEventType.Attack || e.Type == BattleEventType.Info), "Не во время боя");
            Assert.AreEqual("Выстрел!", events[started].Message);
        }

        // ---------------------------------------------------------------- 2. В остальные раунды QTE нет

        [Test]
        public void Schedule_NoQteInOtherRounds()
        {
            BattleEngine engine = Battle(Phase(100, Rule(new SpecialEventSchedule(3, 3, 3), Shot())));
            CollectionAssert.AreEqual(new[] { 3, 6, 9, 12 }, PlayRounds(engine, 13).Select(run => run.Round).ToArray());
        }

        [Test]
        public void Schedule_DefaultIntervalIsTwoToThreeRounds()
        {
            var schedule = new SpecialEventSchedule();
            Assert.AreEqual(2, schedule.IntervalMin);
            Assert.AreEqual(3, schedule.IntervalMax);

            for (int seed = 0; seed < 10; seed++)
            {
                BattleEngine engine = Battle(seed, Phase(200, Rule(schedule, Shot())));
                int[] rounds = PlayRounds(engine, 30).Select(run => run.Round).ToArray();
                Assert.AreEqual(3, rounds[0], $"Зерно {seed}: первая атака");
                for (int i = 1; i < rounds.Length; i++)
                {
                    Assert.That(rounds[i] - rounds[i - 1], Is.InRange(2, 3), $"Зерно {seed}: раунды {string.Join(",", rounds)}");
                }
            }
        }

        // ---------------------------------------------------------------- 3. Успех

        [Test]
        public void Success_RightKeyInTime_NoDamage_SuccessOutcomeApplied_PlayerTurnResumes()
        {
            QteChallenge challenge = Shot(success: new QteOutcome(QteOutcomeType.DamageBossHero, 2));
            BattleEngine engine = AtFirstQte(Phase(30, Rule(new SpecialEventSchedule(1, 3, 3), challenge)));
            QteSession session = engine.ActiveQte;
            engine.TickQte(1f);

            Assert.IsFalse(engine.PressQteKey(QteKey.F).Success, "Другая клавиша без наказания не считается");
            Assert.IsTrue(session.IsActive);
            Assert.IsTrue(engine.PressQteKey(QteKey.Space).Success);
            List<BattleEvent> events = engine.DrainEvents();

            Assert.AreEqual(QteState.Succeeded, session.State);
            Assert.IsNull(engine.ActiveQte);
            Assert.AreEqual(20, engine.Player.Health, "Увернулись — урона нет");
            Assert.AreEqual(28, engine.Boss.Health, "Последствие успеха из настроек");
            Assert.AreEqual(BattlePhase.PlayerTurn, engine.Phase, "Бой продолжается ходом игрока");
            Assert.AreEqual((int)QteState.Succeeded, events.Single(e => e.Type == BattleEventType.QteResolved).Amount);
        }

        // ---------------------------------------------------------------- 4. Провал по времени

        [Test]
        public void Failure_TimeRunsOut_PlayerTakesDamage()
        {
            BattleEngine engine = AtFirstQte(Phase(30, Rule(new SpecialEventSchedule(1, 3, 3), Shot(seconds: 1.5f))));
            QteSession session = engine.ActiveQte;

            engine.TickQte(1f);
            Assert.IsTrue(session.IsActive);
            Assert.AreEqual(0.5f, session.TimeLeft, 1e-4f);

            engine.TickQte(0.6f);
            Assert.AreEqual(QteState.Failed, session.State);
            Assert.AreEqual(17, engine.Player.Health, "Попадание: 3 урона");
            Assert.AreEqual(BattlePhase.PlayerTurn, engine.Phase);
        }

        [Test]
        public void Failure_WrongKey_WhenChallengePunishesIt()
        {
            BattleEngine engine = AtFirstQte(Phase(30, Rule(new SpecialEventSchedule(1, 3, 3), Shot(wrongKeyFails: true))));
            QteSession session = engine.ActiveQte;

            Assert.IsTrue(engine.PressQteKey(QteKey.J).Success);
            Assert.AreEqual(QteState.Failed, session.State);
            Assert.AreEqual(17, engine.Player.Health);
        }

        // ---------------------------------------------------------------- 5. Последствия один раз

        [Test]
        public void Outcome_AppliedExactlyOnce()
        {
            BattleEngine engine = AtFirstQte(Phase(30, Rule(new SpecialEventSchedule(1, 3, 3), Shot(seconds: 1f))));
            QteSession session = engine.ActiveQte;

            engine.TickQte(2f);
            engine.TickQte(2f);
            Assert.IsFalse(engine.PressQteKey(QteKey.Space).Success, "Поздно: QTE уже завершено");
            engine.SetQtePaused(false);
            List<BattleEvent> events = engine.DrainEvents();

            Assert.AreEqual(QteState.Failed, session.State, "Итог не меняется");
            Assert.AreEqual(17, engine.Player.Health, "Урон один раз");
            Assert.AreEqual(1, events.Count(e => e.Type == BattleEventType.QteResolved));
            Assert.AreEqual(1, events.Count(e => e.Type == BattleEventType.HeroDamaged));
        }

        // ---------------------------------------------------------------- 6. Управление заблокировано

        [Test]
        public void Controls_BlockedDuringQte_EnergyNotSpent_NoSecondQte()
        {
            ConsumableDefinition snack = kit.Consumable(ConsumableType.Heal, 3);
            BattleConfig config = kit.Config(kit.Deck("A", BattleTestKit.Repeat(kit.Card("Боец", 1, 1, 2), 6)), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)), null, snack);
            QteAttackRule rule = Rule(new SpecialEventSchedule(1, 3, 3), Shot());
            config.Boss.ConfigurePhases(new[] { Phase(30, rule) });
            var engine = new BattleEngine(config, kit.Item("whetstone", ActiveItemType.Whetstone, 1, 2), 7);
            engine.StartBattle();
            engine.Player.Health = 15;
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Страж", 1, 1, 5), 4);

            Assert.IsNotNull(engine.ActiveQte);
            int energy = engine.Player.Energy;
            int hand = engine.Player.Hand.Count;
            CardInstance card = engine.Player.Hand[0];
            const string reason = "Сначала отразите атаку босса";

            Assert.AreEqual(reason, engine.CanPlay(card).Reason);
            Assert.IsFalse(engine.PlayCard(card, 0).Success);
            Assert.AreEqual(reason, engine.CanUseConsumable(BattleSide.Player, 0, null).Reason);
            Assert.AreEqual(reason, engine.CanUseActiveItem(BattleSide.Player, engine.Player.GetLane(4)).Reason);
            Assert.AreEqual(reason, engine.EndPlayerTurn().Reason);
            Assert.AreEqual("Уже идёт другое QTE", engine.StartQte(rule.Challenge, rule).Reason, "Два QTE одновременно не идут");

            engine.PressQteKey(QteKey.Space);

            Assert.AreEqual(energy, engine.Player.Energy, "QTE не тратит энергию");
            Assert.AreEqual(hand, engine.Player.Hand.Count);
            Assert.IsTrue(engine.PlayCard(card, 0).Success, "После QTE ход игрока обычный");
            Assert.AreEqual("QTE начинается только в начале раунда, до хода игрока", engine.StartQte(rule.Challenge, rule).Reason);
        }

        // ---------------------------------------------------------------- 7. Пауза

        [Test]
        public void Pause_StopsTimerAndIgnoresKeys_ResumeContinuesFromSameTime()
        {
            BattleEngine engine = AtFirstQte(Phase(30, Rule(new SpecialEventSchedule(1, 3, 3), Shot(seconds: 2f))));
            QteSession session = engine.ActiveQte;
            engine.TickQte(0.5f);

            engine.SetQtePaused(true);
            engine.TickQte(10f);
            Assert.IsFalse(engine.PressQteKey(QteKey.Space).Success, "Нажатия на паузе не считаются");
            Assert.IsTrue(session.IsActive);
            Assert.AreEqual(1.5f, session.TimeLeft, 1e-4f, "Таймер стоял");

            engine.SetQtePaused(false);
            engine.TickQte(0.5f);
            Assert.AreEqual(1f, session.TimeLeft, 1e-4f);
            engine.TickQte(1f);
            Assert.AreEqual(QteState.Failed, session.State);
        }

        // ---------------------------------------------------------------- 8. Конец боя

        [Test]
        public void BattleEnd_CancelsActiveQte_WithoutConsequences()
        {
            BattleEngine engine = AtFirstQte(Phase(30, Rule(new SpecialEventSchedule(1, 3, 3), Shot(success: new QteOutcome(QteOutcomeType.DamageBossHero, 5)))));
            QteSession session = engine.ActiveQte;
            engine.DrainEvents();

            engine.DealDamageToHero(BattleSide.Player, 99, null);
            engine.CheckBattleEnd();

            Assert.AreEqual(BattleOutcome.Defeat, engine.Outcome);
            Assert.AreEqual(QteState.Cancelled, session.State);
            Assert.IsNull(engine.ActiveQte);
            Assert.IsFalse(engine.PressQteKey(QteKey.Space).Success, "После боя QTE не продолжается");
            engine.TickQte(5f);
            Assert.AreEqual(QteState.Cancelled, session.State);
            Assert.AreEqual(30, engine.Boss.Health, "Последствия не применены");
            Assert.AreEqual(BattlePhase.Finished, engine.Phase);
            Assert.AreEqual((int)QteState.Cancelled, engine.DrainEvents().Single(e => e.Type == BattleEventType.QteResolved).Amount);
        }

        [Test]
        public void BattleEnd_VictoryAtTheMomentQteIsDue_QteDoesNotStart()
        {
            BattleEngine engine = Battle(Phase(2, Rule(new SpecialEventSchedule(3, 3, 3), Shot())));
            CardDefinition gunner = kit.CardWith("Пушкарь", 1, 0, 5,
                new CardAbilitySpec(AbilityTrigger.RoundStart, AbilityEffectType.DamageHero, AbilityTarget.EnemyHero, 1));
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, gunner, 0);

            engine.EndPlayerTurn();
            Assert.AreEqual(1, engine.Boss.Health, "Раунд 2: 2 → 1");
            engine.DrainEvents();
            engine.EndPlayerTurn();

            Assert.AreEqual(BattleOutcome.Victory, engine.Outcome, "Раунд 3: босс пал в начале раунда");
            Assert.IsNull(engine.ActiveQte);
            Assert.IsFalse(engine.DrainEvents().Any(e => e.Type == BattleEventType.QteStarted), "Выстрел не начинается");
            Assert.AreEqual(0, engine.SpecialEvents.Count);
        }

        // ---------------------------------------------------------------- 9. Переход между фазами

        [Test]
        public void PhaseChange_KeepsAttackCounter_UnlessPhaseRestartsIt()
        {
            foreach (bool restart in new[] { false, true })
            {
                QteAttackRule first = Rule(new SpecialEventSchedule(3, 3, 3), Shot());
                QteAttackRule second = Rule(new SpecialEventSchedule(3, 2, 2, restart, 1), Shot(keys: QteKey.F));
                BattleEngine engine = Battle(Phase(3, first), Phase(100, second));
                var runs = new List<(int Round, QteKey Key)>();
                for (int round = 1; round <= 9; round++)
                {
                    if (engine.ActiveQte != null)
                    {
                        runs.Add((engine.Round, engine.ActiveQte.Key));
                        engine.PressQteKey(engine.ActiveQte.Key);
                    }

                    if (engine.Round == 4)
                    {
                        Assert.IsTrue(engine.PlayCard(BattleTestKit.GiveToHand(engine, BattleSide.Player, Dynamite(3)), 0).Success);
                        Assert.AreEqual(1, engine.BossPhases.CurrentIndex, "Раунд 4: вторая фаза");
                    }

                    engine.EndPlayerTurn();
                }

                int[] expected = restart ? new[] { 3, 5, 7, 9 } : new[] { 3, 6, 8 };
                CollectionAssert.AreEqual(expected, runs.Select(run => run.Round).ToArray(),
                                          restart ? "Фаза начала отсчёт заново: через 1 раунд" : "Отсчёт первой фазы продолжается, дальше — интервал второй");
                Assert.AreEqual(QteKey.Space, runs[0].Key);
                Assert.IsTrue(runs.Skip(1).All(run => run.Key == QteKey.F), "После перехода — задание второй фазы");
            }
        }

        [Test]
        public void PhaseChange_DuringActiveQte_CancelsItAndReturnsTurnToPlayer()
        {
            BattleEngine engine = AtFirstQte(Phase(5, Rule(new SpecialEventSchedule(1, 3, 3), Shot())), Phase(30));
            QteSession session = engine.ActiveQte;

            engine.DealDamageToHero(BattleSide.Boss, 99, null);
            engine.CheckBattleEnd();

            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            Assert.AreEqual(QteState.Cancelled, session.State, "Атака прошлой фазы прервана");
            Assert.IsNull(engine.ActiveQte);
            Assert.AreEqual(BattlePhase.PlayerTurn, engine.Phase);
            Assert.AreEqual(20, engine.Player.Health, "Без последствий");
            Assert.IsFalse(engine.IsFinished);
        }

        // ---------------------------------------------------------------- 10. Разные настройки фаз

        [Test]
        public void Phases_HaveIndependentQteSettings()
        {
            QteAttackRule shot = Rule(new SpecialEventSchedule(1, 2, 2), Shot(seconds: 2.5f));
            QteAttackRule fan = Rule(new SpecialEventSchedule(1, 2, 2), new QteChallenge("Веер!", "Жми", new[] { QteKey.F, QteKey.J }, 1f, true, null,
                new[] { new QteOutcome(QteOutcomeType.DamagePlayerHero, 2), new QteOutcome(QteOutcomeType.DamagePlayerCards, 1) }, "Мимо", "Попадание"));
            BattleEngine engine = AtFirstQte(Phase(3, shot), Phase(100, fan));
            CardInstance guard = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Страж", 1, 0, 5), 4);

            QteSession first = engine.ActiveQte;
            Assert.AreSame(shot.Challenge, first.Challenge);
            Assert.AreEqual(2.5f, first.TimeLimit);
            Assert.IsFalse(engine.PressQteKey(QteKey.J).Success, "Первая фаза за неверную клавишу не наказывает");
            engine.TickQte(3f);
            Assert.AreEqual(17, engine.Player.Health, "Провал первой фазы — только 3 урона герою");
            Assert.AreEqual(5, guard.Health);

            Assert.IsTrue(engine.PlayCard(BattleTestKit.GiveToHand(engine, BattleSide.Player, Dynamite(3)), 0).Success);
            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            engine.EndPlayerTurn();
            engine.EndPlayerTurn();

            QteSession second = engine.ActiveQte;
            Assert.IsNotNull(second, "Счётчик сохранился: раунд 3");
            Assert.AreSame(fan.Challenge, second.Challenge);
            Assert.AreEqual(1f, second.TimeLimit);
            CollectionAssert.Contains(new[] { QteKey.F, QteKey.J }, second.Key);
            QteKey wrong = second.Key == QteKey.F ? QteKey.J : QteKey.F;
            Assert.IsTrue(engine.PressQteKey(wrong).Success);
            Assert.AreEqual(QteState.Failed, second.State, "Вторая фаза наказывает за неверную клавишу");
            Assert.AreEqual(15, engine.Player.Health, "Провал второй фазы: 2 урона герою…");
            Assert.AreEqual(4, guard.Health, "…и 1 урона картам на столе");
        }

        // ---------------------------------------------------------------- Helpers

        private QteAttackRule Rule(SpecialEventSchedule schedule, QteChallenge challenge)
        {
            var rule = ScriptableObject.CreateInstance<QteAttackRule>();
            rule.Configure("Выстрел", schedule, challenge);
            created.Add(rule);
            return rule;
        }

        /// <summary>Выстрел: клавиши, время, провал — 3 урона герою.</summary>
        private static QteChallenge Shot(float seconds = 2f, bool wrongKeyFails = false, QteOutcome success = null, params QteKey[] keys)
        {
            return new QteChallenge("Выстрел!", "Уворачивайтесь", keys.Length > 0 ? keys : new[] { QteKey.Space }, seconds, wrongKeyFails,
                                    success != null ? new[] { success } : null, new[] { new QteOutcome(QteOutcomeType.DamagePlayerHero, 3) },
                                    "Увернулись!", "Попадание!");
        }

        private static BossPhaseDefinition Phase(int health, params BossPhaseRule[] rules)
        {
            return new BossPhaseDefinition($"Фаза ({health})", "Тест", health, null, rules);
        }

        private CardDefinition Dynamite(int damage)
        {
            return kit.Card("Динамит", 1, 0, 1, CardAbility.DirectDamageOnPlay, damage);
        }

        private BattleEngine Battle(params BossPhaseDefinition[] phases)
        {
            return Battle(7, phases);
        }

        /// <summary>
        /// Бой, где ни у кого нет играбельных карт (руки не мешают), а босс сражается указанными фазами.
        /// </summary>
        private BattleEngine Battle(int seed, params BossPhaseDefinition[] phases)
        {
            BattleConfig config = kit.Config(kit.Deck("A", BattleTestKit.Repeat(kit.Unplayable, 6)), kit.Deck("Boss", BattleTestKit.Repeat(kit.Unplayable, 6)));
            config.Boss.ConfigurePhases(phases);
            var engine = new BattleEngine(config, null, seed);
            engine.StartBattle();
            return engine;
        }

        /// <summary>
        /// Бой, где первое QTE началось уже в первом раунде.
        /// </summary>
        private BattleEngine AtFirstQte(params BossPhaseDefinition[] phases)
        {
            BattleEngine engine = Battle(phases);
            Assert.IsNotNull(engine.ActiveQte, "Первое QTE — в раунде 1");
            Assert.AreEqual(BattlePhase.BossSpecial, engine.Phase);
            return engine;
        }

        /// <summary>
        /// Проводит раунды, успешно отражая каждое QTE.
        /// </summary>
        /// <returns>Раунды и клавиши всех QTE.</returns>
        private static List<(int Round, QteKey Key)> PlayRounds(BattleEngine engine, int rounds)
        {
            var runs = new List<(int Round, QteKey Key)>();
            while (engine.Round <= rounds && !engine.IsFinished)
            {
                if (engine.ActiveQte != null)
                {
                    runs.Add((engine.Round, engine.ActiveQte.Key));
                    Assert.IsTrue(engine.PressQteKey(engine.ActiveQte.Key).Success);
                }

                if (engine.Round == rounds)
                {
                    break;
                }

                Assert.IsTrue(engine.EndPlayerTurn().Success);
            }

            return runs;
        }
    }
}
