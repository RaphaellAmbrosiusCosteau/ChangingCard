using System;
using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Набор небольших значков боя: способности карт, расходники и активные предметы.
    /// Один и тот же значок используется на карте, на жетоне стола и в интерфейсе,
    /// поэтому игрок везде узнаёт эффект по одной картинке. Правил не знает.
    /// </summary>
    [CreateAssetMenu(menuName = "ChangingCard/Battle/Icon Set", fileName = "BattleIconSet")]
    public sealed class BattleIconSet : ScriptableObject
    {
        /// <summary>
        /// Значок способности.
        /// </summary>
        [Serializable]
        public struct AbilityIcon
        {
            /// <summary>Способность.</summary>
            public CardAbility Ability;

            /// <summary>Значок.</summary>
            public Sprite Sprite;
        }

        /// <summary>
        /// Значок расходника.
        /// </summary>
        [Serializable]
        public struct ConsumableIcon
        {
            /// <summary>Вид расходника.</summary>
            public ConsumableType Type;

            /// <summary>Значок.</summary>
            public Sprite Sprite;
        }

        /// <summary>
        /// Значок активного предмета.
        /// </summary>
        [Serializable]
        public struct ActiveItemIcon
        {
            /// <summary>Вид предмета.</summary>
            public ActiveItemType Type;

            /// <summary>Значок.</summary>
            public Sprite Sprite;
        }

        [SerializeField] private AbilityIcon[] abilities = new AbilityIcon[0];
        [SerializeField] private ConsumableIcon[] consumables = new ConsumableIcon[0];
        [SerializeField] private ActiveItemIcon[] activeItems = new ActiveItemIcon[0];

        [Tooltip("Значок на случай, если для эффекта нет своей картинки.")]
        [SerializeField] private Sprite fallback;

        /// <summary>
        /// Значок способности; null для карты без способности.
        /// </summary>
        /// <param name="ability">Способность карты.</param>
        public Sprite For(CardAbility ability)
        {
            if (ability == CardAbility.None)
            {
                return null;
            }

            foreach (AbilityIcon icon in abilities)
            {
                if (icon.Ability == ability && icon.Sprite != null)
                {
                    return icon.Sprite;
                }
            }

            return fallback;
        }

        /// <summary>
        /// Значок способностей карты: значок основной способности, а у карты только со способностями из данных —
        /// общий значок; null — у карты нет способностей.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public Sprite For(CardDefinition card)
        {
            if (card == null || !card.HasAbilities)
            {
                return null;
            }

            return card.Ability != CardAbility.None ? For(card.Ability) : fallback;
        }

        /// <summary>
        /// Значок расходника.
        /// </summary>
        /// <param name="item">Определение предмета.</param>
        public Sprite For(ConsumableDefinition item)
        {
            if (item == null)
            {
                return null;
            }

            foreach (ConsumableIcon icon in consumables)
            {
                if (icon.Type == item.Type && icon.Sprite != null)
                {
                    return icon.Sprite;
                }
            }

            return fallback;
        }

        /// <summary>
        /// Значок активного предмета.
        /// </summary>
        /// <param name="item">Определение предмета.</param>
        public Sprite For(ActiveItemDefinition item)
        {
            if (item == null)
            {
                return null;
            }

            foreach (ActiveItemIcon icon in activeItems)
            {
                if (icon.Type == item.Type && icon.Sprite != null)
                {
                    return icon.Sprite;
                }
            }

            return fallback;
        }

        /// <summary>
        /// Заполняет набор (используется генератором контента).
        /// </summary>
        /// <param name="newAbilities">Новый список способностей.</param>
        /// <param name="newConsumables">Доступные расходуемые предметы.</param>
        /// <param name="newActiveItems">Новый набор доступных активных предметов.</param>
        /// <param name="newFallback">Запасное значение при отсутствии основного.</param>
        public void Configure(AbilityIcon[] newAbilities, ConsumableIcon[] newConsumables, ActiveItemIcon[] newActiveItems, Sprite newFallback)
        {
            abilities = newAbilities;
            consumables = newConsumables;
            activeItems = newActiveItems;
            fallback = newFallback;
        }
    }
}
