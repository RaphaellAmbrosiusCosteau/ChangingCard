using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ChangingCard.Battle.Tests
{
    /// <summary>Проверяет размещение, боевые удары и окончание партии.</summary>
    public sealed class BattleRulesTests
    {
        private readonly List<CardDefinition> definitions = new List<CardDefinition>();

        /// <summary>Освобождает созданные в памяти определения карт.</summary>
        [TearDown]
        public void ReleaseDefinitions()
        {
            foreach (CardDefinition definition in definitions)
            {
                Object.DestroyImmediate(definition);
            }
            definitions.Clear();
        }

        /// <summary>Занятая и чужая линия отклоняются, лимит розыгрыша обновляется в новом раунде.</summary>
        [Test]
        public void PlayConsumesReserveAndRespectsLanesAndRoundLimit()
        {
            CardDefinition definition = MakeCard(2, 4);
            var engine = new BattleEngine(new BattleRules(laneCount: 2, maxPlaysPerRound: 1), 10,
                                          new[] { definition, definition }, new[] { null, definition });
            CardInstance first = engine.Player.Reserve[0];
            CardInstance second = engine.Player.Reserve[1];

            Assert.That(engine.PlayCard(first, 0).Success, Is.False);
            engine.StartBattle();
            engine.StartBattle();
            Assert.That(engine.Round, Is.EqualTo(1));
            Assert.That(engine.PlayCard(first, -1).Success, Is.False);
            Assert.That(engine.PlayCard(first, 2).Success, Is.False);
            Assert.That(engine.PlayCard(engine.Boss.GetLane(1), 0).Success, Is.False);

            Assert.That(engine.PlayCard(first, 0).Success, Is.True);
            Assert.That(engine.Player.GetLane(0), Is.SameAs(first));
            Assert.That(engine.Player.Reserve, Is.EqualTo(new[] { second }));
            Assert.That(engine.PlayCard(second, 0).Reason, Does.Contain("занята"));
            Assert.That(engine.PlayCard(second, 1).Reason, Does.Contain("Лимит"));
            Assert.That(engine.PlayCard(first, 1).Success, Is.False);

            engine.EndPlayerTurn();
            Assert.That(engine.Player.PlaysThisRound, Is.Zero);
            Assert.That(engine.PlayCard(second, 1).Success, Is.True);
        }

        /// <summary>Свежая карта ждёт раунд, а затем наносит ответный удар даже при гибели.</summary>
        [Test]
        public void NewCardsWaitThenOpposingCardsStrikeSimultaneously()
        {
            var engine = new BattleEngine(new BattleRules(laneCount: 1), 10,
                                          new[] { MakeCard(2, 3) }, new[] { MakeCard(2, 2) });
            engine.StartBattle();
            CardInstance player = engine.Player.Reserve[0];
            CardInstance opponent = engine.Boss.GetLane(0);
            engine.PlayCard(player, 0);
            engine.DrainEvents();

            engine.EndPlayerTurn();
            var attacks = engine.DrainEvents().Where(e => e.Type == BattleEventType.Attack).ToArray();
            Assert.That(attacks.Select(e => e.Card), Is.EqualTo(new[] { opponent }));
            Assert.That(attacks[0].Target, Is.SameAs(player));
            Assert.That(player.Health, Is.EqualTo(1));
            Assert.That(opponent.Health, Is.EqualTo(2));

            engine.EndPlayerTurn();
            List<BattleEvent> events = engine.DrainEvents();
            Assert.That(events.Where(e => e.Type == BattleEventType.Attack).Select(e => e.Card),
                        Is.EqualTo(new[] { player, opponent }));
            Assert.That(events.FindLastIndex(e => e.Type == BattleEventType.Attack),
                        Is.LessThan(events.FindIndex(e => e.Type == BattleEventType.CardDamaged)));
            Assert.That(events.Count(e => e.Type == BattleEventType.CardDestroyed), Is.EqualTo(2));
            Assert.That(engine.Player.GetLane(0), Is.Null);
            Assert.That(engine.Boss.GetLane(0), Is.Null);
            Assert.That(engine.Player.Health, Is.EqualTo(20));
            Assert.That(engine.Boss.Health, Is.EqualTo(10));
            Assert.That(engine.Outcome, Is.EqualTo(BattleOutcome.Victory));
        }

        /// <summary>В свободной линии удар получает герой. После поражения команда завершения хода отклоняется.</summary>
        [Test]
        public void OpenLanesDamageHeroesAndDefeatHasPriorityOnSimultaneousLethal()
        {
            var engine = new BattleEngine(new BattleRules(playerHealth: 4, laneCount: 2), 5,
                                          new[] { MakeCard(5, 1) }, new[] { null, MakeCard(2, 1) });
            engine.StartBattle();
            engine.PlayCard(engine.Player.Reserve[0], 0);
            engine.EndPlayerTurn();
            Assert.That(engine.Boss.Health, Is.EqualTo(5));
            Assert.That(engine.Player.Health, Is.EqualTo(2));
            engine.DrainEvents();

            engine.EndPlayerTurn();
            Assert.That(engine.Player.Health, Is.Zero);
            Assert.That(engine.Boss.Health, Is.Zero);
            Assert.That(engine.Outcome, Is.EqualTo(BattleOutcome.Defeat));
            Assert.That(engine.Phase, Is.EqualTo(BattlePhase.Finished));
            Assert.That(engine.DrainEvents().Count(e => e.Type == BattleEventType.HeroDamaged), Is.EqualTo(2));
            Assert.That(engine.EndPlayerTurn().Success, Is.False);
            Assert.That(engine.DrainEvents(), Is.Empty);
        }

        /// <summary>Создаёт временное определение карты с нужными характеристиками.</summary>
        /// <param name="attack">Атака карты.</param>
        /// <param name="health">Здоровье карты.</param>
        private CardDefinition MakeCard(int attack, int health)
        {
            var definition = ScriptableObject.CreateInstance<CardDefinition>();
            definition.Configure("Карта", "", Faction.Warriors, 1, attack, health);
            definitions.Add(definition);
            return definition;
        }
    }
}
