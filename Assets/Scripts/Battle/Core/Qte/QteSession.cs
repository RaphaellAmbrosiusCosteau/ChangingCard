namespace ChangingCard.Battle
{
    /// <summary>
    /// Состояние QTE.
    /// </summary>
    public enum QteState
    {
        /// <summary>Ждёт нажатия.</summary>
        Active = 0,

        /// <summary>Нажата нужная клавиша вовремя.</summary>
        Succeeded = 1,

        /// <summary>Время вышло или нажата неверная клавиша.</summary>
        Failed = 2,

        /// <summary>Отменено без последствий (бой окончен, фаза босса сменилась).</summary>
        Cancelled = 3
    }

    /// <summary>
    /// Один запуск QTE в бою: задание, выбранная клавиша, оставшееся время, пауза и итог. Итог фиксируется ровно один раз:
    /// после успеха, провала или отмены сессия больше не меняется. Создаёт и завершает сессию <see cref="BattleEngine"/>
    /// (<see cref="BattleEngine.ActiveQte"/>), который и применяет последствия; интерфейс только показывает её и передаёт
    /// нажатия и прошедшее время.
    /// </summary>
    public sealed class QteSession
    {
        /// <summary>Создаёт испытание для текущей фазы и раунда.</summary>
        /// <param name="challenge">Настройки особого испытания босса.</param>
        /// <param name="key">Клавиша или ключ идентификации записи.</param>
        /// <param name="source">Источник эффекта или исходный объект.</param>
        /// <param name="phaseIndex">Индекс фазы босса.</param>
        /// <param name="round">Номер раунда боя.</param>
        internal QteSession(QteChallenge challenge, QteKey key, BossPhaseRule source, int phaseIndex, int round)
        {
            Challenge = challenge;
            Key = key;
            Source = source;
            PhaseIndex = phaseIndex;
            Round = round;
            TimeLimit = challenge.ReactionSeconds;
            TimeLeft = TimeLimit;
        }

        /// <summary>Задание.</summary>
        public QteChallenge Challenge { get; }

        /// <summary>Нужная клавиша.</summary>
        public QteKey Key { get; }

        /// <summary>Правило фазы, запустившее задание.</summary>
        public BossPhaseRule Source { get; }

        /// <summary>Фаза босса, в которой задание началось (с 0).</summary>
        public int PhaseIndex { get; }

        /// <summary>Раунд запуска.</summary>
        public int Round { get; }

        /// <summary>Время на реакцию, секунды.</summary>
        public float TimeLimit { get; }

        /// <summary>Оставшееся время, секунды.</summary>
        public float TimeLeft { get; private set; }

        /// <summary>Доля оставшегося времени (1 — только началось, 0 — вышло).</summary>
        public float TimeFraction => TimeLimit > 0f ? TimeLeft / TimeLimit : 0f;

        /// <summary>Стоит ли таймер на паузе.</summary>
        public bool IsPaused { get; internal set; }

        /// <summary>Итог.</summary>
        public QteState State { get; private set; }

        /// <summary>Ждёт ли задание нажатия.</summary>
        public bool IsActive => State == QteState.Active;

        /// <summary>
        /// Отсчитывает время, если задание активно и не на паузе.
        /// </summary>
        /// <returns>True, если время только что вышло.</returns>
        /// <param name="seconds">Длительность в секундах.</param>
        internal bool Tick(float seconds)
        {
            if (!IsActive || IsPaused || seconds <= 0f)
            {
                return false;
            }

            TimeLeft = TimeLeft > seconds ? TimeLeft - seconds : 0f;
            return TimeLeft <= 0f;
        }

        /// <summary>
        /// Фиксирует итог. Повторный вызов ничего не меняет.
        /// </summary>
        /// <returns>True, если итог зафиксирован этим вызовом.</returns>
        /// <param name="result">Накапливаемый или возвращаемый результат операции.</param>
        internal bool Finish(QteState result)
        {
            if (!IsActive || result == QteState.Active)
            {
                return false;
            }

            State = result;
            return true;
        }
    }
}
