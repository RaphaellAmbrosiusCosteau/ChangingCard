using System.Collections.Generic;
using System.Linq;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Активный предмет в списке выбора: открыт ли он, выбран ли сейчас и как его открыть.
    /// </summary>
    public sealed class ItemOption
    {
        /// <summary>Подготавливает сведения о доступности и выборе предмета для меню.</summary>
        /// <param name="item">Определение предмета.</param>
        /// <param name="isUnlocked">Признак доступности контента.</param>
        /// <param name="isEquipped">Признак выбранного активного предмета.</param>
        /// <param name="unlockHint">Подсказка о способе открытия.</param>
        internal ItemOption(ActiveItemDefinition item, bool isUnlocked, bool isEquipped, string unlockHint)
        {
            Item = item;
            IsUnlocked = isUnlocked;
            IsEquipped = isEquipped;
            UnlockHint = unlockHint;
        }

        /// <summary>Предмет.</summary>
        public ActiveItemDefinition Item { get; }

        /// <summary>Можно ли взять его в бой.</summary>
        public bool IsUnlocked { get; }

        /// <summary>Выбран ли он для следующего боя.</summary>
        public bool IsEquipped { get; }

        /// <summary>Как открыть закрытый предмет (пусто — открыт).</summary>
        public string UnlockHint { get; }
    }

    /// <summary>
    /// Выбор активного предмета: все предметы настройки (стартовый — первым), их доступность по прогрессу
    /// и выбранный предмет. Стартовый предмет открыт всегда, остальные — после победы над боссом, который их даёт.
    /// Выбор закрытого или неизвестного предмета отклоняется; что в итоге берётся в бой, решает
    /// <see cref="ProgressStore.ResolveEquippedItem"/>.
    /// </summary>
    public sealed class ActiveItemLoadout
    {
        private readonly BattleConfig config;
        private readonly ProgressStore progress;

        /// <summary>
        /// Создаёт выбор предмета.
        /// </summary>
        /// <param name="config">Настройка с предметами и боссами.</param>
        /// <param name="progress">Прогресс игрока (открытые предметы и сохранённый выбор).</param>
        public ActiveItemLoadout(BattleConfig config, ProgressStore progress)
        {
            this.config = config;
            this.progress = progress;
        }

        /// <summary>Предмет, который возьмётся в следующий бой.</summary>
        public ActiveItemDefinition Equipped => progress.ResolveEquippedItem(config);

        /// <summary>
        /// Все предметы в порядке показа (стартовый первым, без повторов) с их состоянием.
        /// </summary>
        public IReadOnlyList<ItemOption> Options
        {
            get
            {
                ActiveItemDefinition equipped = Equipped;
                var result = new List<ItemOption>();
                foreach (ActiveItemDefinition item in AllItems())
                {
                    bool unlocked = IsUnlocked(item);
                    result.Add(new ItemOption(item, unlocked, item == equipped, unlocked ? string.Empty : UnlockHint(item)));
                }

                return result;
            }
        }

        /// <summary>
        /// Открыт ли предмет: стартовый — всегда, остальные — если есть в прогрессе.
        /// </summary>
        /// <param name="item">Определение предмета.</param>
        public bool IsUnlocked(ActiveItemDefinition item)
        {
            return item != null && (item == config.DefaultActiveItem || progress.IsUnlocked(item.Id));
        }

        /// <summary>
        /// Проверяет, можно ли выбрать предмет.
        /// </summary>
        /// <param name="itemId">Стабильный идентификатор предмета.</param>
        public ActionResult CanEquip(string itemId)
        {
            ActiveItemDefinition item = config.FindActiveItem(itemId);
            if (item == null)
            {
                return ActionResult.Fail("Такого предмета нет");
            }

            return IsUnlocked(item) ? ActionResult.Ok : ActionResult.Fail($"«{item.DisplayName}» ещё не открыт: {UnlockHint(item)}");
        }

        /// <summary>
        /// Выбирает открытый предмет для следующих боёв и сохраняет выбор.
        /// </summary>
        /// <param name="itemId">Стабильный идентификатор предмета.</param>
        public ActionResult Equip(string itemId)
        {
            ActionResult check = CanEquip(itemId);
            if (!check.Success)
            {
                return check;
            }

            return progress.Equip(itemId) ? ActionResult.Ok : ActionResult.Fail("Не удалось сохранить выбор — подробности в журнале");
        }

        /// <summary>Перечисляет известные активные предметы из настройки.</summary>
        private IEnumerable<ActiveItemDefinition> AllItems()
        {
            var items = new List<ActiveItemDefinition>();
            if (config.DefaultActiveItem != null)
            {
                items.Add(config.DefaultActiveItem);
            }

            items.AddRange(config.ActiveItems.Where(item => item != null && !items.Contains(item)));
            return items;
        }

        /// <summary>Возвращает подсказку о способе открытия предмета.</summary>
        /// <param name="item">Определение предмета.</param>
        private string UnlockHint(ActiveItemDefinition item)
        {
            List<string> givers = config.Bosses.Where(boss => boss.RewardItem == item).Select(boss => boss.DisplayName).ToList();
            return givers.Count > 0 ? $"награда за победу над: {string.Join(", ", givers)}" : "пока нельзя получить";
        }
    }
}
