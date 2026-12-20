using System.Collections.Generic;
using System.Linq;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Босс в списке выбора противника: открыт ли он, побеждён ли, выбран ли сейчас и что нужно для открытия.
    /// </summary>
    public sealed class BossOption
    {
        /// <summary>Подготавливает сведения о доступности противника для меню.</summary>
        /// <param name="boss">Определение противника.</param>
        /// <param name="isUnlocked">Признак доступности контента.</param>
        /// <param name="isDefeated">Признак предыдущей победы над противником.</param>
        /// <param name="isSelected">Признак текущего выбора.</param>
        /// <param name="lockReason">Причина недоступности.</param>
        internal BossOption(BossDefinition boss, bool isUnlocked, bool isDefeated, bool isSelected, string lockReason)
        {
            Boss = boss;
            IsUnlocked = isUnlocked;
            IsDefeated = isDefeated;
            IsSelected = isSelected;
            LockReason = lockReason;
        }

        /// <summary>Босс.</summary>
        public BossDefinition Boss { get; }

        /// <summary>Можно ли выбрать его противником.</summary>
        public bool IsUnlocked { get; }

        /// <summary>Побеждён ли он хотя бы раз.</summary>
        public bool IsDefeated { get; }

        /// <summary>Выбран ли он для следующего боя.</summary>
        public bool IsSelected { get; }

        /// <summary>Условие открытия закрытого босса (пусто — открыт).</summary>
        public string LockReason { get; }
    }

    /// <summary>
    /// Выбор противника: все боссы настройки (<see cref="BattleConfig.Bosses"/>), их доступность по прогрессу
    /// и выбранный босс. Босс открыт, если побеждены все боссы из его <see cref="BossDefinition.RequiredBosses"/>.
    /// Выбор закрытого или неизвестного босса отклоняется; сохранённый выбор, ставший недоступным,
    /// заменяется боссом по умолчанию (первым открытым).
    /// </summary>
    public sealed class BossRoster
    {
        private readonly BattleConfig config;
        private readonly ProgressStore progress;

        /// <summary>
        /// Создаёт выбор противника.
        /// </summary>
        /// <param name="config">Настройка со списком боссов.</param>
        /// <param name="progress">Прогресс игрока (побеждённые боссы и сохранённый выбор).</param>
        public BossRoster(BattleConfig config, ProgressStore progress)
        {
            this.config = config;
            this.progress = progress;
        }

        /// <summary>
        /// Босс, с которым будет следующий бой: сохранённый выбор, если он существует и открыт, иначе босс по умолчанию.
        /// </summary>
        public BossDefinition Selected
        {
            get
            {
                BossDefinition saved = config.FindBoss(progress.Data.selectedBossId);
                if (saved != null && IsUnlocked(saved))
                {
                    return saved;
                }

                if (config.Boss != null && IsUnlocked(config.Boss))
                {
                    return config.Boss;
                }

                return config.Bosses.FirstOrDefault(IsUnlocked) ?? config.Boss;
            }
        }

        /// <summary>
        /// Все боссы в порядке показа с их состоянием.
        /// </summary>
        public IReadOnlyList<BossOption> Options
        {
            get
            {
                BossDefinition selected = Selected;
                var result = new List<BossOption>();
                foreach (BossDefinition boss in config.Bosses)
                {
                    bool unlocked = IsUnlocked(boss);
                    result.Add(new BossOption(boss, unlocked, progress.IsBossDefeated(boss.Id), boss == selected, unlocked ? string.Empty : LockReason(boss)));
                }

                return result;
            }
        }

        /// <summary>
        /// Открыт ли босс: побеждены все боссы, которых он требует.
        /// </summary>
        /// <param name="boss">Определение противника.</param>
        public bool IsUnlocked(BossDefinition boss)
        {
            if (boss == null)
            {
                return false;
            }

            foreach (BossDefinition required in boss.RequiredBosses)
            {
                if (required != null && required != boss && !progress.IsBossDefeated(required.Id))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Проверяет, можно ли выбрать босса.
        /// </summary>
        /// <param name="bossId">Стабильный идентификатор противника.</param>
        public ActionResult CanSelect(string bossId)
        {
            BossDefinition boss = config.FindBoss(bossId);
            if (boss == null)
            {
                return ActionResult.Fail("Такого противника нет");
            }

            return IsUnlocked(boss) ? ActionResult.Ok : ActionResult.Fail($"{boss.DisplayName}: {LockReason(boss)}");
        }

        /// <summary>
        /// Выбирает открытого босса противником следующих боёв и сохраняет выбор.
        /// </summary>
        /// <param name="bossId">Стабильный идентификатор противника.</param>
        public ActionResult Select(string bossId)
        {
            ActionResult check = CanSelect(bossId);
            if (!check.Success)
            {
                return check;
            }

            return progress.SelectBoss(bossId) ? ActionResult.Ok : ActionResult.Fail("Не удалось сохранить выбор — подробности в журнале");
        }

        /// <summary>Объясняет, какое условие требуется для открытия босса.</summary>
        /// <param name="boss">Определение противника.</param>
        private string LockReason(BossDefinition boss)
        {
            IEnumerable<string> missing = boss.RequiredBosses.Where(required => required != null && required != boss && !progress.IsBossDefeated(required.Id))
                                              .Select(required => required.DisplayName);
            return $"откроется после победы над: {string.Join(", ", missing)}";
        }
    }
}
