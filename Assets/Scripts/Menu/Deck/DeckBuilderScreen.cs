using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ChangingCard.Battle;
using ChangingCard.Battle.Presentation;
using UnityEngine;

namespace ChangingCard.Menu.Deck
{
    /// <summary>
    /// Экран колоды на столе меню: все карты игры разложены на столе (сначала открытые, затем закрытые),
    /// выбранная показана крупно, справа — состав личной колоды. Восстанавливает сохранённую колоду
    /// (<see cref="PlayerDeckResolver"/>), передаёт нажатия в <see cref="DeckEditor"/>, который проверяет правила,
    /// и показывает результат на столе (<see cref="CollectionTableView"/>) и в надписях (<see cref="DeckBuilderPanel"/>).
    /// «Сохранить» записывает колоду в <see cref="ProgressStore"/> по постоянным Id карт, только если она проходит проверку.
    /// </summary>
    internal sealed class DeckBuilderScreen
    {
        private readonly BattleConfig config;
        private readonly ProgressStore progress;
        private readonly CollectionTableView table;
        private readonly DeckBuilderPanel panel;
        private readonly Action<string, bool> toast;
        private readonly Action close;
        private readonly List<CardDefinition> shown = new List<CardDefinition>();
        private CardRegistry registry;
        private CardSetLibrary sets;
        private DeckEditor editor;
        private CardDefinition selected;
        private int page;
        private bool leaveConfirmPending;

        /// <summary>
        /// Создаёт экран.
        /// </summary>
        /// <param name="config">Настройка: реестр карт, правила состава, стартовая колода.</param>
        /// <param name="progress">Загруженный прогресс игрока.</param>
        /// <param name="table">Карты коллекции на столе.</param>
        /// <param name="panel">Надписи экрана.</param>
        /// <param name="toast">Показать сообщение (текст, ошибка ли это).</param>
        /// <param name="close">Вернуться к столу.</param>
        public DeckBuilderScreen(BattleConfig config, ProgressStore progress, CollectionTableView table, DeckBuilderPanel panel,
                                 Action<string, bool> toast, Action close)
        {
            this.config = config;
            this.progress = progress;
            this.table = table;
            this.panel = panel;
            this.toast = toast;
            this.close = close;
        }

        /// <summary>Сборка колоды (для проверки состояния).</summary>
        public DeckEditor Editor => editor;

        /// <summary>Выбранная карта.</summary>
        public CardDefinition Selected => selected;

        /// <summary>Карты на столе в порядке показа: открытые, затем закрытые.</summary>
        public IReadOnlyList<CardDefinition> Shown => shown;

        /// <summary>
        /// Восстанавливает колоду и показывает экран.
        /// </summary>
        public void Open()
        {
            registry = config.CardCatalog.CreateRegistry();
            sets = new CardSetLibrary(config, progress);
            CardCollection collection = progress.CreateCollection();
            DeckResolution resolution = PlayerDeckResolver.Resolve(progress.CreateDeck(), DeckList.FromDefinition(config.PlayerDeck),
                                                                   registry, collection, config.DeckRules);
            editor = new DeckEditor(registry, collection, config.DeckRules, resolution.Deck, resolution.Notes.Count > 0);

            shown.Clear();
            shown.AddRange(registry.Cards.Where(card => collection.Contains(card.Id)));
            shown.AddRange(registry.Cards.Where(card => !collection.Contains(card.Id)));
            page = 0;
            selected = null;
            leaveConfirmPending = false;

            DeckRules rules = config.DeckRules;
            int locked = shown.Count(card => !collection.Contains(card.Id));
            panel.SetRules($"{rules.MinDeckSize}–{rules.MaxDeckSize} карт, не больше {rules.MaxCopiesPerCard} копий одной карты\n"
                           + $"Открыто карт: {shown.Count - locked} из {shown.Count}");
            Subscribe(true);
            panel.SetVisible(true);
            ShowPage();
            Refresh();

            if (resolution.Notes.Count > 0)
            {
                foreach (string note in resolution.Notes)
                {
                    Debug.LogWarning($"{nameof(DeckBuilderScreen)}: {note}");
                }

                string more = resolution.Notes.Count > 1 ? $" (и ещё {resolution.Notes.Count - 1})" : string.Empty;
                toast(resolution.Notes[0] + more, resolution.Source == DeckSource.Saved);
            }
        }

