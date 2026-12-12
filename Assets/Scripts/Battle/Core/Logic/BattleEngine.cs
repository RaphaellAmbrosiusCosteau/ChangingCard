using System;
using System.Collections.Generic;
using System.Linq;

namespace ChangingCard.Battle
{
    /// <summary>Проверяет розыгрыш карт, проводит раунды и публикует события боя.</summary>
    public sealed class BattleEngine
    {
        private readonly List<BattleEvent> pendingEvents = new List<BattleEvent>();

        /// <summary>Создаёт бой с резервом игрока и начальной расстановкой противника.</summary>
        /// <param name="rules">Настройки игрока и поля.</param>
        /// <param name="bossHealth">Стартовое здоровье противника.</param>
        /// <param name="playerCards">Карты для начального резерва игрока.</param>
        /// <param name="startingOpponents">По одному определению на линию, null для пустой линии.</param>
        public BattleEngine(BattleRules rules, int bossHealth, IReadOnlyList<CardDefinition> playerCards,
                            IReadOnlyList<CardDefinition> startingOpponents)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            if (bossHealth < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(bossHealth));
            }

            if (playerCards == null || playerCards.Any(card => card == null))
            {
                throw new ArgumentException("У карт игрока должны быть определения.", nameof(playerCards));
            }

            if (startingOpponents == null || startingOpponents.Count != Rules.LaneCount)
            {
                throw new ArgumentException("Расстановка должна содержать одну запись на каждую линию.", nameof(startingOpponents));
            }

            Player = new SideState(BattleSide.Player, Rules.PlayerHealth, Rules.LaneCount);
            Boss = new SideState(BattleSide.Boss, bossHealth, Rules.LaneCount);
            int nextId = 1;
            foreach (CardDefinition definition in playerCards)
            {
                Player.AddToReserve(new CardInstance(nextId++, definition, BattleSide.Player));
            }

