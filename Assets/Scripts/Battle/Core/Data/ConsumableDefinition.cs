using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Действие расходуемого предмета.
    /// </summary>
    public enum ConsumableType
    {
        /// <summary>+N энергии, не выше максимума (чак-чак).</summary>
        EnergySnack = 0,

        /// <summary>Лечит героя на N, не выше максимума.</summary>
        Heal = 1,

        /// <summary>Своя карта получает на N урона меньше от каждого удара до конца раунда.</summary>
        Protect = 2,

        /// <summary>N урона выбранной карте противника.</summary>
        SmallDamage = 3,

        /// <summary>Снимает ослабления со своей карты.</summary>
        Cleanse = 4
    }

    /// <summary>
    /// Расходуемый предмет, который может выпасть в предложении раунда.
    /// </summary>
    [CreateAssetMenu(fileName = "Consumable", menuName = "ChangingCard/Battle/Consumable")]
    public sealed class ConsumableDefinition : ScriptableObject
    {
        [Tooltip("Название в интерфейсе.")]
        [SerializeField] private string displayName;

        [Tooltip("Короткое описание действия.")]
        [SerializeField] private string description;

        [Tooltip("Тип действия.")]
        [SerializeField] private ConsumableType type;

        [Tooltip("Сила действия.")]
        [SerializeField, Min(0)] private int amount = 2;

        /// <summary>Название.</summary>
        public string DisplayName => displayName;

        /// <summary>Описание.</summary>
        public string Description => description;

        /// <summary>Тип действия.</summary>
        public ConsumableType Type => type;

        /// <summary>Сила действия.</summary>
        public int Amount => amount;

        /// <summary>Какая цель нужна предмету.</summary>
        public TargetKind TargetKind
        {
            get
            {
                switch (type)
                {
                    case ConsumableType.Protect:
                    case ConsumableType.Cleanse:
                        return TargetKind.OwnCard;
                    case ConsumableType.SmallDamage:
                        return TargetKind.EnemyCard;
                    default:
                        return TargetKind.None;
                }
            }
        }

        /// <summary>
        /// Задаёт параметры предмета. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newName">Имя определяемого объекта.</param>
        /// <param name="newDescription">Подробное описание.</param>
        /// <param name="newType">Тип создаваемого объекта или применяемого эффекта.</param>
        /// <param name="newAmount">Величина применяемого изменения.</param>
        public void Configure(string newName, string newDescription, ConsumableType newType, int newAmount)
        {
            displayName = newName;
            description = newDescription;
            type = newType;
            amount = Mathf.Max(0, newAmount);
        }
    }
}