        /// <summary>
        /// Убирает карты со стола и надписи (без проверок — для выхода из меню).
        /// </summary>
        public void Hide()
        {
            Subscribe(false);
            panel.SetVisible(false);
            table.Clear();
        }

        /// <summary>
        /// Выбирает карту (null — снимает выбор).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public void Select(CardDefinition card)
        {
            selected = card;
            leaveConfirmPending = false;
            Refresh();
        }

        /// <summary>
        /// Добавляет копию выбранной карты.
        /// </summary>
        public void AddSelected()
        {
            Report(selected != null ? editor.Add(selected.Id) : ActionResult.Fail("Сначала выберите карту на столе"));
        }

        /// <summary>
        /// Убирает копию выбранной карты.
        /// </summary>
        public void RemoveSelected()
        {
            Report(selected != null ? editor.Remove(selected.Id) : ActionResult.Fail("Сначала выберите карту на столе"));
        }

        /// <summary>
        /// Сохраняет колоду, если она соответствует правилам.
        /// </summary>
        /// <returns>True, если колода записана.</returns>
        public bool Save()
        {
            ActionResult check = editor.CanConfirm();
            if (!check.Success)
            {
                toast(check.Reason, true);
                return false;
            }

            if (!progress.SetDeck(editor.Snapshot()))
            {
                toast("Не удалось записать колоду — подробности в журнале", true);
                return false;
            }

            editor.MarkSaved();
            leaveConfirmPending = false;
            toast("Колода сохранена", false);
            Refresh();
            return true;
        }

        /// <summary>
        /// Возвращает к столу; при несохранённых изменениях сначала предупреждает.
        /// </summary>
        public void Leave()
        {
            if (editor.IsDirty && !leaveConfirmPending)
            {
                leaveConfirmPending = true;
                toast("Изменения колоды не сохранены. Нажмите «К столу» ещё раз, чтобы выйти без сохранения", true);
                return;
            }

            Hide();
            close();
        }

        /// <summary>Показывает результат изменения колоды.</summary>
        /// <param name="result">Накапливаемый или возвращаемый результат операции.</param>
        private void Report(ActionResult result)
        {
            leaveConfirmPending = false;
            if (!result.Success)
            {
                toast(result.Reason, true);
            }

            Refresh();
        }

        /// <summary>Размещает на столе карты текущей страницы коллекции.</summary>
        private void ShowPage()
        {
            int pageCount = PageCount;
            page = Mathf.Clamp(page, 0, pageCount - 1);
            table.ShowPage(shown.Skip(page * table.PageSize).Take(table.PageSize).ToList());
            panel.SetPage(page, pageCount);
        }

        private int PageCount => Mathf.Max(1, Mathf.CeilToInt(shown.Count / (float)table.PageSize));

        /// <summary>Обновляет раскладку и панель редактора колоды.</summary>
        private void Refresh()
        {
            DeckRules rules = editor.Rules;
            foreach (CardDefinition card in shown)
            {
                table.SetCardState(card, editor.StatusOf(card.Id), editor.CountOf(card.Id), rules.MaxCopiesPerCard, card == selected);
            }

            table.ShowPreview(selected, selected != null && editor.StatusOf(selected.Id) == DeckCardStatus.Locked);
            panel.SetDetails(DescribeSelected(), selected != null,
                             selected != null && editor.CanAdd(selected.Id).Success, selected != null && editor.CanRemove(selected.Id).Success);

            DeckValidationResult validation = editor.Validate();
            string status = validation.IsValid
                ? editor.IsDirty ? "Колода готова к бою · изменения не сохранены" : "Колода готова к бою и сохранена"
                : validation.Issues[0].Message;
            panel.SetDeck($"{editor.TotalCards} карт · нужно {rules.MinDeckSize}–{rules.MaxDeckSize}", status, validation.IsValid, DeckRows());
        }