            for (int lane = 0; lane < Rules.LaneCount; lane++)
            {
                CardDefinition definition = startingOpponents[lane];
                if (definition != null)
                {
                    Boss.Place(new CardInstance(nextId++, definition, BattleSide.Boss), lane, 0);
                }
            }
        }

        /// <summary>Правила текущей партии.</summary>
        public BattleRules Rules { get; }

        /// <summary>Состояние игрока.</summary>
        public SideState Player { get; }

        /// <summary>Состояние противника.</summary>
        public SideState Boss { get; }

        /// <summary>Номер текущего раунда.</summary>
        public int Round { get; private set; }

        /// <summary>Текущая фаза.</summary>
        public BattlePhase Phase { get; private set; }

        /// <summary>Итог боя.</summary>
        public BattleOutcome Outcome { get; private set; }

        /// <summary>Завершён ли бой.</summary>
        public bool IsFinished => Phase == BattlePhase.Finished;

        /// <summary>Начинает первый раунд один раз.</summary>
        public void StartBattle()
        {
            if (Phase == BattlePhase.NotStarted)
            {
                BeginRound();
            }
        }

        /// <summary>Проверяет, что карту можно разыграть в данную линию игрока.</summary>
        /// <param name="card">Карта из резерва игрока.</param>
        /// <param name="lane">Индекс линии с нуля.</param>
        public ActionResult CanPlayAt(CardInstance card, int lane)
        {
            if (Phase != BattlePhase.PlayerTurn)
            {
                return ActionResult.Fail(IsFinished ? "Бой окончен." : "Сейчас нельзя разыграть карту.");
            }

            if (card == null || !Player.HasInReserve(card))
            {
                return ActionResult.Fail("Выберите карту в резерве.");
            }

            if (lane < 0 || lane >= Rules.LaneCount)
            {
                return ActionResult.Fail("Выберите линию игрока.");
            }

            if (Player.GetLane(lane) != null)
            {
                return ActionResult.Fail("Эта линия уже занята.");
            }

            return Player.PlaysThisRound < Rules.MaxPlaysPerRound
                ? ActionResult.Ok
                : ActionResult.Fail("Лимит розыгрышей в этом раунде исчерпан.");
        }

        /// <summary>Разыгрывает карту и записывает событие размещения.</summary>
        /// <param name="card">Карта из резерва игрока.</param>
        /// <param name="lane">Индекс линии с нуля.</param>
        public ActionResult PlayCard(CardInstance card, int lane)
        {
            ActionResult check = CanPlayAt(card, lane);
            if (!check.Success)
            {
                return check;
            }

            Player.Place(card, lane, Round);
            Player.PlaysThisRound++;
            pendingEvents.Add(new BattleEvent(BattleEventType.CardPlayed, BattleSide.Player, card, lane: lane));
            return ActionResult.Ok;
        }

        /// <summary>Завершает ход игрока, применяет боевые удары и открывает следующий раунд.</summary>
        public ActionResult EndPlayerTurn()
        {
            if (Phase != BattlePhase.PlayerTurn)
            {
                return ActionResult.Fail(IsFinished ? "Бой окончен." : "Сейчас нельзя завершить ход.");
            }

            SetPhase(BattlePhase.Combat);
            CombatResolver.Resolve(this);
            if (!CheckBattleEnd())
            {
                BeginRound();
            }

            return ActionResult.Ok;
        }

        /// <summary>Проверяет готовность карты атаковать в этом раунде.</summary>
        /// <param name="card">Карта на поле.</param>
        internal bool CanAttackThisRound(CardInstance card)
        {
            return card.IsOnBoard && card.PlacedRound < Round && card.BaseAttack > 0;
        }

        /// <summary>Забирает события в порядке возникновения.</summary>
        public List<BattleEvent> DrainEvents()
        {
            var result = new List<BattleEvent>(pendingEvents);
            pendingEvents.Clear();
            return result;
        }

        /// <summary>Регистрирует рассчитанный удар до применения урона.</summary>
        /// <param name="attacker">Атакующая карта.</param>
        /// <param name="target">Карта напротив или null для удара по герою.</param>
        /// <param name="damage">Сила удара.</param>
        internal void EmitAttack(CardInstance attacker, CardInstance target, int damage)
        {
            pendingEvents.Add(new BattleEvent(BattleEventType.Attack, attacker.Owner, attacker, target, attacker.Lane, damage));
        }

        /// <summary>Уменьшает здоровье карты напротив или героя свободной линии.</summary>
        /// <param name="attacker">Атакующая карта.</param>
        /// <param name="target">Карта напротив или null для удара по герою.</param>
        /// <param name="damage">Сила удара.</param>
        internal void ResolveHit(CardInstance attacker, CardInstance target, int damage)
        {
            if (target != null)
            {
                target.Health = Math.Max(0, target.Health - damage);
                pendingEvents.Add(new BattleEvent(BattleEventType.CardDamaged, target.Owner, target, attacker,
                                                  target.Lane, damage, target.Health));
                return;
            }

            SideState defender = attacker.Owner == BattleSide.Player ? Boss : Player;
            defender.Health = Math.Max(0, defender.Health - damage);
            pendingEvents.Add(new BattleEvent(BattleEventType.HeroDamaged, defender.Side, attacker,
                                              lane: attacker.Lane, amount: damage, valueAfter: defender.Health));
        }

        /// <summary>Освобождает линии всех погибших карт после применения группы ударов.</summary>
        internal void RemoveDeadCards()
        {
            RemoveDeadCards(Player);
            RemoveDeadCards(Boss);
        }

        /// <summary>Освобождает линии погибших карт указанной стороны.</summary>
        /// <param name="side">Проверяемая сторона.</param>
        private void RemoveDeadCards(SideState side)
        {
            for (int lane = 0; lane < Rules.LaneCount; lane++)
            {
                CardInstance card = side.GetLane(lane);
                if (card != null && card.Health == 0)
                {
                    side.RemoveFromBoard(card);
                    pendingEvents.Add(new BattleEvent(BattleEventType.CardDestroyed, side.Side, card, lane: lane));
                }
            }
        }

        /// <summary>Открывает новый раунд и восстанавливает лимит розыгрышей.</summary>
        private void BeginRound()
        {
            Round++;
            Player.PlaysThisRound = 0;
            SetPhase(BattlePhase.PlayerTurn);
            pendingEvents.Add(new BattleEvent(BattleEventType.RoundStarted, BattleSide.Player, amount: Round));
        }

        /// <summary>Меняет фазу и сообщает о ней наблюдателям.</summary>
        /// <param name="phase">Новая фаза боя.</param>
        private void SetPhase(BattlePhase phase)
        {
            Phase = phase;
            pendingEvents.Add(new BattleEvent(BattleEventType.PhaseChanged, BattleSide.Player, amount: (int)phase));
        }

        /// <summary>Фиксирует исход при гибели героя или когда обе стороны больше не могут атаковать.</summary>
        private bool CheckBattleEnd()
        {
            if (Player.Health == 0)
            {
                Outcome = BattleOutcome.Defeat;
            }
            else if (Boss.Health == 0)
            {
                Outcome = BattleOutcome.Victory;
            }
            else if (!Player.Reserve.Any(card => card.BaseAttack > 0)
                     && !Player.BoardCards.Any(card => card.BaseAttack > 0)
                     && !Boss.BoardCards.Any(card => card.BaseAttack > 0))
            {
                Outcome = Player.Health > Boss.Health ? BattleOutcome.Victory : BattleOutcome.Defeat;
            }
            else
            {
                return false;
            }

            SetPhase(BattlePhase.Finished);
            pendingEvents.Add(new BattleEvent(BattleEventType.BattleEnded, BattleSide.Player, amount: (int)Outcome));
            return true;
        }
    }
}
