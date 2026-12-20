using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Выдача наград боссов по их данным (<see cref="BossDefinition.RewardId"/>, <see cref="BossDefinition.RewardCardSet"/>,
    /// <see cref="BossDefinition.RewardItem"/>) и запись в <see cref="ProgressStore"/>. Каждая награда выдаётся один раз:
    /// выданные отмечаются по идентификатору награды, поэтому повторная победа ничего не дублирует.
    /// Награда открывает набор, добавляет его карты в коллекцию и открывает предмет; выбранный игроком предмет не меняется.
    /// Ни о конкретных боссах, ни о правилах боя не знает; показ награды — задача интерфейса.
    /// </summary>
    public sealed class BossRewards
    {
        private readonly BattleConfig config;
        private readonly ProgressStore progress;
        private readonly CardRegistry registry;

        /// <summary>
        /// Создаёт выдачу наград.
        /// </summary>
        /// <param name="config">Настройка с боссами, наборами и реестром карт.</param>
        /// <param name="progress">Прогресс игрока.</param>
        public BossRewards(BattleConfig config, ProgressStore progress)
        {
            this.config = config;
            this.progress = progress;
            registry = config.CardCatalog != null ? config.CardCatalog.CreateRegistry() : null;
        }

        /// <summary>
        /// Выдана ли награда босса.
        /// </summary>
        /// <param name="boss">Определение противника.</param>
        public bool IsClaimed(BossDefinition boss)
        {
            return boss != null && progress.IsRewardClaimed(boss.RewardId);
        }

        /// <summary>
        /// Записывает победу над боссом и, если его награда ещё не выдавалась, выдаёт её. Прогресс записывается один раз.
        /// </summary>
        /// <param name="boss">Побеждённый босс.</param>
        /// <returns>Что открылось (при повторной победе — ничего).</returns>
        public BossRewardGrant RecordVictory(BossDefinition boss)
        {
            bool first = boss != null && !progress.IsBossDefeated(boss.Id);
            BossRewardGrant grant = Grant(boss, first);
            progress.RecordVictory(boss != null ? boss.Id : null);
            return grant;
        }

        /// <summary>
        /// Восстанавливает заслуженное по уже сохранённому прогрессу: выдаёт невыданные награды побеждённых боссов
        /// (сохранения до появления наград) и добавляет в коллекцию карты открытых наборов, появившиеся в них позже.
        /// Меняет только данные в памяти — записывает вызывающий. Экран награды для этого не показывается.
        /// </summary>
        /// <returns>Что открылось (пусто — ничего не изменилось).</returns>
        public IReadOnlyList<BossRewardGrant> RestoreEarned()
        {
            var result = new List<BossRewardGrant>();
            foreach (BossDefinition boss in config.Bosses)
            {
                if (progress.IsBossDefeated(boss.Id))
                {
                    BossRewardGrant grant = Grant(boss, false);
                    if (grant.HasChanges)
                    {
                        result.Add(grant);
                    }
                }
            }

            foreach (CardSetDefinition set in config.CardSets)
            {
                if (!progress.IsCardSetUnlocked(set.Id))
                {
                    continue;
                }

                List<CardDefinition> added = UnlockCards(set);
                if (added.Count > 0)
                {
                    result.Add(new BossRewardGrant(config.FindRewardGiver(set), false, false, set, null, added, false, false));
                }
            }

            return result;
        }

        /// <summary>Открывает обещанные карты и предметы и фиксирует выдачу награды.</summary>
        /// <param name="boss">Определение противника.</param>
        /// <param name="firstVictory">Признак первой победы над противником.</param>
        private BossRewardGrant Grant(BossDefinition boss, bool firstVictory)
        {
            if (boss == null || !boss.HasReward || string.IsNullOrEmpty(boss.RewardId) || progress.IsRewardClaimed(boss.RewardId))
            {
                return BossRewardGrant.Nothing(boss, firstVictory);
            }

            CardSetDefinition set = boss.RewardCardSet;
            bool setUnlocked = false;
            List<CardDefinition> cards = null;
            if (set != null)
            {
                setUnlocked = progress.UnlockCardSet(set.Id);
                cards = UnlockCards(set);
            }

            // Открытый предмет не надевается сам: игрок выбирает его на столе главного меню.
            ActiveItemDefinition item = boss.RewardItem;
            bool itemUnlocked = item != null && progress.UnlockItem(item.Id);
            progress.ClaimReward(boss.RewardId);
            return new BossRewardGrant(boss, firstVictory, true, set, item, cards, setUnlocked, itemUnlocked);
        }

        /// <summary>
        /// Добавляет в коллекцию карты набора. Карты, которых нет в реестре, пропускаются: их нельзя было бы восстановить.
        /// </summary>
        /// <param name="set">Тематический набор карт.</param>
        private List<CardDefinition> UnlockCards(CardSetDefinition set)
        {
            var added = new List<CardDefinition>();
            foreach (CardDefinition card in set.Cards)
            {
                if (registry != null && !registry.Contains(card.Id))
                {
                    Debug.LogWarning($"{nameof(BossRewards)}: карта «{card.DisplayName}» ({card.Id}) набора '{set.Id}' не найдена в реестре карт — не добавлена в коллекцию.");
                    continue;
                }

                if (progress.UnlockCard(card.Id))
                {
                    added.Add(card);
                }
            }

            return added;
        }
    }
}