        /// <summary>Преобразует состав колоды в строки для панели.</summary>
        private List<DeckBuilderPanel.Row> DeckRows()
        {
            var rows = new List<DeckBuilderPanel.Row>();
            IEnumerable<CardDefinition> cards = editor.Entries.Select(entry => registry.Find(entry.cardId)).Where(card => card != null)
                                                      .OrderBy(card => card.Cost).ThenBy(card => card.DisplayName, StringComparer.CurrentCulture);
            foreach (CardDefinition card in cards)
            {
                rows.Add(new DeckBuilderPanel.Row(card.Id, $"{card.DisplayName}  ×{editor.CountOf(card.Id)}   <color=#B8A47FFF>{card.Cost}</color>", card == selected));
            }

            return rows;
        }

        /// <summary>Показывает свойства выбранной карты.</summary>
        private string DescribeSelected()
        {
            if (selected == null)
            {
                return "<i>Выберите карту на столе, чтобы увидеть её описание и добавить в колоду.</i>";
            }

            const string muted = "#B8A47FFF";
            var text = new StringBuilder();
            text.Append($"<size=26><b>{selected.DisplayName}</b></size>\n");
            text.Append($"<color={muted}><i>{selected.Role} · {BattleVisuals.FactionName(selected.Faction)}</i></color>\n");
            text.Append($"Стоимость {selected.Cost} · атака {selected.Attack} · здоровье {selected.Health}\n\n");
            text.Append(!selected.HasAbilities
                ? "<i>Без особой способности.</i>"
                : $"<b>{selected.ShortAbilityText}</b>\n{selected.AbilityText}");
            text.Append(editor.StatusOf(selected.Id) == DeckCardStatus.Locked
                ? "\n\n<color=#D88A78FF>Карта закрыта — её нельзя добавить в колоду.</color>"
                : $"\n\n<color={muted}>В колоде: {editor.CountOf(selected.Id)} из {editor.Rules.MaxCopiesPerCard}</color>");
            CardSetOption set = sets.Of(selected);
            if (set != null)
            {
                text.Append(set.IsUnlocked
                    ? $"\n<color={muted}>Набор «{set.Set.DisplayName}» · открыт</color>"
                    : $"\n<color=#D88A78FF>Набор «{set.Set.DisplayName}» · {set.UnlockHint}</color>");
            }

            return text.ToString();
        }

        /// <summary>Меняет страницу коллекции на указанное смещение.</summary>
        /// <param name="delta">Приращение обрабатываемой величины.</param>
        private void OnPage(int delta)
        {
            page += delta;
            ShowPage();
            Refresh();
        }

        /// <summary>Показывает карту из выбранной строки колоды.</summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        private void OnRowSelected(string cardId)
        {
            Select(registry.Find(cardId));
        }

        /// <summary>Убирает указанную карту из редактируемой колоды.</summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        private void OnRowRemove(string cardId)
        {
            Report(editor.Remove(cardId));
        }

        /// <summary>Проверяет и сохраняет текущую колоду.</summary>
        private void OnSave()
        {
            Save();
        }

        /// <summary>Подключает или снимает подписки редактора на интерфейс колоды.</summary>
        /// <param name="subscribe">Включает подписку при true и снимает её при false.</param>
        private void Subscribe(bool subscribe)
        {
            if (subscribe)
            {
                panel.AddRequested += AddSelected;
                panel.RemoveRequested += RemoveSelected;
                panel.RowSelected += OnRowSelected;
                panel.RowRemoveRequested += OnRowRemove;
                panel.SaveRequested += OnSave;
                panel.BackRequested += Leave;
                panel.PageRequested += OnPage;
            }
            else
            {
                panel.AddRequested -= AddSelected;
                panel.RemoveRequested -= RemoveSelected;
                panel.RowSelected -= OnRowSelected;
                panel.RowRemoveRequested -= OnRowRemove;
                panel.SaveRequested -= OnSave;
                panel.BackRequested -= Leave;
                panel.PageRequested -= OnPage;
            }
        }
    }
}
