using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Тематический набор в меню: открыт ли он, за какого босса выдаётся и как его открыть.
    /// </summary>
    public sealed class CardSetOption
    {
        /// <summary>Подготавливает сведения меню о тематическом наборе и его источнике.</summary>
        /// <param name="set">Тематический набор карт.</param>
        /// <param name="giver">Противник, открывающий награду.</param>
        /// <param name="isUnlocked">Признак доступности контента.</param>
        /// <param name="unlockHint">Подсказка о способе открытия.</param>
        internal CardSetOption(CardSetDefinition set, BossDefinition giver, bool isUnlocked, string unlockHint)
        {
            Set = set;
            Giver = giver;
            IsUnlocked = isUnlocked;
            UnlockHint = unlockHint;
        }

        /// <summary>Набор.</summary>
        public CardSetDefinition Set { get; }

        /// <summary>Босс, в награду за которого открывается набор (null — ни за кого).</summary>
        public BossDefinition Giver { get; }

        /// <summary>Открыт ли набор.</summary>
        public bool IsUnlocked { get; }

        /// <summary>Условие открытия закрытого набора (пусто — открыт).</summary>
        public string UnlockHint { get; }
    }

    /// <summary>
    /// Тематические наборы для меню: состояние каждого (<see cref="BattleConfig.CardSets"/>) и набор, в который входит карта.
    /// Только читает прогресс; наборы открывает <see cref="BossRewards"/>.
    /// </summary>
    public sealed class CardSetLibrary
    {
        private readonly BattleConfig config;
        private readonly ProgressStore progress;

        /// <summary>
        /// Создаёт справочник наборов.
        /// </summary>
        /// <param name="config">Настройка боя.</param>
        /// <param name="progress">Хранилище или данные прогресса игрока.</param>
        public CardSetLibrary(BattleConfig config, ProgressStore progress)
        {
            this.config = config;
            this.progress = progress;
        }

        /// <summary>
        /// Все наборы в порядке показа с их состоянием.
        /// </summary>
        public IReadOnlyList<CardSetOption> Options
        {
            get
            {
                var result = new List<CardSetOption>();
                foreach (CardSetDefinition set in config.CardSets)
                {
                    result.Add(Describe(set));
                }

                return result;
            }
        }

        /// <summary>
        /// Набор, в который входит карта (первый по порядку показа).
        /// </summary>
        /// <returns>Набор или null, если карта не входит ни в один набор.</returns>
        /// <param name="card">Игровой экземпляр карты.</param>
        public CardSetOption Of(CardDefinition card)
        {
            if (card == null)
            {
                return null;
            }

            foreach (CardSetDefinition set in config.CardSets)
            {
                if (set.Contains(card))
                {
                    return Describe(set);
                }
            }

            return null;
        }

        /// <summary>Собирает краткое описание содержимого набора.</summary>
        /// <param name="set">Тематический набор карт.</param>
        private CardSetOption Describe(CardSetDefinition set)
        {
            BossDefinition giver = config.FindRewardGiver(set);
            bool unlocked = progress.IsCardSetUnlocked(set.Id);
            string hint = unlocked ? string.Empty : giver != null ? $"награда за победу над: {giver.DisplayName}" : "пока нельзя получить";
            return new CardSetOption(set, giver, unlocked, hint);
        }
    }
}
