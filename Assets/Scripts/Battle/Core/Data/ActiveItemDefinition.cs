using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Действие активного предмета игрока.
    /// </summary>
    public enum ActiveItemType
    {
        /// <summary>Своя карта навсегда получает +N атаки.</summary>
        Whetstone = 0,

        /// <summary>Своя карта получает щит N до конца раунда и лечится на M.</summary>
        SaloonCover = 1
    }

    /// <summary>
    /// Активный предмет игрока с перезарядкой в раундах. Открытые предметы сохраняются между боями по <see cref="Id"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "ActiveItem", menuName = "ChangingCard/Battle/Active Item")]
    public sealed class ActiveItemDefinition : ScriptableObject
    {
        [Tooltip("Постоянный идентификатор для сохранения прогресса. Не менять после выпуска.")]
        [SerializeField] private string id;

        [Tooltip("Название в интерфейсе.")]
        [SerializeField] private string displayName;

        [Tooltip("Короткое описание действия.")]
        [SerializeField] private string description;

        [Tooltip("Тип действия.")]
        [SerializeField] private ActiveItemType type;

        [Tooltip("Основная сила действия.")]
        [SerializeField, Min(0)] private int amount = 1;

        [Tooltip("Дополнительная сила (например, лечение для SaloonCover).")]
        [SerializeField, Min(0)] private int secondaryAmount;

        [Tooltip("Сколько раундов предмет недоступен после применения.")]
        [SerializeField, Min(0)] private int cooldownRounds = 2;

        /// <summary>Идентификатор.</summary>
        public string Id => id;

        /// <summary>Название.</summary>
        public string DisplayName => displayName;

        /// <summary>Описание.</summary>
        public string Description => description;

        /// <summary>Тип действия.</summary>
        public ActiveItemType Type => type;

        /// <summary>Основная сила.</summary>
        public int Amount => amount;

        /// <summary>Дополнительная сила.</summary>
        public int SecondaryAmount => secondaryAmount;

        /// <summary>Перезарядка в раундах.</summary>
        public int CooldownRounds => cooldownRounds;

        /// <summary>Все активные предметы применяются к своей карте на поле.</summary>
        public TargetKind TargetKind => TargetKind.OwnCard;

        /// <summary>
        /// Задаёт параметры предмета. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newId">Идентификатор записи.</param>
        /// <param name="newName">Имя определяемого объекта.</param>
        /// <param name="newDescription">Подробное описание.</param>
        /// <param name="newType">Тип создаваемого объекта или применяемого эффекта.</param>
        /// <param name="newAmount">Величина применяемого изменения.</param>
        /// <param name="newSecondary">Дополнительный числовой параметр эффекта.</param>
        /// <param name="newCooldown">Число раундов до повторного применения.</param>
        public void Configure(string newId, string newName, string newDescription, ActiveItemType newType, int newAmount, int newSecondary, int newCooldown)
        {
            id = newId;
            displayName = newName;
            description = newDescription;
            type = newType;
            amount = Mathf.Max(0, newAmount);
            secondaryAmount = Mathf.Max(0, newSecondary);
            cooldownRounds = Mathf.Max(0, newCooldown);
        }
    }
}
