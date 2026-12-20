using System.Collections.Generic;
using System.Linq;
using System.Text;
using ChangingCard.Battle;
using UnityEngine;

namespace ChangingCard.Menu.States
{
    /// <summary>
    /// Выбор противника: все боссы настройки выложены на стол картами с портретами; закрытые приглушены,
    /// выбранный обведён золотой каймой. Нажатие на открытого босса выбирает его (выбор сразу сохраняется
    /// и действует до начала боя), на закрытого — показывает условие открытия. Справа — подробности о боссе.
    /// Правила выбора — в <see cref="BossRoster"/>.
    /// </summary>
    public sealed class MenuBossState : IMenuState
    {
        // Портрет босса — фигура в полный рост; на карте видна верхняя часть.
        private static readonly Rect PortraitCrop = new Rect(0f, 0.45f, 1f, 0.55f);

        private readonly MenuController menu;
        private readonly BossRoster roster;
        private BossDefinition focused;

        /// <summary>
        /// Создаёт выбор противника.
        /// </summary>
        /// <param name="menu">Контроллер главного меню.</param>
        public MenuBossState(MenuController menu)
        {
            this.menu = menu;
            roster = new BossRoster(menu.Config, menu.Progress);
        }

        /// <inheritdoc />
        public string Hint => "Клик по карте — выбрать противника · правый клик или Esc — к столу";

        /// <inheritdoc />
        public void Enter()
        {
            menu.Table.SetMenuCardsAway(true);
            menu.Hud.Choice.Show("Выбор противника", string.Empty);
            menu.Hud.Choice.BackRequested += OnBack;
            focused = roster.Selected;
            Layout();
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
        }

        /// <inheritdoc />
        public void OnClicked(GameObject target)
        {
            MenuCard card = target != null ? target.GetComponentInParent<MenuCard>() : null;
            BossDefinition boss = card != null ? menu.Config.FindBoss(card.Key) : null;
            if (boss == null)
            {
                return;
            }

            focused = boss;
            ActionResult result = roster.Select(boss.Id);
            if (!result.Success)
            {
                card.PlayUnavailableFeedback();
                menu.ShowToast(result.Reason, true);
            }
            else
            {
                menu.ShowToast($"Противник следующего боя: {boss.DisplayName}", false);
            }

            Refresh();
        }

        /// <inheritdoc />
        public void OnBack()
        {
            menu.EnterTable();
        }

        /// <summary>Размещает карты доступных вариантов на столе.</summary>
        private void Layout()
        {
            var choices = new List<MenuChoice>();
            foreach (BossOption option in roster.Options)
            {
                choices.Add(new MenuChoice
                {
                    Key = option.Boss.Id,
                    Title = option.Boss.DisplayName,
                    Caption = Caption(option),
                    Picture = option.Boss.Portrait,
                    PictureUv = PortraitCrop,
                    Selected = option.IsSelected,
                    Locked = !option.IsUnlocked
                });
            }

            menu.Table.ShowChoices(choices);
            Refresh();
        }

        /// <summary>Обновляет список противников и информацию о выбранном.</summary>
        private void Refresh()
        {
            IReadOnlyList<BossOption> options = roster.Options;
            BossOption shown = null;
            foreach (BossOption option in options)
            {
                menu.Table.UpdateChoice(option.Boss.Id, option.IsSelected, Caption(option));
                if (option.Boss == focused)
                {
                    shown = option;
                }
            }

            int open = 0;
            foreach (BossOption option in options)
            {
                open += option.IsUnlocked ? 1 : 0;
            }

            menu.Hud.Choice.SetSubtitle($"Выбран: {roster.Selected.DisplayName}. Открыто противников: {open} из {options.Count}.\n"
                                        + "Выбор сохраняется и действует до начала боя.");
            menu.Hud.Choice.SetDetail(shown != null ? Describe(shown, menu.Progress.IsRewardClaimed(shown.Boss.RewardId)) : string.Empty);
        }

        /// <summary>Собирает краткую подпись варианта выбора.</summary>
        /// <param name="option">Вариант, отображаемый или оцениваемый методом.</param>
        private static string Caption(BossOption option)
        {
            if (!option.IsUnlocked)
            {
                return "закрыт";
            }

            if (option.IsSelected)
            {
                return option.IsDefeated ? "выбран · побеждён" : "выбран";
            }

            return option.IsDefeated ? "побеждён" : "открыт";
        }

        /// <summary>Формирует подробный текст для выбранного варианта.</summary>
        /// <param name="option">Вариант, отображаемый или оцениваемый методом.</param>
        /// <param name="rewardClaimed">Признак получения награды ранее.</param>
        private static string Describe(BossOption option, bool rewardClaimed)
        {
            const string muted = "#B8A47FFF";
            BossDefinition boss = option.Boss;
            var text = new StringBuilder();
            text.Append($"<size=26><b>{boss.DisplayName}</b></size>\n<color={muted}><i>{boss.Title}</i></color>\n\n");
            if (!string.IsNullOrEmpty(boss.Description))
            {
                text.Append($"{boss.Description}\n\n");
            }

            int deckSize = boss.Deck != null ? boss.Deck.ExpandCards().Count : 0;
            IReadOnlyList<BossPhaseDefinition> phases = boss.Phases;
            string health = phases.Count > 1
                ? $"Фазы: {phases.Count} · здоровье {string.Join(" / ", phases.Select(phase => phase.MaxHealth))}"
                : $"Здоровье {boss.TotalHealth}";
            text.Append($"{health} · колода {deckSize} карт\n");
            text.Append($"<b>«{boss.AbilityName}»</b> — {boss.AbilityDescription}\n");
            if (boss.HasReward)
            {
                var parts = new List<string>();
                if (boss.RewardCardSet != null)
                {
                    parts.Add($"набор «{boss.RewardCardSet.DisplayName}» ({boss.RewardCardSet.Cards.Count} карт)");
                }

                if (boss.RewardItem != null)
                {
                    parts.Add($"предмет «{boss.RewardItem.DisplayName}»");
                }

                text.Append(rewardClaimed ? $"\n<b>Награда получена:</b> {string.Join(", ", parts)}\n" : $"\n<b>Награда за первую победу:</b> {string.Join(", ", parts)}\n");
                if (!rewardClaimed && !string.IsNullOrEmpty(boss.RewardDescription))
                {
                    text.Append($"<color={muted}><i>{boss.RewardDescription}</i></color>\n");
                }
            }

            text.Append("\n");
            text.Append(!option.IsUnlocked
                ? $"<color=#D88A78FF>Закрыт: {option.LockReason}.</color>"
                : option.IsSelected ? "<b>Выбран противником следующего боя.</b>" : $"<color={muted}>Открыт — нажмите на карту, чтобы выбрать.</color>");
            return text.ToString();
        }
    }
}
