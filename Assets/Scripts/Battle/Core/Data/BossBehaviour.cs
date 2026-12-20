using System;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Поведение босса в одной фазе (<see cref="BossPhaseDefinition.Behaviour"/>): ограничения розыгрыша, которые
    /// проверяет <see cref="BattleEngine"/>, и веса, по которым <see cref="BossAI"/> оценивает ходы. Только данные:
    /// разные боссы и фазы различаются значениями, а не проверками в коде. Значения по умолчанию — поведение
    /// для данных, где оно не настроено.
    /// </summary>
    [Serializable]
    public sealed class BossBehaviour
    {
        [Header("Limits")]
        [Tooltip("Сколько карт босс может разыграть за раунд. 0 — общий лимит правил боя. Больше общего лимита не бывает.")]
        [SerializeField, Min(0)] private int maxPlaysPerRound;

        [Tooltip("Сколько карт босс может держать на поле одновременно. 0 — сколько есть линий.")]
        [SerializeField, Min(0)] private int maxCardsOnBoard;

        [Header("Decisions")]
        [Tooltip("Минимальная оценка розыгрыша: менее выгодные ходы босс пропускает (не обязан тратить энергию).")]
        [SerializeField] private float minPlayValue = 1f;

        [Tooltip("Вес урона по герою игрока: чем больше, тем охотнее босс занимает пустые линии напротив.")]
        [SerializeField, Min(0f)] private float aggression = 1f;

        [Tooltip("Вес защиты своего здоровья: чем больше, тем охотнее босс закрывает атакующие карты игрока.")]
        [SerializeField, Min(0f)] private float caution = 1f;

        /// <summary>
        /// Поведение по умолчанию (для сериализации и данных без настройки).
        /// </summary>
        public BossBehaviour()
        {
        }

        /// <summary>
        /// Создаёт поведение. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="playsPerRound">Максимальное число розыгрышей за раунд.</param>
        /// <param name="cardsOnBoard">Количество размещённых на поле карт.</param>
        /// <param name="minValue">Минимальное допустимое значение.</param>
        /// <param name="newAggression">Новый вес агрессивных решений босса.</param>
        /// <param name="newCaution">Новый вес осторожных решений босса.</param>
        public BossBehaviour(int playsPerRound, int cardsOnBoard, float minValue = 1f, float newAggression = 1f, float newCaution = 1f)
        {
            maxPlaysPerRound = Mathf.Max(0, playsPerRound);
            maxCardsOnBoard = Mathf.Max(0, cardsOnBoard);
            minPlayValue = minValue;
            aggression = Mathf.Max(0f, newAggression);
            caution = Mathf.Max(0f, newCaution);
        }

        /// <summary>Лимит розыгрышей за раунд (0 — общий лимит правил).</summary>
        public int MaxPlaysPerRound => maxPlaysPerRound;

        /// <summary>Лимит карт на поле (0 — все линии).</summary>
        public int MaxCardsOnBoard => maxCardsOnBoard;

        /// <summary>Минимальная оценка розыгрыша.</summary>
        public float MinPlayValue => minPlayValue;

        /// <summary>Вес урона по герою игрока.</summary>
        public float Aggression => aggression;

        /// <summary>Вес защиты здоровья босса.</summary>
        public float Caution => caution;
    }
}
