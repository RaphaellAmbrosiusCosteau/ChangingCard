using System.Collections.Generic;
using System.Text;
using ChangingCard.Battle;
using UnityEngine;

namespace ChangingCard.Menu.States
{
    /// <summary>
    /// Выбор активного предмета: открытые предметы выложены на стол картами со значками в верхнем ряду,
    /// закрытые — отдельно, нижним рядом и приглушены; выбранный обведён золотой каймой. Нажатие на открытый предмет
    /// выбирает его (выбор сразу сохраняется между запусками), на закрытый — показывает, как его открыть.
    /// Справа — описание и действие предмета. Правила выбора — в <see cref="ActiveItemLoadout"/>; эффекты предметов не меняются.
    /// </summary>
    public sealed class MenuItemState : IMenuState
    {
        private readonly MenuController menu;
        private readonly ActiveItemLoadout loadout;
        private ActiveItemDefinition focused;

        /// <summary>
        /// Создаёт выбор предмета.
        /// </summary>
        /// <param name="menu">Контроллер главного меню.</param>
        public MenuItemState(MenuController menu)
        {
            this.menu = menu;
            loadout = new ActiveItemLoadout(menu.Config, menu.Progress);
        }

        /// <inheritdoc />
        public string Hint => "Клик по карте — взять предмет в бой · правый клик или Esc — к столу";

        /// <inheritdoc />
        public void Enter()
        {
            menu.Table.SetMenuCardsAway(true);
            menu.Hud.Choice.Show("Активный предмет", string.Empty);
            menu.Hud.Choice.BackRequested += OnBack;
            focused = loadout.Equipped;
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
            ActiveItemDefinition item = card != null ? menu.Config.FindActiveItem(card.Key) : null;
            if (item == null)
            {
                return;
            }

            focused = item;
            ActionResult result = loadout.Equip(item.Id);
            if (!result.Success)
            {
                card.PlayUnavailableFeedback();
                menu.ShowToast(result.Reason, true);
            }
            else
            {
                menu.ShowToast($"В бой берётся «{item.DisplayName}»", false);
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
            foreach (ItemOption option in loadout.Options)
            {
                Sprite icon = menu.Icons != null ? menu.Icons.For(option.Item) : null;
                choices.Add(new MenuChoice
                {
                    Key = option.Item.Id,
                    Title = option.Item.DisplayName,
                    Caption = Caption(option),
                    Picture = icon != null ? icon.texture : null,
                    PictureUv = icon != null ? UvOf(icon) : new Rect(0f, 0f, 1f, 1f),
                    PictureIsIcon = true,
                    Selected = option.IsEquipped,
                    Locked = !option.IsUnlocked,
                    Row = option.IsUnlocked ? 0 : 1
                });
            }

            menu.Table.ShowChoices(choices);
            Refresh();
        }

        /// <summary>Обновляет список предметов и информацию о выбранном.</summary>
        private void Refresh()
        {
            IReadOnlyList<ItemOption> options = loadout.Options;
            ItemOption shown = null;
            int open = 0;
            foreach (ItemOption option in options)
            {
                menu.Table.UpdateChoice(option.Item.Id, option.IsEquipped, Caption(option));
                open += option.IsUnlocked ? 1 : 0;
                if (option.Item == focused)
                {
                    shown = option;
                }
            }

            ActiveItemDefinition equipped = loadout.Equipped;
            string lockedRow = open < options.Count ? " Закрытые предметы — в нижнем ряду." : string.Empty;
            menu.Hud.Choice.SetSubtitle($"В бой берётся: {(equipped != null ? equipped.DisplayName : "ничего")}. Открыто предметов: {open} из {options.Count}.{lockedRow}\n"
                                        + "Выбор сохраняется между запусками игры.");
            menu.Hud.Choice.SetDetail(shown != null ? Describe(shown) : string.Empty);
        }

        /// <summary>Собирает краткую подпись варианта выбора.</summary>
        /// <param name="option">Вариант, отображаемый или оцениваемый методом.</param>
        private static string Caption(ItemOption option)
        {
            return !option.IsUnlocked ? "закрыт" : option.IsEquipped ? "выбран" : "открыт";
        }

        /// <summary>Формирует подробный текст для выбранного варианта.</summary>
        /// <param name="option">Вариант, отображаемый или оцениваемый методом.</param>
        private static string Describe(ItemOption option)
        {
            const string muted = "#B8A47FFF";
            ActiveItemDefinition item = option.Item;
            var text = new StringBuilder();
            text.Append($"<size=26><b>{item.DisplayName}</b></size>\n<color={muted}><i>активный предмет</i></color>\n\n");
            text.Append($"<b>Эффект:</b> {item.Description}\n");
            text.Append("Применяется к своей карте на поле.\n\n");
            text.Append(!option.IsUnlocked
                ? $"<color=#D88A78FF>Закрыт: {option.UnlockHint}.</color>"
                : option.IsEquipped ? "<b>Выбран для следующего боя.</b>" : $"<color={muted}>Открыт — нажмите на карту, чтобы взять его в бой.</color>");
            return text.ToString();
        }

        /// <summary>Возвращает область спрайта внутри текстуры.</summary>
        /// <param name="sprite">Спрайт для интерфейса.</param>
        private static Rect UvOf(Sprite sprite)
        {
            Rect rect = sprite.textureRect;
            Texture texture = sprite.texture;
            return new Rect(rect.x / texture.width, rect.y / texture.height, rect.width / texture.width, rect.height / texture.height);
        }
    }
}
