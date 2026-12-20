using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Состояние фаз босса в текущем бою: какая фаза идёт и сколько здоровья у каждого сегмента.
    /// Здоровье текущей фазы — это здоровье героя-босса (<see cref="SideState.Health"/>, максимум — <see cref="SideState.MaxHealth"/>),
    /// поэтому урон, лечение и шкалы работают как раньше; пройденные фазы пусты, будущие — полные.
    /// Фазы меняются только по одной и только вперёд — переходом в <see cref="BattleEngine"/>; потерянное здоровье не возвращается.
    /// </summary>
    public sealed class BossPhaseTracker
    {
        private readonly List<BossPhaseDefinition> phases;
        private readonly SideState boss;

        /// <summary>Подготавливает фазы и связывает их со здоровьем стороны босса.</summary>
        /// <param name="definitions">Определения, используемые для подготовки игровых объектов.</param>
        /// <param name="bossSide">Состояние стороны босса.</param>
        internal BossPhaseTracker(IReadOnlyList<BossPhaseDefinition> definitions, SideState bossSide)
        {
            phases = new List<BossPhaseDefinition>(definitions);
            boss = bossSide;
        }

        /// <summary>Все фазы по порядку.</summary>
        public IReadOnlyList<BossPhaseDefinition> Phases => phases;

        /// <summary>Число фаз.</summary>
        public int Count => phases.Count;

        /// <summary>Номер текущей фазы (с 0).</summary>
        public int CurrentIndex { get; private set; }

        /// <summary>Текущая фаза.</summary>
        public BossPhaseDefinition Current => phases[CurrentIndex];

        /// <summary>Идёт ли последняя фаза: только её исчерпание означает победу.</summary>
        public bool IsFinalPhase => CurrentIndex >= phases.Count - 1;

        /// <summary>Сколько всего здоровья осталось у босса: текущая фаза и все следующие.</summary>
        public int RemainingHealth
        {
            get
            {
                int total = 0;
                for (int i = CurrentIndex; i < phases.Count; i++)
                {
                    total += GetHealth(i);
                }

                return total;
            }
        }

        /// <summary>
        /// Здоровье сегмента фазы: пройденная — 0, текущая — здоровье босса, будущая — полное.
        /// </summary>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        public int GetHealth(int index)
        {
            if (index < CurrentIndex)
            {
                return 0;
            }

            return index == CurrentIndex ? boss.Health : phases[index].MaxHealth;
        }

        /// <summary>
        /// Переходит к следующей фазе: её сегмент становится здоровьем босса. В последней фазе ничего не делает.
        /// </summary>
        /// <returns>Новая фаза или null, если текущая — последняя.</returns>
        internal BossPhaseDefinition Advance()
        {
            if (IsFinalPhase)
            {
                return null;
            }

            CurrentIndex++;
            boss.MaxHealth = Current.MaxHealth;
            boss.Health = Current.MaxHealth;
            return Current;
        }
    }
}
