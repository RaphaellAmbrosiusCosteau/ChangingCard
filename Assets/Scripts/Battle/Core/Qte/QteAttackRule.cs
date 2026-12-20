using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Механика фазы «особая атака с QTE»: по расписанию (<see cref="SpecialEventSchedule"/>) в начале раунда, до хода
    /// игрока, босс начинает атаку, и игрок должен вовремя нажать клавишу задания (<see cref="QteChallenge"/>).
    /// Это обычное правило фазы: разные фазы получают свои ассеты с разными заданиями и расписаниями,
    /// а новая механика — новый наследник <see cref="BossPhaseRule"/>, без правок движка. О конкретном боссе ничего не знает.
    /// </summary>
    [CreateAssetMenu(fileName = "QteAttackRule", menuName = "ChangingCard/Battle/Boss Phase Rules/QTE Attack")]
    public sealed class QteAttackRule : BossPhaseRule
    {
        [Tooltip("Название атаки для описаний (например, «Выстрел»).")]
        [SerializeField] private string attackName = "Особая атака";

        [Tooltip("Когда атака происходит.")]
        [SerializeField] private SpecialEventSchedule schedule = new SpecialEventSchedule();

        [Tooltip("Что должен сделать игрок и что будет при успехе и провале.")]
        [SerializeField] private QteChallenge challenge = new QteChallenge();

        /// <summary>Название атаки.</summary>
        public string AttackName => attackName ?? string.Empty;

        /// <summary>Расписание.</summary>
        public SpecialEventSchedule Schedule => schedule ??= new SpecialEventSchedule();

        /// <summary>Задание.</summary>
        public QteChallenge Challenge => challenge ??= new QteChallenge();

        /// <inheritdoc/>
        public override string Description
        {
            get
            {
                var text = new StringBuilder();
                text.Append($"{AttackName}: {Schedule.Describe()}. ");
                text.Append($"{QteKeysText()} за {Challenge.ReactionSeconds:0.#} с");
                if (Challenge.WrongKeyFails)
                {
                    text.Append(", неверная клавиша — провал");
                }

                string failure = OutcomesText(Challenge.OnFailure);
                if (failure.Length > 0)
                {
                    text.Append($". Провал: {failure}");
                }

                string success = OutcomesText(Challenge.OnSuccess);
                if (success.Length > 0)
                {
                    text.Append($". Успех: {success}");
                }

                return text.ToString();
            }
        }

        /// <inheritdoc/>
        public override void OnPhaseStarted(BossPhaseContext context)
        {
            if (context.PhaseIndex > 0 && Schedule.RestartOnPhaseStart)
            {
                context.Engine.SpecialEvents.Restart(context.Engine.Round, Schedule.DelayAfterPhaseStart);
            }
        }

        /// <inheritdoc/>
        public override void OnRoundStarted(BossPhaseContext context)
        {
            BattleEngine engine = context.Engine;
            if (!engine.SpecialEvents.IsDue(engine.Round, Schedule))
            {
                return;
            }

            if (engine.StartQte(Challenge, this).Success)
            {
                engine.SpecialEvents.MarkStarted(engine.Round, engine.RollInterval(Schedule.IntervalMin, Schedule.IntervalMax));
            }
        }

        /// <summary>
        /// Задаёт механику. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newName">Имя определяемого объекта.</param>
        /// <param name="newSchedule">График запуска особых событий босса.</param>
        /// <param name="newChallenge">Настройки особого испытания босса.</param>
        public void Configure(string newName, SpecialEventSchedule newSchedule, QteChallenge newChallenge)
        {
            attackName = newName;
            schedule = newSchedule ?? new SpecialEventSchedule();
            challenge = newChallenge ?? new QteChallenge();
        }

        /// <summary>Собирает подсказку о допустимых клавишах испытания.</summary>
        private string QteKeysText()
        {
            var labels = new string[Challenge.Keys.Count];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = QteKeyText.Label(Challenge.Keys[i]);
            }

            return labels.Length == 1 ? $"нажать {labels[0]}" : $"нажать одну из клавиш {string.Join("/", labels)}";
        }

        /// <summary>Собирает описание возможных исходов испытания.</summary>
        /// <param name="outcomes">Возможные результаты испытания.</param>
        private static string OutcomesText(IReadOnlyList<QteOutcome> outcomes)
        {
            var parts = new List<string>();
            foreach (QteOutcome outcome in outcomes)
            {
                string part = outcome.Describe();
                if (part.Length > 0)
                {
                    parts.Add(part);
                }
            }

            return string.Join(" и ", parts);
        }
    }
}
