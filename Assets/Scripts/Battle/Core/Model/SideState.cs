using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>Хранит здоровье стороны, карты в резерве и карты на её линиях.</summary>
    public sealed class SideState
    {
        private readonly CardInstance[] lanes;
        private readonly List<CardInstance> reserve = new List<CardInstance>();

        /// <summary>Создаёт сторону боя со свободными линиями.</summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="health">Стартовое здоровье героя.</param>
        /// <param name="laneCount">Число линий поля.</param>
        internal SideState(BattleSide side, int health, int laneCount)
        {
            Side = side;
            MaxHealth = Health = health;
            lanes = new CardInstance[laneCount];
            Reserve = reserve.AsReadOnly();
        }

        /// <summary>Сторона боя.</summary>
        public BattleSide Side { get; }

        /// <summary>Текущее здоровье героя.</summary>
        public int Health { get; internal set; }

        /// <summary>Начальное здоровье героя.</summary>
        public int MaxHealth { get; }

        /// <summary>Количество розыгрышей в текущем раунде.</summary>
        public int PlaysThisRound { get; internal set; }

        /// <summary>Карты, ещё доступные для размещения.</summary>
        public IReadOnlyList<CardInstance> Reserve { get; }

        /// <summary>Карты на занятых линиях слева направо.</summary>
        public IEnumerable<CardInstance> BoardCards
        {
            get
            {
                foreach (CardInstance card in lanes)
                {
                    if (card != null)
                    {
                        yield return card;
                    }
                }
            }
        }

        /// <summary>Возвращает карту линии или null для пустой или недопустимой линии.</summary>
        /// <param name="lane">Индекс линии с нуля.</param>
        public CardInstance GetLane(int lane)
        {
            return lane >= 0 && lane < lanes.Length ? lanes[lane] : null;
        }

        /// <summary>Добавляет экземпляр в начальный резерв стороны.</summary>
        /// <param name="card">Созданная для стороны карта.</param>
        internal void AddToReserve(CardInstance card) => reserve.Add(card);

        /// <summary>Проверяет, доступен ли экземпляр для розыгрыша.</summary>
        /// <param name="card">Выбранная карта.</param>
        internal bool HasInReserve(CardInstance card) => reserve.Contains(card);

        /// <summary>Занимает уже проверенную линию и удаляет экземпляр из резерва.</summary>
        /// <param name="card">Выбранная карта.</param>
        /// <param name="lane">Индекс свободной линии.</param>
        /// <param name="round">Номер раунда размещения.</param>
        internal void Place(CardInstance card, int lane, int round)
        {
            reserve.Remove(card);
            lanes[lane] = card;
            card.Lane = lane;
            card.PlacedRound = round;
        }

        /// <summary>Освобождает линию погибшей карты.</summary>
        /// <param name="card">Погибшая карта этой стороны.</param>
        internal void RemoveFromBoard(CardInstance card)
        {
            lanes[card.Lane] = null;
            card.Lane = -1;
        }
    }
}
