using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Отношение карты коллекции к собираемой колоде — для пометок на столе.
    /// </summary>
    public enum DeckCardStatus
    {
        /// <summary>Карты нет в игре.</summary>
        Unknown = 0,

        /// <summary>Карта не открыта: добавить нельзя.</summary>
        Locked = 1,

        /// <summary>Открыта, но не добавлена.</summary>
        NotInDeck = 2,

        /// <summary>В колоде меньше максимума копий.</summary>
        InDeck = 3,

        /// <summary>В колоде максимум копий.</summary>
        AtMaximum = 4
    }

    /// <summary>
    /// Сборка личной колоды: добавление и удаление карт с проверкой правил при каждом действии,
    /// итоговая проверка перед сохранением и боем. Интерфейс только показывает состояние и передаёт сюда нажатия,
    /// поэтому ограничения (только открытые карты, лимит копий, размер колоды) соблюдаются независимо от него.
    /// </summary>
    public sealed class DeckEditor
    {
        private readonly CardRegistry registry;
        private readonly CardCollection collection;
        private readonly DeckValidator validator;
        private readonly DeckList deck;

        /// <summary>
        /// Начинает сборку.
        /// </summary>
        /// <param name="registry">Реестр всех карт.</param>
        /// <param name="collection">Коллекция игрока.</param>
        /// <param name="rules">Правила состава.</param>
        /// <param name="initial">Исходный состав (копируется; исходный объект не меняется).</param>
        /// <param name="changedOnLoad">Состав отличается от сохранённого (например, из него убраны недопустимые карты).</param>
        public DeckEditor(CardRegistry registry, CardCollection collection, DeckRules rules, DeckList initial, bool changedOnLoad = false)
        {
            this.registry = registry;
            this.collection = collection;
            Rules = rules;
            validator = new DeckValidator(rules, registry);
            deck = new DeckList(initial != null ? initial.ToEntries() : null);
            IsDirty = changedOnLoad;
        }

        /// <summary>Правила состава.</summary>
        public DeckRules Rules { get; }

        /// <summary>Коллекция игрока.</summary>
        public CardCollection Collection => collection;

        /// <summary>Строки текущего состава.</summary>
        public IReadOnlyList<DeckCardEntry> Entries => deck.Entries;

        /// <summary>Всего карт в колоде.</summary>
        public int TotalCards => deck.TotalCards;

        /// <summary>Есть ли изменения после последнего сохранения.</summary>
        public bool IsDirty { get; private set; }

        /// <summary>
        /// Сколько копий карты в колоде.
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public int CountOf(string cardId)
        {
            return deck.CountOf(cardId);
        }

        /// <summary>
        /// Пометка карты: закрыта, не добавлена, в колоде или в колоде максимум копий.
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public DeckCardStatus StatusOf(string cardId)
        {
            if (string.IsNullOrEmpty(cardId) || registry.Find(cardId) == null)
            {
                return DeckCardStatus.Unknown;
            }

            if (!collection.Contains(cardId))
            {
                return DeckCardStatus.Locked;
            }

            int copies = deck.CountOf(cardId);
            return copies <= 0 ? DeckCardStatus.NotInDeck : copies >= Rules.MaxCopiesPerCard ? DeckCardStatus.AtMaximum : DeckCardStatus.InDeck;
        }

        /// <summary>
        /// Можно ли добавить ещё одну копию карты.
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public ActionResult CanAdd(string cardId)
        {
            if (string.IsNullOrEmpty(cardId))
            {
                return ActionResult.Fail("Карта не выбрана");
            }

            CardDefinition card = registry.Find(cardId);
            if (card == null)
            {
                return ActionResult.Fail($"Карты «{cardId}» нет в игре");
            }

            if (!collection.Contains(cardId))
            {
                return ActionResult.Fail($"Карта «{card.DisplayName}» ещё не открыта");
            }

            if (deck.CountOf(cardId) >= Rules.MaxCopiesPerCard)
            {
                return ActionResult.Fail($"«{card.DisplayName}»: не больше {Rules.MaxCopiesPerCard} копий в колоде");
            }

            if (deck.TotalCards >= Rules.MaxDeckSize)
            {
                return ActionResult.Fail($"В колоде уже {Rules.MaxDeckSize} карт — это максимум");
            }

            return ActionResult.Ok;
        }

        /// <summary>
        /// Добавляет копию карты, если это разрешено правилами.
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public ActionResult Add(string cardId)
        {
            ActionResult result = CanAdd(cardId);
            if (result.Success)
            {
                deck.Add(cardId, 1);
                IsDirty = true;
            }

            return result;
        }

        /// <summary>
        /// Можно ли убрать копию карты.
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public ActionResult CanRemove(string cardId)
        {
            return deck.CountOf(cardId) > 0 ? ActionResult.Ok : ActionResult.Fail("Этой карты нет в колоде");
        }

        /// <summary>
        /// Убирает копию карты.
        /// </summary>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public ActionResult Remove(string cardId)
        {
            ActionResult result = CanRemove(cardId);
            if (result.Success)
            {
                deck.Remove(cardId);
                IsDirty = true;
            }

            return result;
        }

        /// <summary>
        /// Проверяет текущий состав.
        /// </summary>
        public DeckValidationResult Validate()
        {
            return validator.Validate(deck, collection);
        }

        /// <summary>
        /// Можно ли сохранить колоду и начать с ней бой: состав соответствует всем правилам.
        /// </summary>
        public ActionResult CanConfirm()
        {
            DeckValidationResult validation = Validate();
            return validation.IsValid ? ActionResult.Ok : ActionResult.Fail(validation.Issues[0].Message);
        }

        /// <summary>
        /// Копия текущего состава (для сохранения).
        /// </summary>
        public DeckList Snapshot()
        {
            return new DeckList(deck.ToEntries());
        }

        /// <summary>
        /// Готовит колоду к бою; при нарушении правил возвращает null и причину.
        /// </summary>
        /// <param name="result">Накапливаемый или возвращаемый результат операции.</param>
        public BattleDeck PrepareBattleDeck(out ActionResult result)
        {
            if (!BattleDeck.TryCreate(deck, registry, collection, Rules, out BattleDeck battleDeck, out DeckValidationResult validation))
            {
                result = ActionResult.Fail(validation.Issues[0].Message);
                return null;
            }

            result = ActionResult.Ok;
            return battleDeck;
        }

        /// <summary>
        /// Отмечает, что текущий состав сохранён.
        /// </summary>
        public void MarkSaved()
        {
            IsDirty = false;
        }
    }
}
