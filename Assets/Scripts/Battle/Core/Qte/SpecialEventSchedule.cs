using System;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Когда босс проводит особую атаку: не раньше раунда <see cref="FirstRound"/>, затем через случайный интервал
    /// от <see cref="IntervalMin"/> до <see cref="IntervalMax"/> раундов. Счётчик ведёт бой (<see cref="BossEventClock"/>)
    /// и при смене фазы не сбрасывается, если фаза не просит начать отсчёт заново (<see cref="RestartOnPhaseStart"/>).
    /// </summary>
    [Serializable]
    public sealed class SpecialEventSchedule
    {
        [Tooltip("Первая атака — не раньше этого раунда (если отсчёт ещё не начат).")]
        [SerializeField, Min(1)] private int firstRound = 3;

        [Tooltip("Наименьший интервал между атаками, раунды.")]
        [SerializeField, Min(1)] private int intervalMin = 2;

        [Tooltip("Наибольший интервал между атаками, раунды (выбирается случайно в пределах).")]
        [SerializeField, Min(1)] private int intervalMax = 3;

        [Tooltip("С началом этой фазы отсчёт начинается заново. Иначе продолжается прежний отсчёт.")]
        [SerializeField] private bool restartOnPhaseStart;

        [Tooltip("Через сколько раундов после начала фазы атака, если отсчёт начинается заново.")]
        [SerializeField, Min(1)] private int delayAfterPhaseStart = 2;

        /// <summary>
        /// Расписание по умолчанию (для сериализации).
        /// </summary>
        public SpecialEventSchedule()
        {
        }

        /// <summary>
        /// Создаёт расписание. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="first">Первый объект сравнения или первый элемент последовательности.</param>
        /// <param name="minInterval">Минимальный интервал между событиями.</param>
        /// <param name="maxInterval">Максимальный интервал между событиями.</param>
        /// <param name="restart">Обработчик повторного запуска.</param>
        /// <param name="delay">Задержка до следующего этапа в секундах.</param>
        public SpecialEventSchedule(int first, int minInterval, int maxInterval, bool restart = false, int delay = 2)
        {
            firstRound = Mathf.Max(1, first);
            intervalMin = Mathf.Max(1, minInterval);
            intervalMax = Mathf.Max(intervalMin, maxInterval);
            restartOnPhaseStart = restart;
            delayAfterPhaseStart = Mathf.Max(1, delay);
        }

        /// <summary>Первый раунд атаки.</summary>
        public int FirstRound => Mathf.Max(1, firstRound);

        /// <summary>Наименьший интервал.</summary>
        public int IntervalMin => Mathf.Max(1, intervalMin);

        /// <summary>Наибольший интервал (не меньше наименьшего).</summary>
        public int IntervalMax => Mathf.Max(IntervalMin, intervalMax);

        /// <summary>Начинать ли отсчёт заново с началом фазы.</summary>
        public bool RestartOnPhaseStart => restartOnPhaseStart;

        /// <summary>Задержка после начала фазы при новом отсчёте.</summary>
        public int DelayAfterPhaseStart => Mathf.Max(1, delayAfterPhaseStart);

        /// <summary>
        /// Описание периодичности для подсказок.
        /// </summary>
        public string Describe()
        {
            string interval = IntervalMin == IntervalMax ? $"раз в {IntervalMin} р." : $"раз в {IntervalMin}–{IntervalMax} р.";
            return $"с раунда {FirstRound}, {interval}";
        }
    }

    /// <summary>
    /// Счётчик особых атак босса в одном бою: в каком раунде следующая, когда была последняя и сколько их было.
    /// Один на бой и общий для всех фаз, поэтому переход фазы его не сбрасывает; правила фаз только читают его
    /// и сдвигают по своему расписанию.
    /// </summary>
    public sealed class BossEventClock
    {
        /// <summary>Раунд следующей атаки (0 — отсчёт ещё не начат).</summary>
        public int NextRound { get; private set; }

        /// <summary>Раунд последней атаки (0 — атак не было).</summary>
        public int LastRound { get; private set; }

        /// <summary>Сколько атак уже началось.</summary>
        public int Count { get; private set; }

        /// <summary>
        /// Пора ли атаковать в этом раунде. Если отсчёт не начат, он начинается с первого раунда расписания.
        /// </summary>
        /// <param name="round">Номер раунда боя.</param>
        /// <param name="schedule">График запуска особых событий босса.</param>
        public bool IsDue(int round, SpecialEventSchedule schedule)
        {
            if (NextRound <= 0)
            {
                NextRound = schedule.FirstRound;
            }

            return round >= NextRound;
        }

        /// <summary>
        /// Атака началась: следующая — через интервал.
        /// </summary>
        /// <param name="round">Номер раунда боя.</param>
        /// <param name="interval">Интервал между событиями.</param>
        internal void MarkStarted(int round, int interval)
        {
            LastRound = round;
            NextRound = round + Mathf.Max(1, interval);
            Count++;
        }

        /// <summary>
        /// Начинает отсчёт заново (фаза так настроена): атака через указанное число раундов.
        /// </summary>
        /// <param name="round">Номер раунда боя.</param>
        /// <param name="delay">Задержка до следующего этапа в секундах.</param>
        internal void Restart(int round, int delay)
        {
            NextRound = round + Mathf.Max(1, delay);
        }
    }
}
