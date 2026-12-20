using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Проверки способностей из данных (<see cref="CardAbilitySpec"/>) и прежних способностей, которые теперь
    /// выполняет та же система: копия при гибели, перемещение, уклонение, ловушки, сброс, одновременная гибель.
    /// Карты создаются в памяти — ассеты игры не меняются.
    /// </summary>
    public sealed class AbilityTests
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

        private static CardAbilitySpec CopyOnDeath(int generations = 0)
        {
            return new CardAbilitySpec(AbilityTrigger.OnDestroyed, AbilityEffectType.CopySelfToHand, AbilityTarget.Self).WithCopyGenerations(generations);
        }

        private static CardAbilitySpec StepAbility()
        {
            return new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.MoveToLane, AbilityTarget.ChosenAdjacentLane, 0).WithLimits(0, 1);
        }

        private static void Kill(BattleEngine engine, params CardInstance[] cards)
        {
            foreach (CardInstance card in cards)
            {
                card.Health = 0;
            }

            engine.RemoveDeadCards();
        }

        private static List<BattleEvent> Events(BattleEngine engine, BattleEventType type)
        {
            return engine.DrainEvents().Where(e => e.Type == type).ToList();
        }

        // ---------------------------------------------------------------- 1–4. Копия при гибели

        [Test]
        public void CopyOnDeath_PutsNewInstanceOfSameDefinitionIntoHand_NotOnBoard()
        {
            CardDefinition phoenix = kit.CardWith("Феникс", 2, 2, 3, CopyOnDeath());
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance original = BattleTestKit.PutOnBoard(engine, BattleSide.Player, phoenix, 2);
            original.AttackBonus = 2;
            int handBefore = engine.Player.Hand.Count;

            Kill(engine, original);

            Assert.AreEqual(handBefore + 1, engine.Player.Hand.Count, "Копия в руке");
            CardInstance copy = engine.Player.Hand.Last();
            Assert.AreNotSame(original, copy, "Копия — новая карта боя");
            Assert.AreNotEqual(original.Id, copy.Id);
            Assert.AreSame(phoenix, copy.Definition, "Определение общее");
            Assert.AreEqual(1, copy.Generation);
            Assert.AreEqual(phoenix.Health, copy.Health, "Те же характеристики определения");
            Assert.AreEqual(0, copy.AttackBonus, "Усиления погибшей карты не копируются");
            Assert.AreEqual(original.Abilities.Count, copy.Abilities.Count, "Те же способности");
            Assert.AreEqual(BattleSide.Player, copy.Owner);
            Assert.IsFalse(copy.IsOnBoard, "Копия не появляется на поле");
            Assert.IsNull(engine.Player.GetLane(2));
            CollectionAssert.AreEqual(new[] { original }, engine.Player.DiscardCards.ToArray(), "Исходная карта — в сбросе");
            CollectionAssert.AreEqual(new[] { phoenix }, engine.Player.Discard.ToArray());
        }

        [Test]
        public void CopyOnDeath_WithFullHand_CopyGoesToDiscard()
        {
            CardDefinition phoenix = kit.CardWith("Феникс", 2, 2, 3, CopyOnDeath());
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            while (engine.Player.Hand.Count < engine.Rules.MaxHandSize)
            {
                BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Unplayable);
            }

            CardInstance original = BattleTestKit.PutOnBoard(engine, BattleSide.Player, phoenix, 0);
            engine.DrainEvents();
            Kill(engine, original);

            Assert.AreEqual(engine.Rules.MaxHandSize, engine.Player.Hand.Count, "Рука не переполняется");
            Assert.AreEqual(2, engine.Player.DiscardCards.Count, "Исходная карта и копия — в сбросе");
            CardInstance copy = engine.Player.DiscardCards[1];
            Assert.AreNotSame(original, copy);
            Assert.AreSame(phoenix, copy.Definition);
            BattleEvent created = Events(engine, BattleEventType.CardCreated).Single();
            Assert.AreEqual(0, created.Amount, "Событие сообщает, что копия ушла в сброс");
        }

        [Test]
        public void CopyOnDeath_CopyDoesNotCopyItself_UnlessGenerationsAllowIt()
        {
            CardDefinition once = kit.CardWith("Феникс", 2, 2, 3, CopyOnDeath());
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance original = BattleTestKit.PutOnBoard(engine, BattleSide.Player, once, 0);
            Kill(engine, original);
            CardInstance copy = engine.Player.Hand.Last();
            Assert.IsFalse(engine.GetAbilityStatus(copy, 0).Success, "У копии способность не готова");

            engine.Player.Energy = 10;
            Assert.IsTrue(engine.PlayCard(copy, 1).Success);
            int handBefore = engine.Player.Hand.Count;
            Kill(engine, copy);
            Assert.AreEqual(handBefore, engine.Player.Hand.Count, "Копия новых копий не создаёт");
            Assert.AreEqual(2, engine.Player.DiscardCards.Count);

            // Настройка разрешает копировать ещё одно поколение: оригинал → копия 1 → копия 2, дальше — нет.
            CardDefinition twice = kit.CardWith("Феникс-2", 2, 2, 3, CopyOnDeath(1));
            BattleEngine second = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            second.Player.Energy = 10;
            CardInstance first = BattleTestKit.PutOnBoard(second, BattleSide.Player, twice, 0);
            Kill(second, first);
            CardInstance copy1 = second.Player.Hand.Single(card => card.Definition == twice);
            Assert.AreEqual(1, copy1.Generation);
            Assert.IsTrue(second.PlayCard(copy1, 1).Success);
            Kill(second, copy1);
            CardInstance copy2 = second.Player.Hand.Single(card => card.Definition == twice);
            Assert.AreEqual(2, copy2.Generation);
            Assert.IsTrue(second.PlayCard(copy2, 2).Success);
            Kill(second, copy2);
            Assert.IsFalse(second.Player.Hand.Any(card => card.Definition == twice), "Третьего поколения нет");
            Assert.AreEqual(3, second.Player.DiscardCards.Count);
        }

        [Test]
        public void SimultaneousDeaths_EachCopyAbilityFiresExactlyOnce()
        {
            CardDefinition phoenix = kit.CardWith("Феникс", 2, 1, 1, CopyOnDeath());
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance left = BattleTestKit.PutOnBoard(engine, BattleSide.Player, phoenix, 1);
            CardInstance right = BattleTestKit.PutOnBoard(engine, BattleSide.Player, phoenix, 3);
            BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 1, 3, 9), 1);
            BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 1, 3, 9), 3);
            // Места в руке — только на одну копию.
            while (engine.Player.Hand.Count < engine.Rules.MaxHandSize - 1)
            {
                BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Unplayable);
            }

            engine.DrainEvents();
            engine.EndPlayerTurn();
            List<BattleEvent> events = engine.DrainEvents();

            Assert.IsNull(engine.Player.GetLane(1));
            Assert.IsNull(engine.Player.GetLane(3));
            Assert.AreEqual(2, events.Count(e => e.Type == BattleEventType.CardDestroyed && e.Side == BattleSide.Player), "Каждая гибель — один раз");
            Assert.AreEqual(2, events.Count(e => e.Type == BattleEventType.CardCreated), "Каждая способность — один раз");
            Assert.AreEqual(1, engine.Player.Hand.Count(card => card.Definition == phoenix), "Одна копия поместилась в руку");
            Assert.AreEqual(1, engine.Player.DiscardCards.Count(card => card.IsCopy), "Вторая ушла в сброс");
            Assert.AreEqual(engine.Rules.MaxHandSize, engine.Player.Hand.Count);
            CollectionAssert.IsSubsetOf(new[] { left, right }, engine.Player.DiscardCards.ToArray(), "Оригиналы в сбросе по одному разу");
            Assert.AreEqual(1, engine.Player.DiscardCards.Count(card => card == left));
            Assert.AreEqual(1, engine.Player.DiscardCards.Count(card => card == right));
        }

        [Test]
        public void ChainedDeaths_FromDeathEffects_AreResolvedOnce()
        {
            // Гибель первой карты ранит вторую насмерть: обе гибели и обе копии — по одному разу.
            var revenge = new CardAbilitySpec(AbilityTrigger.OnDestroyed, AbilityEffectType.DamageCard, AbilityTarget.AllEnemies, 5);
            CardDefinition bomber = kit.CardWith("Подрывник", 2, 0, 1, revenge, CopyOnDeath());
            CardDefinition victim = kit.CardWith("Жертва", 2, 0, 2, CopyOnDeath());
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance mine = BattleTestKit.PutOnBoard(engine, BattleSide.Player, bomber, 0);
            CardInstance theirs = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, victim, 4);
            engine.DrainEvents();

            Kill(engine, mine);
            List<BattleEvent> events = engine.DrainEvents();

            Assert.AreEqual(2, events.Count(e => e.Type == BattleEventType.CardDestroyed));
            Assert.AreEqual(2, events.Count(e => e.Type == BattleEventType.CardCreated));
            Assert.IsFalse(theirs.IsOnBoard);
            Assert.AreEqual(1, engine.Boss.Hand.Count(card => card.Definition == victim), "Копия врага — в руке босса");
        }

        // ---------------------------------------------------------------- 5–7. Перемещение

        [Test]
        public void Move_ToFreeAdjacentLane_KeepsStateAndCharacteristics()
        {
            CardDefinition scout = kit.CardWith("Лазутчик", 1, 2, 4, StepAbility());
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance card = BattleTestKit.PutOnBoard(engine, BattleSide.Player, scout, 1);
            card.Health = 3;
            card.AttackBonus = 1;
            card.Weakness = 1;

            Assert.IsTrue(engine.ActivateAbility(card, 0, AbilityChoice.ForLane(2)).Success);

            Assert.AreEqual(2, card.Lane);
            Assert.AreSame(card, engine.Player.GetLane(2));
            Assert.IsNull(engine.Player.GetLane(1));
            Assert.AreEqual(3, card.Health, "Здоровье сохраняется");
            Assert.AreEqual(1, card.AttackBonus);
            Assert.AreEqual(1, card.Weakness);
            Assert.AreEqual(0, card.PlacedRound, "Раунд выставления не меняется");
            Assert.IsFalse(engine.CanActivateAbility(card, 0).Success, "Раз в раунд");
        }

        [Test]
        public void Move_IntoOccupiedOrDistantLane_IsRefused()
        {
            CardDefinition scout = kit.CardWith("Лазутчик", 1, 2, 4, StepAbility());
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance card = BattleTestKit.PutOnBoard(engine, BattleSide.Player, scout, 1);
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Союзник", 1, 1, 1), 2);
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Союзник", 1, 1, 1), 0);

            ActionResult occupied = engine.ActivateAbility(card, 0, AbilityChoice.ForLane(2));
            Assert.IsFalse(occupied.Success);
            StringAssert.Contains("занята", occupied.Reason);
            Assert.IsFalse(engine.ActivateAbility(card, 0, AbilityChoice.ForLane(3)).Success, "Только соседняя линия");
            ActionResult blocked = engine.CanActivateAbility(card, 0);
            Assert.IsFalse(blocked.Success, "Обе соседние заняты");
            Assert.AreEqual("Рядом нет пустой линии", blocked.Reason);
            Assert.AreEqual(1, card.Lane);
            Assert.AreEqual(0, card.Abilities[0].UsesThisRound, "Отказ не тратит способность");
        }

        [Test]
        public void Move_DoesNotGrantExtraAttack()
        {
            CardDefinition scout = kit.CardWith("Лазутчик", 1, 2, 4, StepAbility());
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance veteran = BattleTestKit.PutOnBoard(engine, BattleSide.Player, scout, 1);
            CardInstance fresh = BattleTestKit.GiveToHand(engine, BattleSide.Player, scout);
            engine.Player.Energy = 10;
            Assert.IsTrue(engine.PlayCard(fresh, 3).Success);
            Assert.IsTrue(engine.ActivateAbility(veteran, 0, AbilityChoice.ForLane(2)).Success);
            Assert.IsTrue(engine.MoveCard(fresh, 4).Success, "Совместимо с прежним API перемещения");
            int bossHealth = engine.Boss.Health;
            engine.DrainEvents();

            engine.EndPlayerTurn();
            List<BattleEvent> attacks = Events(engine, BattleEventType.Attack);

            Assert.AreEqual(1, attacks.Count(e => e.Card == veteran), "Переместившаяся карта атакует один раз");
            Assert.AreEqual(0, attacks.Count(e => e.Card == fresh), "Новая карта не атакует в раунд выставления, даже после перемещения");
            Assert.AreEqual(bossHealth - 2, engine.Boss.Health);
        }

        [Test]
        public void AutomaticMove_BeforeAttack_ByLegacyNomad_AttacksOnce()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance nomad = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Тагир", 5, 3, 5, CardAbility.NomadShift), 2);
            BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Стена", 50, 0, 9), 2);
            int bossHealth = engine.Boss.Health;
            engine.DrainEvents();

            engine.EndPlayerTurn();
            List<BattleEvent> events = engine.DrainEvents();

            Assert.AreEqual(1, nomad.Lane, "Ушёл в левую открытую линию");
            Assert.AreEqual(1, events.Count(e => e.Type == BattleEventType.CardMoved && e.Card == nomad));
            Assert.AreEqual(1, events.Count(e => e.Type == BattleEventType.Attack && e.Card == nomad));
            Assert.AreEqual(bossHealth - 3, engine.Boss.Health, "Удар по герою через открытую линию");
        }

        // ---------------------------------------------------------------- 8–9. Уклонение

        [Test]
        public void Evade_DodgesNextAttackOnce_AndCardStillStrikes()
        {
            var dodge = new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.Evade, AbilityTarget.Self, 1);
            CardDefinition dancer = kit.CardWith("Танцор", 1, 1, 5, dodge);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance attacker = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 2, 20), 1);
            CardInstance card = BattleTestKit.GiveToHand(engine, BattleSide.Player, dancer);
            engine.Player.Energy = 10;
            Assert.IsTrue(engine.PlayCard(card, 1).Success);
            Assert.AreEqual(1, card.EvadeCharges);
            engine.DrainEvents();

            engine.EndPlayerTurn();
            List<BattleEvent> round1 = engine.DrainEvents();
            Assert.AreEqual(5, card.Health, "Первая атака — мимо");
            Assert.AreEqual(0, card.EvadeCharges, "Уклонение потрачено");
            BattleEvent evaded = round1.Single(e => e.Type == BattleEventType.AttackEvaded);
            Assert.AreSame(card, evaded.Card);
            Assert.AreSame(attacker, evaded.Target);

            engine.EndPlayerTurn();
            List<BattleEvent> round2 = engine.DrainEvents();
            Assert.AreEqual(3, card.Health, "Вторая атака попадает");
            Assert.IsFalse(round2.Any(e => e.Type == BattleEventType.AttackEvaded));
            Assert.AreEqual(19, attacker.Health, "Уклонившаяся карта сама бьёт во втором раунде");
        }

        [Test]
        public void Evade_WorksForSimultaneousAttacks_AndAgainstOneOfTwoHits()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance a = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("А", 1, 1, 5), 0);
            CardInstance b = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Б", 1, 1, 5), 4);
            CardInstance enemyA = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 3, 9), 0);
            CardInstance enemyB = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 3, 9), 4);
            engine.GrantEvade(a, 1);
            engine.GrantEvade(b, 1);
            engine.DrainEvents();

            engine.EndPlayerTurn();
            Assert.AreEqual(2, Events(engine, BattleEventType.AttackEvaded).Count);
            Assert.AreEqual(5, a.Health);
            Assert.AreEqual(5, b.Health);
            Assert.AreEqual(8, enemyA.Health, "Удары уклонившихся карт тоже прошли");
            Assert.AreEqual(8, enemyB.Health);

            // Два удара по одной карте: от первого уклонилась, второй попал.
            engine.GrantEvade(a, 1);
            engine.ResolveHit(enemyA, a, 3);
            engine.ResolveHit(enemyB, a, 3);
            Assert.AreEqual(2, a.Health);
            Assert.AreEqual(0, a.EvadeCharges);
        }

        [Test]
        public void Evade_DoesNotBlockEffectDamage()
        {
            ConsumableDefinition bomb = kit.Consumable(ConsumableType.SmallDamage, 2);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1), null, bomb);
            CardInstance enemy = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 0, 5), 2);
            engine.GrantEvade(enemy, 1);

            Assert.IsTrue(engine.UseConsumable(BattleSide.Player, 0, enemy).Success);

            Assert.AreEqual(3, enemy.Health, "Урон эффекта — не атака");
            Assert.AreEqual(1, enemy.EvadeCharges, "Уклонение не потрачено");
        }

        [Test]
        public void Evade_RefreshedEachRound_DoesNotStack()
        {
            var dodge = new CardAbilitySpec(AbilityTrigger.RoundStart, AbilityEffectType.Evade, AbilityTarget.Self, 1);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance card = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.CardWith("Ловкач", 1, 0, 5, dodge), 1);
            engine.EndPlayerTurn();
            engine.EndPlayerTurn();
            Assert.AreEqual(1, card.EvadeCharges, "Запас не растёт выше силы способности");
        }

        // ---------------------------------------------------------------- 10–11. Ловушки

        [Test]
        public void Trap_SetByActivation_OnChosenEnemyLane_OnePerLane()
        {
            var trapSpec = new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.SetLaneTrap, AbilityTarget.ChosenEnemyLane)
                .WithTrap(AbilityEffectType.DamageCard, 2, 2).WithLimits(2);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance hunter = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.CardWith("Охотник", 2, 1, 3, trapSpec), 0);

            Assert.AreEqual(AbilityChoiceKind.EnemyLane, engine.GetAbilityChoiceKind(hunter, 0));
            Assert.IsTrue(engine.ActivateAbility(hunter, 0, AbilityChoice.ForLane(3)).Success);
            LaneTrap trap = engine.Boss.GetTrap(3);
            Assert.IsNotNull(trap, "Ловушка на линии противника");
            Assert.AreEqual(BattleSide.Player, trap.Owner);
            Assert.AreEqual(2, trap.ChargesLeft);
            Assert.IsEmpty(engine.Player.Traps, "На своих линиях ловушек нет");

            ActionResult again = engine.ActivateAbility(hunter, 0, AbilityChoice.ForLane(3));
            Assert.IsFalse(again.Success);
            StringAssert.Contains("уже стоит ловушка", again.Reason);
            Assert.IsFalse(engine.ActivateAbility(hunter, 0, AbilityChoice.ForLane(7)).Success, "Нет такой линии");
        }

        [Test]
        public void Trap_TriggersOnPlacement_ThenDisappearsWhenChargesRunOut()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            engine.AddTrap(engine.Player, new LaneTrap(BattleSide.Boss, 2, "Капкан", AbilityEffectType.DamageCard, 2, 2), null);
            CardInstance fragile = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Хрупкий", 1, 1, 2));
            CardInstance sturdy = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Крепкий", 1, 1, 5));
            CardInstance elsewhere = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Сосед", 1, 1, 5));
            engine.Player.Energy = 10;
            engine.DrainEvents();

            Assert.IsTrue(engine.PlayCard(elsewhere, 1).Success);
            Assert.AreEqual(5, elsewhere.Health, "Другие линии ловушка не трогает");

            Assert.IsTrue(engine.PlayCard(fragile, 2).Success);
            Assert.IsFalse(fragile.IsOnBoard, "Ловушка убила карту");
            Assert.AreEqual(1, engine.Player.GetTrap(2).ChargesLeft);

            Assert.IsTrue(engine.PlayCard(sturdy, 2).Success);
            Assert.AreEqual(3, sturdy.Health);
            Assert.IsNull(engine.Player.GetTrap(2), "Заряды кончились — ловушки нет");
            Assert.IsEmpty(engine.Player.Traps);
            List<BattleEvent> events = engine.DrainEvents();
            Assert.AreEqual(2, events.Count(e => e.Type == BattleEventType.TrapTriggered));
            Assert.AreEqual(1, events.Count(e => e.Type == BattleEventType.TrapRemoved));
        }

        [Test]
        public void Trap_OnPlayAtOppositeLane_ByBoss_AndClearedWhenBattleEnds()
        {
            var trapSpec = new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.SetLaneTrap, AbilityTarget.OppositeLane)
                .WithTrap(AbilityEffectType.Weaken, 1, 1);
            CardDefinition trapper = kit.CardWith("Капканщик", 1, 1, 9, trapSpec);
            BattleConfig config = kit.Config(kit.Deck("A", BattleTestKit.Repeat(kit.Card("Боец", 1, 1, 1), 6)), kit.Deck("Boss", BattleTestKit.Repeat(trapper, 6)));
            var engine = new BattleEngine(config, null, 3);
            engine.StartBattle();

            engine.EndPlayerTurn();
            Assert.IsNotEmpty(engine.Player.Traps, "Босс разыграл карту и поставил ловушку напротив неё");
            LaneTrap trap = engine.Player.Traps[0];
            Assert.AreEqual(BattleSide.Boss, trap.Owner);
            Assert.IsNotNull(engine.Boss.GetLane(trap.Lane), "Ловушка — на линии напротив карты босса");

            engine.Boss.Health = 0;
            Assert.IsTrue(engine.CheckBattleEnd());
            Assert.IsEmpty(engine.Player.Traps, "После боя ловушки не остаются");
            Assert.IsEmpty(engine.Boss.Traps);
        }

        // ---------------------------------------------------------------- 12–13. Сброс

        [Test]
        public void ReturnFromDiscard_SameInstance_ResetState_OwnerKept_OnlyOwnExistingCards()
        {
            var recall = new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.ReturnFromDiscard, AbilityTarget.ChosenOwnDiscard).WithLimits(2);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance priest = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.CardWith("Знахарь", 2, 0, 4, recall), 0);
            CardInstance fallen = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Павший", 2, 2, 3), 1);
            CardInstance enemy = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 1, 1), 1);
            fallen.Weakness = 1;
            fallen.AttackBonus = 2;
            Kill(engine, fallen, enemy);
            CardInstance inHand = engine.Player.Hand[0];

            Assert.AreEqual(AbilityChoiceKind.OwnDiscard, engine.GetAbilityChoiceKind(priest, 0));
            Assert.IsFalse(engine.ActivateAbility(priest, 0, AbilityChoice.ForCard(enemy)).Success, "Чужой сброс выбирать нельзя");
            Assert.IsFalse(engine.ActivateAbility(priest, 0, AbilityChoice.ForCard(inHand)).Success, "Карты нет в сбросе");
            Assert.IsFalse(engine.ActivateAbility(priest, 0, AbilityChoice.None).Success, "Без выбора нельзя");
            Assert.AreEqual(0, priest.Abilities[0].UsesThisBattle, "Отказы не тратят заряды");

            int handBefore = engine.Player.Hand.Count;
            Assert.IsTrue(engine.ActivateAbility(priest, 0, AbilityChoice.ForCard(fallen)).Success);
            Assert.AreEqual(handBefore + 1, engine.Player.Hand.Count);
            Assert.AreSame(fallen, engine.Player.Hand.Last(), "Возвращается та же карта боя");
            Assert.AreEqual(BattleSide.Player, fallen.Owner);
            Assert.IsFalse(fallen.IsOnBoard);
            Assert.AreEqual(3, fallen.Health, "Здоровье восстановлено");
            Assert.AreEqual(0, fallen.Weakness);
            Assert.AreEqual(0, fallen.AttackBonus);
            Assert.IsEmpty(engine.Player.DiscardCards);
            CollectionAssert.AreEqual(new[] { enemy }, engine.Boss.DiscardCards.ToArray(), "Сброс противника не тронут");

            ActionResult empty = engine.CanActivateAbility(priest, 0);
            Assert.IsFalse(empty.Success);
            Assert.AreEqual("В вашем сбросе нет карт", empty.Reason);
        }

        [Test]
        public void ReturnFromDiscard_RespectsMaxHandSize()
        {
            var recall = new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.ReturnFromDiscard, AbilityTarget.ChosenOwnDiscard);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance priest = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.CardWith("Знахарь", 2, 0, 4, recall), 0);
            CardInstance fallen = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Павший", 2, 2, 3), 1);
            Kill(engine, fallen);
            while (engine.Player.Hand.Count < engine.Rules.MaxHandSize)
            {
                BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Unplayable);
            }

            ActionResult full = engine.ActivateAbility(priest, 0, AbilityChoice.ForCard(fallen));
            Assert.IsFalse(full.Success);
            StringAssert.Contains("Рука заполнена", full.Reason);
            CollectionAssert.Contains(engine.Player.DiscardCards.ToArray(), fallen);
        }

        [Test]
        public void CopyFromDiscard_OnPlay_CreatesNewInstance_OriginalStaysInDiscard()
        {
            var echo = new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.CopyFromDiscard, AbilityTarget.ChosenOwnDiscard);
            CardDefinition mirror = kit.CardWith("Зеркальщик", 1, 1, 2, echo);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardDefinition heroDefinition = kit.Card("Герой", 3, 3, 3);
            CardInstance fallen = BattleTestKit.PutOnBoard(engine, BattleSide.Player, heroDefinition, 1);
            CardInstance enemy = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 1, 1), 1);
            Kill(engine, fallen, enemy);
            CardInstance card = BattleTestKit.GiveToHand(engine, BattleSide.Player, mirror);
            engine.Player.Energy = 10;

            Assert.AreEqual(AbilityChoiceKind.OwnDiscard, engine.GetPlayChoiceKind(card, 2));
            Assert.IsTrue(engine.RequiresPlayTarget(card));
            Assert.IsFalse(engine.PlayCard(card, 2, AbilityChoice.ForCard(enemy)).Success, "Карта противника не подходит");
            Assert.IsFalse(engine.PlayCard(card, 2).Success, "Нужен выбор");
            Assert.IsTrue(engine.Player.Hand.Contains(card), "Отказ ничего не тратит");

            Assert.IsTrue(engine.PlayCard(card, 2, AbilityChoice.ForCard(fallen)).Success);
            CardInstance copy = engine.Player.Hand.Last();
            Assert.AreNotSame(fallen, copy, "Копия — новая карта боя");
            Assert.AreSame(heroDefinition, copy.Definition);
            Assert.AreEqual(1, copy.Generation);
            CollectionAssert.AreEqual(new[] { fallen }, engine.Player.DiscardCards.ToArray(), "Оригинал остаётся в сбросе");
        }

        [Test]
        public void DiscardAbility_OnPlay_WithEmptyDiscard_NeedsNoChoice()
        {
            var echo = new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.CopyFromDiscard, AbilityTarget.ChosenOwnDiscard);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance card = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.CardWith("Зеркальщик", 1, 1, 2, echo));
            Assert.AreEqual(AbilityChoiceKind.None, engine.GetPlayChoiceKind(card, 0));
            int hand = engine.Player.Hand.Count;
            Assert.IsTrue(engine.PlayCard(card, 0).Success);
            Assert.AreEqual(hand - 1, engine.Player.Hand.Count, "Способности не из чего копировать");
        }

        // ---------------------------------------------------------------- Общие правила способностей

        [Test]
        public void SeveralAbilities_OnOneCard_AllFire_AndLimitsAreCountedPerCard()
        {
            var shield = new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.Shield, AbilityTarget.Self, 2);
            var hit = new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.DamageCard, AbilityTarget.OppositeEnemy, 1);
            var burst = new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.DamageHero, AbilityTarget.EnemyHero, 2).WithLimits(0, 0, 1);
            CardDefinition knight = kit.CardWith("Рыцарь", 1, 1, 3, shield, hit, burst);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance enemy = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 0, 5), 2);
            CardInstance card = BattleTestKit.GiveToHand(engine, BattleSide.Player, knight);
            engine.Player.Energy = 10;

            Assert.IsTrue(engine.PlayCard(card, 2).Success);
            Assert.AreEqual(2, card.Shield);
            Assert.AreEqual(4, enemy.Health);

            int bossHealth = engine.Boss.Health;
            Assert.IsTrue(engine.ActivateAbility(card, 2, AbilityChoice.None).Success);
            Assert.AreEqual(bossHealth - 2, engine.Boss.Health);
            ActionResult cooldown = engine.CanActivateAbility(card, 2);
            Assert.IsFalse(cooldown.Success);
            StringAssert.Contains("Перезарядка", cooldown.Reason);
            Assert.IsFalse(engine.ActivateAbility(card, 0, AbilityChoice.None).Success, "Способность розыгрыша не активируется");

            engine.EndPlayerTurn();
            StringAssert.Contains("Перезарядка: ещё 1", engine.CanActivateAbility(card, 2).Reason);
            engine.EndPlayerTurn();
            Assert.IsTrue(engine.CanActivateAbility(card, 2).Success, "Перезарядка прошла");
        }

        [Test]
        public void OnDamaged_FiresAfterAllSimultaneousHits_OnlyForSurvivors()
        {
            var thorns = new CardAbilitySpec(AbilityTrigger.OnDamaged, AbilityEffectType.Weaken, AbilityTarget.Source, 1);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance survivor = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.CardWith("Ёж", 1, 0, 9, thorns), 1);
            CardInstance doomed = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.CardWith("Ёжик", 1, 0, 1, thorns), 3);
            CardInstance attacker = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 2, 9), 1);
            CardInstance killer = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 2, 9), 3);

            engine.EndPlayerTurn();

            Assert.AreEqual(7, survivor.Health);
            Assert.AreEqual(1, attacker.Weakness, "Выживший ответил обидчику");
            Assert.IsFalse(doomed.IsOnBoard);
            Assert.AreEqual(0, killer.Weakness, "Погибшая карта «получив урон» не срабатывает");
        }

        [Test]
        public void ActivatedAbility_OnlyInOwnTurn_AndOnlyOnBoard()
        {
            var burst = new CardAbilitySpec(AbilityTrigger.Activated, AbilityEffectType.DamageHero, AbilityTarget.EnemyHero, 1);
            CardDefinition definition = kit.CardWith("Стрелок", 1, 1, 3, burst);
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            CardInstance inHand = BattleTestKit.GiveToHand(engine, BattleSide.Player, definition);
            Assert.AreEqual("Карта не на поле", engine.CanActivateAbility(inHand, 0).Reason);
            CardInstance enemy = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, definition, 0);
            Assert.IsFalse(engine.CanActivateAbility(enemy, 0).Success, "Не в ход босса");
        }

        // ---------------------------------------------------------------- 15. Прежние способности через новую систему

        [Test]
        public void Legacy_OnPlayAbilities_WorkAsBefore()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            engine.Player.Energy = 10;
            CardInstance e1 = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 3, 9), 0);
            CardInstance e2 = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 5, 9), 2);

            CardInstance tester = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Тестировщица", 1, 1, 3, CardAbility.WeakenTarget, 1));
            Assert.IsTrue(engine.RequiresPlayTarget(tester));
            Assert.AreEqual("Выберите карту противника для способности", engine.PlayCard(tester, 4).Reason);
            Assert.IsTrue(engine.PlayCard(tester, 4, e1).Success);
            Assert.AreEqual(1, e1.Weakness);

            CardInstance cardsharp = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Шулер", 1, 2, 2, CardAbility.WeakenOpposite, 2));
            Assert.IsFalse(engine.RequiresPlayTarget(cardsharp));
            Assert.IsTrue(engine.PlayCard(cardsharp, 2).Success);
            Assert.AreEqual(2, e2.Weakness);

            int bossHealth = engine.Boss.Health;
            CardInstance mikula = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Микула", 1, 2, 4, CardAbility.DirectDamageOnPlay, 2));
            Assert.IsTrue(engine.PlayCard(mikula, 3).Success);
            Assert.AreEqual(bossHealth - 2, engine.Boss.Health);

            CardInstance rustam = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Рустам", 1, 1, 3, CardAbility.PushOpposite, 1));
            Assert.IsTrue(engine.PlayCard(rustam, 0).Success);
            Assert.AreEqual(1, e1.Lane, "Сдвинут в соседнюю пустую линию");
            Assert.AreEqual(1, e1.Weakness, "Сдвиг вместо ослабления");
        }

        [Test]
        public void Legacy_PushWithoutRoom_Weakens_AndWeakenTargetWithoutEnemies_NeedsNoTarget()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 1, 1, 1));
            engine.Player.Energy = 10;
            CardInstance tester = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Тестировщица", 1, 1, 3, CardAbility.WeakenTarget, 1));
            Assert.IsFalse(engine.RequiresPlayTarget(tester));
            Assert.IsTrue(engine.PlayCard(tester, 4).Success);

            BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Сосед", 50, 1, 9), 0);
            CardInstance middle = BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Враг", 50, 3, 9), 1);
            BattleTestKit.PutOnBoard(engine, BattleSide.Boss, kit.Card("Сосед", 50, 1, 9), 2);
            CardInstance rustam = BattleTestKit.GiveToHand(engine, BattleSide.Player, kit.Card("Рустам", 1, 1, 3, CardAbility.PushOpposite, 1));
            Assert.IsTrue(engine.PlayCard(rustam, 1).Success);
            Assert.AreEqual(1, middle.Lane);
            Assert.AreEqual(1, middle.Weakness);
        }

        [Test]
        public void Legacy_RoundAbilities_RegenerationAndDiscount_WorkAsBefore()
        {
            BattleEngine engine = kit.QuietBattle(kit.Card("Боец", 3, 1, 1));
            CardInstance ilya = BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Илья", 6, 0, 7, CardAbility.Regeneration, 2), 0);
            BattleTestKit.PutOnBoard(engine, BattleSide.Player, kit.Card("Инженер", 4, 0, 3, CardAbility.CostDiscount, 2), 4);
            ilya.Health = 2;

            engine.EndPlayerTurn();

            Assert.AreEqual(4, ilya.Health, "Регенерация в конце раунда");
            Assert.AreEqual(2, engine.Player.CostDiscount, "Скидка с начала раунда");
            CardInstance next = engine.Player.Hand[0];
            Assert.AreEqual(1, engine.GetPlayCost(next), "3 - 2");
            engine.Player.Energy = 10;
            Assert.IsTrue(engine.PlayCard(next, 1).Success);
            Assert.AreEqual(0, engine.Player.CostDiscount, "Скидка — только на первую карту");
        }

        [Test]
        public void Legacy_Texts_AreUnchanged_AndExtraAbilitiesAreAppended()
        {
            CardDefinition legacy = kit.Card("Стажёр", 1, 1, 2, CardAbility.EnergyGenerator, 1);
            Assert.AreEqual(CardAbilityText.Describe(CardAbility.EnergyGenerator, 1), legacy.AbilityText);
            Assert.AreEqual(1, legacy.Abilities.Count);

            CardDefinition armored = kit.Card("Ратибор", 2, 1, 4, CardAbility.Armor, 1);
            Assert.IsEmpty(armored.Abilities, "Постоянная броня — не событие, считается в расчёте урона");
            Assert.IsTrue(armored.HasAbilities);

            CardDefinition phoenix = kit.CardWith("Феникс", 2, 2, 3, CopyOnDeath());
            Assert.IsTrue(phoenix.HasAbilities);
            StringAssert.Contains("Гибель", phoenix.AbilityText);
            StringAssert.Contains("копия этой карты в руку", phoenix.AbilityText);
            Assert.AreEqual("Копия при гибели", phoenix.ShortAbilityText);
        }
    }
}
