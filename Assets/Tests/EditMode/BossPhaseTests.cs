using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Проверки фаз босса (<see cref="BossPhaseTracker"/>): здоровье по сегментам, однократный переход без переноса
    /// излишка урона, одновременные удары, победа только после последней фазы, сохранность поля, рук, колод и сброса,
    /// оформление текущей фазы и вызов особых правил фаз. Боссы создаются в памяти — ассеты игры не меняются.
    /// </summary>
    public sealed class BossPhaseTests
    {
        private BattleTestKit kit;
        private CardDefinition filler;

        [SetUp]
        public void SetUp()
        {
            kit = new BattleTestKit();
            filler = kit.Card("Новобранец", 1, 1, 3);
        }

        [TearDown]
        public void TearDown()
        {
            kit.Dispose();
        }

        /// <summary>
        /// Ставит на поле игрока бойцов с указанной атакой (по одному в линию, слева направо); бьют они в этом раунде.
        /// </summary>
        private List<CardInstance> Strikers(BattleEngine engine, params int[] attacks)
        {
            var cards = new List<CardInstance>();
            for (int lane = 0; lane < attacks.Length; lane++)
            {
                cards.Add(BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card($"Боец {lane + 1}", 1, attacks[lane], 30), lane));
            }

            return cards;
        }

        private static List<BattleEvent> PhaseEvents(IEnumerable<BattleEvent> events)
        {
            return events.Where(e => e.Type == BattleEventType.BossPhaseChanged).ToList();
        }

        /// <summary>
        /// Доводит бой до указанной фазы ударом по пустой линии.
        /// </summary>
        private void AdvanceTo(BattleEngine engine, int phaseIndex)
        {
            while (engine.BossPhases.CurrentIndex < phaseIndex)
            {
                engine.Boss.Health = 1;
                CardInstance striker = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Добивающий", 1, 5, 30), 4);
                Assert.IsTrue(engine.EndPlayerTurn().Success);
                engine.Player.MutableLanes[striker.Lane] = null;
            }

            engine.DrainEvents();
        }

        // 1
        [Test]
        public void Battle_StartsInFirstPhase()
        {
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);

            Assert.AreEqual(3, engine.BossPhases.Count);
            Assert.AreEqual(0, engine.BossPhases.CurrentIndex);
            Assert.AreEqual("Фаза 1", engine.BossPhases.Current.DisplayName);
            Assert.AreEqual(15, engine.Boss.Health);
            Assert.AreEqual(15, engine.Boss.MaxHealth);
            Assert.AreEqual(new[] { 15, 12, 9 }, Enumerable.Range(0, 3).Select(engine.BossPhases.GetHealth).ToArray());
            Assert.AreEqual(36, engine.BossPhases.RemainingHealth);
            Assert.IsFalse(engine.BossPhases.IsFinalPhase);
        }

        // 2
        [Test]
        public void Damage_ReducesOnlyCurrentPhase()
        {
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            Strikers(engine, 4);

            engine.EndPlayerTurn();

            Assert.AreEqual(0, engine.BossPhases.CurrentIndex);
            Assert.AreEqual(11, engine.Boss.Health);
            Assert.AreEqual(new[] { 11, 12, 9 }, Enumerable.Range(0, 3).Select(engine.BossPhases.GetHealth).ToArray());
        }

        // 3
        [Test]
        public void PhaseHealthAtZero_StartsNextPhaseOnce()
        {
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            engine.Boss.Health = 4;
            Strikers(engine, 4);

            engine.EndPlayerTurn();
            List<BattleEvent> events = engine.DrainEvents();

            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            Assert.AreEqual(12, engine.Boss.Health);
            Assert.AreEqual(12, engine.Boss.MaxHealth);
            List<BattleEvent> phaseEvents = PhaseEvents(events);
            Assert.AreEqual(1, phaseEvents.Count, "Переход — ровно одно событие");
            Assert.AreEqual(0, phaseEvents[0].FromLane);
            Assert.AreEqual(1, phaseEvents[0].Amount);
            Assert.AreEqual(12, phaseEvents[0].ValueAfter);

            // Следующий раунд без урона — повторного перехода нет.
            engine.EndPlayerTurn();
            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            Assert.IsEmpty(PhaseEvents(engine.DrainEvents()));
        }

        // 4
        [Test]
        public void ExcessDamage_IsNotCarriedToNextPhase()
        {
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            engine.Boss.Health = 2;
            Strikers(engine, 7);

            engine.EndPlayerTurn();

            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            Assert.AreEqual(12, engine.Boss.Health, "Излишек 5 урона пропал");
            Assert.AreEqual(21, engine.BossPhases.RemainingHealth);
        }

        // 5
        [Test]
        public void SingleHuge_Attack_DoesNotSkipPhase()
        {
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            engine.Boss.Health = 1;
            Strikers(engine, 100);

            engine.EndPlayerTurn();

            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            Assert.AreEqual(12, engine.Boss.Health);
            Assert.IsFalse(engine.IsFinished);
        }

        // 5 — урон эффекта розыгрыша
        [Test]
        public void DirectDamageOnPlay_DoesNotSkipPhase()
        {
            CardDefinition bomb = kit.Card("Динамит", 1, 1, 1, CardAbility.DirectDamageOnPlay, 50);
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            CardInstance card = BattleTestKit.GiveToHand(engine, BattleSide.Player, bomb);

            Assert.IsTrue(engine.PlayCard(card, 2).Success);

            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            Assert.AreEqual(12, engine.Boss.Health);
            Assert.AreEqual(1, PhaseEvents(engine.DrainEvents()).Count);
            Assert.AreEqual(BattlePhase.PlayerTurn, engine.Phase, "Ход игрока продолжается");
        }

        // 6
        [Test]
        public void SimultaneousAttacks_ResolveWithOneTransition()
        {
            BattleEngine engine = kit.PhasedBattle(filler, 6, 12, 9);
            Strikers(engine, 4, 4, 4, 4, 4);

            engine.EndPlayerTurn();
            List<BattleEvent> events = engine.DrainEvents();

            List<BattleEvent> bossHits = events.Where(e => e.Type == BattleEventType.HeroDamaged && e.Side == BattleSide.Boss).ToList();
            Assert.AreEqual(5, bossHits.Count, "Все пять ударов дошли до босса");
            Assert.AreEqual(new[] { 2, 0, 0, 0, 0 }, bossHits.Select(e => e.ValueAfter).ToArray(), "Удары после исчерпания фазы не уходят в следующую");
            Assert.AreEqual(1, PhaseEvents(events).Count, "Одна группа ударов — один переход");
            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            Assert.AreEqual(12, engine.Boss.Health);

            // Переход — после всех ударов группы: событие фазы идёт за последним ударом.
            int lastHit = events.IndexOf(bossHits.Last());
            Assert.Greater(events.IndexOf(PhaseEvents(events)[0]), lastHit);
        }

        // 7
        [Test]
        public void SecondPhase_HasOwnHealth_AndLostHealthIsNotRestored()
        {
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            AdvanceTo(engine, 1);
            Strikers(engine, 5);

            engine.EndPlayerTurn();

            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            Assert.AreEqual(12, engine.Boss.MaxHealth);
            Assert.AreEqual(7, engine.Boss.Health);
            Assert.AreEqual(new[] { 0, 7, 9 }, Enumerable.Range(0, 3).Select(engine.BossPhases.GetHealth).ToArray(), "Первая фаза не восстанавливается");
            Assert.AreEqual(16, engine.BossPhases.RemainingHealth);
        }

        // 8
        [Test]
        public void FinalPhaseDepleted_EndsBattleWithVictory()
        {
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            AdvanceTo(engine, 2);
            Assert.IsTrue(engine.BossPhases.IsFinalPhase);
            engine.Boss.Health = 3;
            Strikers(engine, 8);

            engine.EndPlayerTurn();
            List<BattleEvent> events = engine.DrainEvents();

            Assert.IsTrue(engine.IsFinished);
            Assert.AreEqual(BattleOutcome.Victory, engine.Outcome);
            Assert.AreEqual(BattlePhase.Finished, engine.Phase);
            Assert.IsEmpty(PhaseEvents(events), "После последней фазы перехода нет");
            Assert.AreEqual(1, events.Count(e => e.Type == BattleEventType.BattleEnded));
        }

        // 9
        [Test]
        public void Victory_IsNotAwardedAfterFirstOrSecondPhase()
        {
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            for (int phase = 1; phase <= 2; phase++)
            {
                int round = engine.Round;
                engine.Boss.Health = 1;
                CardInstance striker = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Добивающий", 1, 50, 30), 4);

                engine.EndPlayerTurn();

                Assert.AreEqual(phase, engine.BossPhases.CurrentIndex);
                Assert.IsFalse(engine.IsFinished, $"После фазы {phase} бой продолжается");
                Assert.AreEqual(BattleOutcome.None, engine.Outcome);
                Assert.AreEqual(BattlePhase.PlayerTurn, engine.Phase);
                Assert.AreEqual(round + 1, engine.Round, "Начался следующий раунд");
                engine.Player.MutableLanes[striker.Lane] = null;
            }
        }

        [Test]
        public void HeroDeathPriority_DefeatEvenIfPhaseDepletedAtSameTime()
        {
            CardDefinition bomb = kit.Card("Динамит", 1, 1, 1, CardAbility.DirectDamageOnPlay, 50);
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            engine.Player.Health = 0;
            CardInstance card = BattleTestKit.GiveToHand(engine, BattleSide.Player, bomb);

            engine.PlayCard(card, 0);

            Assert.AreEqual(BattleOutcome.Defeat, engine.Outcome);
            Assert.AreEqual(0, engine.BossPhases.CurrentIndex, "Бой окончен — фаза не меняется");
        }

        // 10
        [Test]
        public void Transition_KeepsBoardState()
        {
            CardDefinition bomb = kit.Card("Динамит", 1, 1, 1, CardAbility.DirectDamageOnPlay, 50);
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            CardInstance ally = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Ветеран", 2, 2, 6), 0);
            ally.Health = 4;
            ally.AttackBonus = 1;
            CardInstance enemy = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Громила", 2, 3, 5), 3);
            enemy.Health = 2;
            engine.AddTrap(engine.Boss, new LaneTrap(BattleSide.Player, 1, "Капкан", AbilityEffectType.DamageCard, 2, 1), null);
            CardInstance card = BattleTestKit.GiveToHand(engine, BattleSide.Player, bomb);

            engine.PlayCard(card, 2);

            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            Assert.AreSame(ally, engine.Player.GetLane(0));
            Assert.AreEqual(4, ally.Health, "Урон союзника сохранён");
            Assert.AreEqual(3, engine.GetAttack(ally), "Усиление сохранено");
            Assert.AreSame(card, engine.Player.GetLane(2), "Разыгранная карта на поле");
            Assert.AreSame(enemy, engine.Boss.GetLane(3));
            Assert.AreEqual(2, enemy.Health, "Карты босса не лечатся");
            Assert.IsNotNull(engine.Boss.GetTrap(1), "Ловушки остаются");
        }

        // 10, 11
        [Test]
        public void Transition_KeepsHandsDecksDiscardsAndEnergy()
        {
            CardDefinition bomb = kit.Card("Динамит", 2, 1, 1, CardAbility.DirectDamageOnPlay, 50);
            BattleEngine engine = kit.PhasedBattle(filler, 15, 12, 9);
            CardInstance fallen = BattleTestKit.PutOnBoard(engine, BattleSide.Player, filler, 4);
            CardInstance fallenBoss = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, filler, 4);
            fallen.Health = 0;
            fallenBoss.Health = 0;
            engine.RemoveDeadCards();
            CardInstance card = BattleTestKit.GiveToHand(engine, BattleSide.Player, bomb);
            engine.DrainEvents();

            int energy = engine.Player.Energy;
            int bossEnergy = engine.Boss.Energy;
            int hand = engine.Player.Hand.Count;
            int bossHand = engine.Boss.Hand.Count;
            int deck = engine.Player.Deck.Count;
            int bossDeck = engine.Boss.Deck.Count;
            int plays = engine.Player.PlaysThisRound;
            int bossAbilityReady = engine.BossAbilityReadyRound;
            List<CardInstance> discard = engine.Player.DiscardCards.ToList();
            List<CardInstance> bossDiscard = engine.Boss.DiscardCards.ToList();

            engine.PlayCard(card, 1);

            Assert.AreEqual(1, engine.BossPhases.CurrentIndex);
            Assert.AreEqual(energy - 2, engine.Player.Energy, "Энергия — только минус стоимость");
            Assert.AreEqual(bossEnergy, engine.Boss.Energy);
            Assert.AreEqual(hand - 1, engine.Player.Hand.Count);
            Assert.AreEqual(bossHand, engine.Boss.Hand.Count);
            Assert.AreEqual(deck, engine.Player.Deck.Count, "Колода игрока не сброшена");
            Assert.AreEqual(bossDeck, engine.Boss.Deck.Count, "Колода босса не сброшена");
            CollectionAssert.AreEqual(discard, engine.Player.DiscardCards, "Сброс игрока не тронут");
            CollectionAssert.AreEqual(bossDiscard, engine.Boss.DiscardCards, "Сброс босса не тронут");
            Assert.AreEqual(plays + 1, engine.Player.PlaysThisRound);
            Assert.AreEqual(bossAbilityReady, engine.BossAbilityReadyRound);
            Assert.AreEqual(BattlePhase.PlayerTurn, engine.Phase);
        }

        // 12
        [Test]
        public void Visuals_MatchCurrentPhase()
        {
            var phase2Portrait = new Texture2D(2, 4);
            try
            {
                var phases = new[]
                {
                    new BossPhaseDefinition("Спокойна", "Первая", 5, new BossPhaseVisuals(null, Color.white, "держит лицо", Color.red, string.Empty)),
                    new BossPhaseDefinition("В гневе", "Вторая", 5, new BossPhaseVisuals(phase2Portrait, new Color(1f, 0.8f, 0.7f, 1f), "в гневе", new Color(0.9f, 0.5f, 0.1f, 1f), "Ну всё!")),
                    new BossPhaseDefinition("Ва-банк", "Третья", 5, new BossPhaseVisuals(null, new Color(0.9f, 0.5f, 0.5f, 1f), string.Empty, new Color(0f, 0f, 0f, 0f), "Мой салун!"))
                };
                BattleEngine engine = kit.PhasedBattle(filler, phases);
                Texture2D bossPortrait = engine.BossDefinition.Portrait;

                BossPhaseVisuals look = engine.BossPhases.Current.Visuals;
                Assert.AreEqual("держит лицо", look.StateLabel);
                Assert.AreSame(bossPortrait, look.ResolvePortrait(bossPortrait), "Без своего портрета — основной портрет босса");

                engine.Boss.Health = 1;
                CardInstance striker = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Добивающий", 1, 9, 30), 4);
                engine.EndPlayerTurn();
                BattleEvent changed = PhaseEvents(engine.DrainEvents()).Single();

                look = engine.BossPhases.Current.Visuals;
                Assert.AreSame(phases[1], engine.BossPhases.Current);
                Assert.AreSame(engine.BossPhases.Phases[changed.Amount], engine.BossPhases.Current, "Событие указывает на текущую фазу");
                Assert.AreSame(phase2Portrait, look.ResolvePortrait(bossPortrait));
                Assert.AreEqual(new Color(1f, 0.8f, 0.7f, 1f), look.PortraitTint);
                Assert.AreEqual("в гневе", look.StateLabel);
                Assert.AreEqual(new Color(0.9f, 0.5f, 0.1f, 1f), look.BarColor);
                Assert.AreEqual("Ну всё!", look.TransitionLine);

                engine.Boss.Health = 1;
                engine.EndPlayerTurn();
                look = engine.BossPhases.Current.Visuals;
                Assert.AreSame(phases[2], engine.BossPhases.Current);
                Assert.AreSame(bossPortrait, look.ResolvePortrait(bossPortrait));
                Assert.AreEqual(BossPhaseVisuals.DefaultBarColor, look.BarColor, "Незаданный цвет полоски — цвет по умолчанию");
                Assert.AreEqual(string.Empty, look.StateLabel);
                engine.Player.MutableLanes[striker.Lane] = null;
            }
            finally
            {
                Object.DestroyImmediate(phase2Portrait);
            }
        }

        [Test]
        public void BossWithoutPhases_FightsInSinglePhaseWithLegacyHealth()
        {
            BattleEngine engine = kit.QuietBattle(filler);

            Assert.AreEqual(1, engine.BossPhases.Count);
            Assert.IsTrue(engine.BossPhases.IsFinalPhase);
            Assert.AreEqual(25, engine.Boss.Health);
            Assert.AreEqual(25, engine.BossDefinition.TotalHealth);
            Assert.IsFalse(engine.BossDefinition.HasConfiguredPhases);

            engine.Boss.Health = 1;
            Strikers(engine, 3);
            engine.EndPlayerTurn();
            Assert.AreEqual(BattleOutcome.Victory, engine.Outcome);
        }

        [Test]
        public void Stalemate_InIntermediatePhase_IsDefeat_InFinalPhaseComparesHealth()
        {
            BattleOutcome Play(params int[] phaseHealths)
            {
                BattleConfig config = kit.Config(kit.Deck("Empty"), kit.Deck("BossEmpty"));
                config.Boss.ConfigurePhases(BattleTestKit.Phases(phaseHealths));
                var engine = new BattleEngine(config, null, 1);
                engine.StartBattle();
                engine.Boss.Health = 1;
                Assert.IsTrue(engine.IsStalemate());
                engine.EndPlayerTurn();
                Assert.IsTrue(engine.IsFinished);
                return engine.Outcome;
            }

            Assert.AreEqual(BattleOutcome.Defeat, Play(3, 3, 3), "Промежуточная фаза: босс не побеждён");
            Assert.AreEqual(BattleOutcome.Victory, Play(3), "Последняя фаза: как прежде, решает здоровье");
        }

        [Test]
        public void PhaseRules_AreNotifiedOnStartAndEndOfEachPhase()
        {
            var first = ScriptableObject.CreateInstance<RecordingPhaseRule>();
            var second = ScriptableObject.CreateInstance<RecordingPhaseRule>();
            try
            {
                var phases = new[]
                {
                    new BossPhaseDefinition("Первая", string.Empty, 5, null, first),
                    new BossPhaseDefinition("Вторая", string.Empty, 5, null, second, null)
                };
                BattleEngine engine = kit.PhasedBattle(filler, phases);
                CollectionAssert.AreEqual(new[] { "start 0" }, first.Calls);
                Assert.IsEmpty(second.Calls);

                engine.Boss.Health = 1;
                CardInstance striker = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Добивающий", 1, 9, 30), 4);
                engine.EndPlayerTurn();

                CollectionAssert.AreEqual(new[] { "start 0", "end 0" }, first.Calls);
                CollectionAssert.AreEqual(new[] { "start 1" }, second.Calls, "Пустые ссылки на правила пропускаются");
                Assert.AreSame(engine, second.LastEngine);
                engine.Player.MutableLanes[striker.Lane] = null;
            }
            finally
            {
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        /// <summary>
        /// Правило фазы, которое только записывает вызовы.
        /// </summary>
        private sealed class RecordingPhaseRule : BossPhaseRule
        {
            public List<string> Calls { get; } = new List<string>();

            public BattleEngine LastEngine { get; private set; }

            public override void OnPhaseStarted(BossPhaseContext context)
            {
                Calls.Add($"start {context.PhaseIndex}");
                LastEngine = context.Engine;
            }

            public override void OnPhaseEnded(BossPhaseContext context)
            {
                Calls.Add($"end {context.PhaseIndex}");
            }
        }
    }
}
