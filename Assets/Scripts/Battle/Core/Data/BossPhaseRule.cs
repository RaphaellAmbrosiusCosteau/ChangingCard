using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Особое правило (механика) фазы босса: особые атаки с QTE (<see cref="QteAttackRule"/>), а в следующих этапах —
    /// способности босса в фазе, изменение правил карточного боя, особые события. Правило — отдельный ассет,
    /// который подключается к фазе в данных босса (<see cref="BossPhaseDefinition.Rules"/>); движок вызывает его
    /// в начале и в конце фазы, в начале каждого раунда (до хода игрока — единственный момент, когда правило может
    /// начать QTE через <see cref="BattleEngine.StartQte"/>) и после итога начатого им QTE. Поэтому новая механика
    /// добавляется новым классом-наследником, без правок движка и без привязки к конкретному боссу.
    /// Ассет правила общий для всех боёв: состояние боя (например, счётчик атак <see cref="BattleEngine.SpecialEvents"/>)
    /// хранит бой, а не правило.
    /// </summary>
    public abstract class BossPhaseRule : ScriptableObject
    {
        /// <summary>Описание правила для игрока (пусто — правило не описывается).</summary>
        public virtual string Description => string.Empty;

        /// <summary>
        /// Фаза началась: первая — при старте боя, следующие — сразу после перехода.
        /// </summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public virtual void OnPhaseStarted(BossPhaseContext context)
        {
        }

        /// <summary>
        /// Фаза завершена: её здоровье исчерпано, следующая фаза ещё не началась.
        /// </summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public virtual void OnPhaseEnded(BossPhaseContext context)
        {
        }

        /// <summary>
        /// Начался раунд этой фазы: энергия восстановлена, карты взяты, ход игрока ещё не начался.
        /// Не вызывается, если бой уже окончен.
        /// </summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        public virtual void OnRoundStarted(BossPhaseContext context)
        {
        }

        /// <summary>
        /// Начатое этим правилом QTE завершилось успехом или провалом (после последствий из задания, до проверки
        /// конца боя). При отмене не вызывается.
        /// </summary>
        /// <param name="context">Контекст срабатывания способности.</param>
        /// <param name="session">Состояние активного испытания.</param>
        public virtual void OnQteFinished(BossPhaseContext context, QteSession session)
        {
        }
    }

    /// <summary>
    /// Что известно правилу фазы при вызове: бой, номер фазы и её данные.
    /// </summary>
    public readonly struct BossPhaseContext
    {
        /// <summary>
        /// Создаёт контекст.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="phaseIndex">Индекс фазы босса.</param>
        /// <param name="phase">Данные текущей фазы боя.</param>
        public BossPhaseContext(BattleEngine engine, int phaseIndex, BossPhaseDefinition phase)
        {
            Engine = engine;
            PhaseIndex = phaseIndex;
            Phase = phase;
        }

        /// <summary>Бой.</summary>
        public BattleEngine Engine { get; }

        /// <summary>Номер фазы (с 0).</summary>
        public int PhaseIndex { get; }

        /// <summary>Данные фазы.</summary>
        public BossPhaseDefinition Phase { get; }
    }
}
