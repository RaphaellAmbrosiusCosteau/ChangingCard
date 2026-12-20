using ChangingCard.Battle;
using UnityEngine;

namespace ChangingCard.Menu.States
{
    /// <summary>
    /// Подтверждение сброса прогресса: на столе две карты — «Сбросить прогресс» и «Отмена», справа — что именно
    /// будет потеряно. Карты лежат не там, где была карта «Сброс прогресса», а нажатия в первые доли секунды
    /// после открытия не принимаются, поэтому случайный двойной клик ничего не сбрасывает.
    /// Сам сброс выполняет <see cref="ProgressStore.ResetProgress"/> (тот же файл сохранения).
    /// </summary>
    public sealed class MenuResetState : IMenuState
    {
        /// <summary>Ключ карты подтверждения.</summary>
        public const string ConfirmKey = "reset_confirm";

        /// <summary>Ключ карты отмены.</summary>
        public const string CancelKey = "reset_cancel";

        private const float InputDelay = 0.45f;

        private readonly MenuController menu;
        private float guard;

        /// <summary>
        /// Создаёт подтверждение сброса.
        /// </summary>
        /// <param name="menu">Контроллер главного меню.</param>
        public MenuResetState(MenuController menu)
        {
            this.menu = menu;
        }

        /// <inheritdoc />
        public string Hint => "Правый клик или Esc — отмена";

        /// <inheritdoc />
        public void Enter()
        {
            guard = InputDelay;
            BattleProgressData data = menu.Progress.Data;
            menu.Table.SetMenuCardsAway(true);
            menu.Hud.Choice.Show("Сброс прогресса", "Действие нельзя отменить. Настройки игры и файлы проекта не затрагиваются.");
            menu.Hud.Choice.BackRequested += OnBack;
            menu.Hud.Choice.SetDetail(
                "<size=26><b>Будет сброшено</b></size>\n\n"
                + $"• победы ({data.wins}) и поражения ({data.losses});\n"
                + $"• побеждённые боссы ({data.defeatedBossIds.Count}) и открытые ими противники;\n"
                + $"• полученные награды боссов ({data.claimedRewardIds.Count}) и открытые наборы карт ({data.unlockedCardSetIds.Count});\n"
                + $"• открытые активные предметы ({data.unlockedItemIds.Count});\n"
                + $"• открытые карты ({data.unlockedCardIds.Count}) и ваша колода;\n"
                + "• выбранные противник и предмет.\n\n"
                + "<b>Будет восстановлено</b>\n\n"
                + "• стартовая коллекция и стартовая колода;\n"
                + "• стартовый активный предмет.");
            menu.Table.ShowChoices(new[]
            {
                new MenuChoice { Key = ConfirmKey, Title = "Сбросить прогресс", Caption = "подтвердить" },
                new MenuChoice { Key = CancelKey, Title = "Отмена", Caption = "вернуться к столу" }
            });
        }

        /// <inheritdoc />
        public void Exit()
        {
            menu.Hud.Choice.BackRequested -= OnBack;
            menu.Hud.Choice.Hide();
            menu.Table.ClearChoices();
        }

        /// <inheritdoc />
        public void Tick(float deltaTime)
        {
            guard -= deltaTime;
        }

        /// <inheritdoc />
        public void OnClicked(GameObject target)
        {
            MenuCard card = target != null ? target.GetComponentInParent<MenuCard>() : null;
            if (card == null || guard > 0f)
            {
                return;
            }

            if (card.Key == CancelKey)
            {
                OnBack();
                return;
            }

            if (card.Key != ConfirmKey)
            {
                return;
            }

            if (!menu.ResetProgress(out string error))
            {
                card.PlayUnavailableFeedback();
                menu.ShowToast(error, true);
                return;
            }

            menu.ShowToast("Прогресс сброшен: восстановлены стартовая коллекция, колода и предмет", false);
            menu.EnterTable();
        }

        /// <inheritdoc />
        public void OnBack()
        {
            menu.EnterTable();
        }
    }
}
