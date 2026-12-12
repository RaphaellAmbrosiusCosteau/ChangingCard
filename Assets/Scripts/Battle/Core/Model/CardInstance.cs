using System;

namespace ChangingCard.Battle
{
    /// <summary>Отдельный экземпляр карты на игровом столе.</summary>
    public sealed class CardInstance
    {
        /// <summary>Создаёт экземпляр с базовым здоровьем из определения.</summary>
        /// <param name="id">Номер экземпляра в пределах партии.</param>
        /// <param name="definition">Редактируемое определение карты.</param>
        /// <param name="owner">Сторона, которой принадлежит карта.</param>
        public CardInstance(int id, CardDefinition definition, BattleSide owner)
        {
            Id = id;
            Definition = definition != null ? definition : throw new ArgumentNullException(nameof(definition));
            Owner = owner;
            MaxHealth = definition.Health;
            Health = MaxHealth;
            Lane = -1;
        }

        /// <summary>Номер экземпляра.</summary>
        public int Id { get; }

        /// <summary>Исходные данные карты.</summary>
        public CardDefinition Definition { get; }

        /// <summary>Сторона, которой принадлежит карта.</summary>
        public BattleSide Owner { get; }

        /// <summary>Текущее здоровье экземпляра.</summary>
        public int Health { get; internal set; }

        /// <summary>Максимальное здоровье экземпляра.</summary>
        public int MaxHealth { get; }

        /// <summary>Индекс занятой линии или -1, если карта вне поля.</summary>
        public int Lane { get; internal set; }

        /// <summary>Номер раунда, в котором карта заняла линию.</summary>
        public int PlacedRound { get; internal set; }

        /// <summary>Находится ли карта на поле.</summary>
        public bool IsOnBoard => Lane >= 0;

        /// <summary>Базовая атака экземпляра.</summary>
        public int BaseAttack => Definition.Attack;
    }
}
