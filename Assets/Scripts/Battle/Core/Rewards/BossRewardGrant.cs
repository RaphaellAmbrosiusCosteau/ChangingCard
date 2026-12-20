using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Итог выдачи награды босса (<see cref="BossRewards"/>): что открылось сейчас. Экран награды показывает его,
    /// ничего не вычисляя сам.
    /// </summary>
    public sealed class BossRewardGrant
    {
        private static readonly CardDefinition[] NoCards = new CardDefinition[0];

        /// <summary>Запоминает результат начисления награды.</summary>
        /// <param name="boss">Определение противника.</param>
        /// <param name="isFirstVictory">Признак первой победы над противником.</param>
        /// <param name="isNewReward">Признак начисления ранее не полученной награды.</param>
        /// <param name="cardSet">Тематический набор карт.</param>
        /// <param name="item">Определение предмета.</param>
        /// <param name="newCards">Карты, участвующие в операции.</param>
        /// <param name="cardSetUnlocked">Признак открытия набора карт.</param>
        /// <param name="itemUnlocked">Признак открытия предмета.</param>
        internal BossRewardGrant(BossDefinition boss, bool isFirstVictory, bool isNewReward, CardSetDefinition cardSet, ActiveItemDefinition item,
                                 IReadOnlyList<CardDefinition> newCards, bool cardSetUnlocked, bool itemUnlocked)
        {
            Boss = boss;
            IsFirstVictory = isFirstVictory;
            IsNewReward = isNewReward;
            CardSet = cardSet;
            Item = item;
            NewCards = newCards ?? NoCards;
            CardSetUnlocked = cardSetUnlocked;
            ItemUnlocked = itemUnlocked;
        }

        /// <summary>Босс, за которого выдана награда (null — при восстановлении набора без босса-владельца).</summary>
        public BossDefinition Boss { get; }

        /// <summary>Босс побеждён впервые.</summary>
        public bool IsFirstVictory { get; }

        /// <summary>Награда выдана сейчас (раньше не выдавалась).</summary>
        public bool IsNewReward { get; }

        /// <summary>Набор карт награды (null — набора нет или ничего не выдано).</summary>
        public CardSetDefinition CardSet { get; }

        /// <summary>Активный предмет награды (null — предмета нет или ничего не выдано).</summary>
        public ActiveItemDefinition Item { get; }

        /// <summary>Карты, впервые добавленные в коллекцию.</summary>
        public IReadOnlyList<CardDefinition> NewCards { get; }

        /// <summary>Набор отмечен открытым впервые.</summary>
        public bool CardSetUnlocked { get; }

        /// <summary>Предмет открыт впервые (выбранный игроком предмет при этом не меняется).</summary>
        public bool ItemUnlocked { get; }

        /// <summary>Описание награды босса.</summary>
        public string Description => Boss != null ? Boss.RewardDescription : string.Empty;

        /// <summary>Показывать ли экран получения награды: первая победа и впервые выданная награда.</summary>
        public bool ShowsRewardScreen => IsFirstVictory && IsNewReward;

        /// <summary>Изменился ли прогресс.</summary>
        public bool HasChanges => IsNewReward || CardSetUnlocked || ItemUnlocked || NewCards.Count > 0;

        /// <summary>Формирует пустой результат начисления для указанного противника.</summary>
        /// <param name="boss">Определение противника.</param>
        /// <param name="isFirstVictory">Признак первой победы над противником.</param>
        internal static BossRewardGrant Nothing(BossDefinition boss, bool isFirstVictory)
        {
            return new BossRewardGrant(boss, isFirstVictory, false, null, null, null, false, false);
        }
    }
}
