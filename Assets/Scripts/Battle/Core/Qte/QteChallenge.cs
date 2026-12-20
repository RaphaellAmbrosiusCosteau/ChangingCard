using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Задание QTE «нажми клавишу вовремя»: предупреждение, подсказка, клавиша (одна из списка — выбирается случайно
    /// при каждом запуске), время реакции, наказание за неверную клавишу и последствия успеха и провала.
    /// Только данные; запускает задание правило фазы (<see cref="QteAttackRule"/>), ведёт — <see cref="QteSession"/>.
    /// </summary>
    [Serializable]
    public sealed class QteChallenge
    {
        [Tooltip("Предупреждение о специальной атаке (крупный заголовок).")]
        [SerializeField] private string title = "Специальная атака!";

        [Tooltip("Подсказка под клавишей.")]
        [SerializeField] private string prompt = "Нажмите клавишу, чтобы увернуться";

        [Tooltip("Клавиши: при каждом запуске выбирается одна из них. Пусто — пробел.")]
        [SerializeField] private List<QteKey> keys = new List<QteKey> { QteKey.Space };

        [Tooltip("Время на реакцию, секунды (игровое время: на паузе не идёт).")]
        [SerializeField, Min(0.2f)] private float reactionSeconds = 2f;

        [Tooltip("Нажатие другой клавиши из букв и пробела — провал. Иначе неверные клавиши не считаются.")]
        [SerializeField] private bool wrongKeyFails;

        [Tooltip("Последствия успеха.")]
        [SerializeField] private List<QteOutcome> onSuccess = new List<QteOutcome>();

        [Tooltip("Последствия провала (не успел или нажал не то).")]
        [SerializeField] private List<QteOutcome> onFailure = new List<QteOutcome>();

        [Tooltip("Текст результата при успехе.")]
        [SerializeField] private string successText = "Увернулись!";

        [Tooltip("Текст результата при провале.")]
        [SerializeField] private string failureText = "Попадание!";

        /// <summary>
        /// Задание по умолчанию (для сериализации).
        /// </summary>
        public QteChallenge()
        {
        }

        /// <summary>
        /// Создаёт задание. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newTitle">Заголовок элемента.</param>
        /// <param name="newPrompt">Текст инструкции для выбора.</param>
        /// <param name="newKeys">Клавиши для нового особого испытания.</param>
        /// <param name="seconds">Длительность в секундах.</param>
        /// <param name="wrongFails">Определяет, считается ли неверная клавиша немедленным провалом.</param>
        /// <param name="success">Признак или правило успешного результата.</param>
        /// <param name="failure">Правило или сообщение для неуспешного исхода.</param>
        /// <param name="newSuccessText">Новый текст при успешном исходе испытания.</param>
        /// <param name="newFailureText">Новый текст при неудачном исходе испытания.</param>
        public QteChallenge(string newTitle, string newPrompt, IEnumerable<QteKey> newKeys, float seconds, bool wrongFails,
                            IEnumerable<QteOutcome> success, IEnumerable<QteOutcome> failure, string newSuccessText, string newFailureText)
        {
            title = newTitle;
            prompt = newPrompt;
            keys = new List<QteKey>(newKeys ?? new QteKey[0]);
            reactionSeconds = Mathf.Max(0.2f, seconds);
            wrongKeyFails = wrongFails;
            onSuccess = new List<QteOutcome>(success ?? new QteOutcome[0]);
            onFailure = new List<QteOutcome>(failure ?? new QteOutcome[0]);
            successText = newSuccessText;
            failureText = newFailureText;
        }

        /// <summary>Предупреждение.</summary>
        public string Title => title ?? string.Empty;

        /// <summary>Подсказка.</summary>
        public string Prompt => prompt ?? string.Empty;

        /// <summary>Клавиши, из которых выбирается клавиша запуска (не пусто).</summary>
        public IReadOnlyList<QteKey> Keys => keys != null && keys.Count > 0 ? keys : (IReadOnlyList<QteKey>)new[] { QteKey.Space };

        /// <summary>Время реакции, секунды.</summary>
        public float ReactionSeconds => Mathf.Max(0.2f, reactionSeconds);

        /// <summary>Провал за неверную клавишу.</summary>
        public bool WrongKeyFails => wrongKeyFails;

        /// <summary>Последствия успеха.</summary>
        public IReadOnlyList<QteOutcome> OnSuccess => onSuccess ?? (IReadOnlyList<QteOutcome>)Array.Empty<QteOutcome>();

        /// <summary>Последствия провала.</summary>
        public IReadOnlyList<QteOutcome> OnFailure => onFailure ?? (IReadOnlyList<QteOutcome>)Array.Empty<QteOutcome>();

        /// <summary>Текст успеха.</summary>
        public string SuccessText => successText ?? string.Empty;

        /// <summary>Текст провала.</summary>
        public string FailureText => failureText ?? string.Empty;
    }
}
