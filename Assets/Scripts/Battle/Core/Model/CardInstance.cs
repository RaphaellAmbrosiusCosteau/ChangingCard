using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Конкретная карта в бою (в колоде, в руке, на поле или в сбросе): текущее здоровье, модификаторы атаки,
    /// временный щит, уклонение, линия, раунд выставления и счётчики способностей. Карты колоды создаются один раз
    /// в начале боя и переходят между зонами своей стороны (<see cref="SideState"/>), оставаясь теми же картами боя.
    /// Копия карты — отдельная карта боя с тем же определением и номером поколения <see cref="Generation"/>.
    /// Изменяется только через <see cref="BattleEngine"/>.
    /// </summary>
    public sealed class CardInstance
    {
        private readonly List<AbilityState> abilities = new List<AbilityState>();

        /// <summary>Создаёт отдельный экземпляр карты с владельцем и уникальным номером боя.</summary>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="definition">Исходное определение создаваемого объекта.</param>
        /// <param name="owner">Сторона, которой принадлежит объект.</param>
        /// <param name="generation">Поколение копии карты.</param>
        internal CardInstance(int id, CardDefinition definition, BattleSide owner, int generation = 0)
        {
            Id = id;
            Definition = definition;
            Owner = owner;
            Generation = generation;
            MaxHealth = definition.Health;
            Health = definition.Health;
            Lane = -1;
            IReadOnlyList<CardAbilitySpec> specs = definition.Abilities;
            for (int i = 0; i < specs.Count; i++)
            {
                abilities.Add(new AbilityState(specs[i], i));
            }
        }

        /// <summary>Уникальный в пределах боя номер.</summary>
        public int Id { get; }

        /// <summary>Данные карты.</summary>
        public CardDefinition Definition { get; }

        /// <summary>Владелец карты.</summary>
        public BattleSide Owner { get; }

        /// <summary>Текущее здоровье.</summary>
        public int Health { get; internal set; }

        /// <summary>Максимальное здоровье.</summary>
        public int MaxHealth { get; internal set; }

        /// <summary>Постоянная прибавка к атаке (активные предметы).</summary>
        public int AttackBonus { get; internal set; }

        /// <summary>Ослабление атаки (отрицательный эффект, снимается очищением).</summary>
        public int Weakness { get; internal set; }

        /// <summary>Снижение урона от каждого удара до конца раунда.</summary>
        public int Shield { get; internal set; }

        /// <summary>Линия на поле или -1, если карта не на поле.</summary>
        public int Lane { get; internal set; }

        /// <summary>Раунд, в котором карта выставлена.</summary>
        public int PlacedRound { get; internal set; }

        /// <summary>Перемещалась ли карта своей способностью в этом раунде.</summary>
        public bool MovedThisRound { get; internal set; }

        /// <summary>От скольких следующих атак карта уклонится.</summary>
        public int EvadeCharges { get; internal set; }

        /// <summary>Поколение: 0 — карта из колоды, 1 — её копия, 2 — копия копии…</summary>
        public int Generation { get; }

        /// <summary>Создана ли карта способностью копирования.</summary>
        public bool IsCopy => Generation > 0;

        /// <summary>Способности карты со своими счётчиками.</summary>
        public IReadOnlyList<AbilityState> Abilities => abilities;

        /// <summary>Находится ли карта на поле.</summary>
        public bool IsOnBoard => Lane >= 0;

        /// <summary>Атака с учётом постоянных модификаторов (без позиционных бонусов).</summary>
        public int BaseAttack => Mathf.Max(0, Definition.Attack + AttackBonus - Weakness);

        /// <summary>Есть ли у карты отрицательные эффекты.</summary>
        public bool HasNegativeEffects => Weakness > 0;

        /// <summary>
        /// Проверяет тип способности карты.
        /// </summary>
        /// <param name="ability">Проверяемая способность.</param>
        /// <returns>True, если у карты такая способность.</returns>
        public bool Has(CardAbility ability)
        {
            return Definition.Ability == ability;
        }

        /// <summary>Сила способности карты.</summary>
        public int AbilityValue => Definition.AbilityValue;

        /// <summary>
        /// Номер первой активируемой способности с указанным эффектом (None — любой).
        /// </summary>
        /// <returns>Индекс в <see cref="Abilities"/> или -1.</returns>
        /// <param name="effect">Эффект и его правила.</param>
        public int FindActivated(AbilityEffectType effect = AbilityEffectType.None)
        {
            foreach (AbilityState ability in abilities)
            {
                if (ability.Spec.Trigger == AbilityTrigger.Activated && (effect == AbilityEffectType.None || ability.Spec.Effect == effect))
                {
                    return ability.Index;
                }
            }

            return -1;
        }

        /// <summary>
        /// Возвращает карту в состояние только что взятой: полное здоровье, без модификаторов, щита, уклонения и счётчиков.
        /// Так карта выходит из сброса — в руку (способностью) или в колоду (перемешивание сброса). Номер, владелец
        /// и поколение не меняются.
        /// </summary>
        internal void ResetForHand()
        {
            MaxHealth = Definition.Health;
            Health = Definition.Health;
            AttackBonus = 0;
            Weakness = 0;
            Shield = 0;
            EvadeCharges = 0;
            Lane = -1;
            PlacedRound = 0;
            MovedThisRound = false;
            foreach (AbilityState ability in abilities)
            {
                ability.Reset();
            }
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return IsCopy ? $"{Definition.DisplayName}#{Id} (копия {Generation})" : $"{Definition.DisplayName}#{Id}";
        }
    }
}
