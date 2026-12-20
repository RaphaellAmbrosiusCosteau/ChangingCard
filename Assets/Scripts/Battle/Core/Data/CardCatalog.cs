using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Карта, выведенная из игры: её прежний идентификатор и карта, которой она заменена в коллекции и колодах
    /// старых сохранений (пусто — карта просто убирается).
    /// </summary>
    [Serializable]
    public sealed class RetiredCardId
    {
        [Tooltip("Прежний идентификатор карты (как он записан в старых сохранениях).")]
        [SerializeField] private string oldId;

        [Tooltip("Идентификатор карты-замены. Пусто — карта убирается из коллекции и колоды без замены.")]
        [SerializeField] private string replacementId;

        /// <summary>
        /// Пустая запись (для сериализации).
        /// </summary>
        public RetiredCardId()
        {
        }

        /// <summary>
        /// Создаёт запись. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="old">Ранее действовавшее значение или объект.</param>
        /// <param name="replacement">Заменяющий идентификатор или объект.</param>
        public RetiredCardId(string old, string replacement)
        {
            oldId = old;
            replacementId = replacement;
        }

        /// <summary>Прежний идентификатор.</summary>
        public string OldId => oldId ?? string.Empty;

        /// <summary>Идентификатор замены (пусто — без замены).</summary>
        public string ReplacementId => replacementId ?? string.Empty;
    }

    /// <summary>
    /// Единый реестр всех определений карт игры: карты игрока, карты боссов и будущих наборов.
    /// Новый набор — это новые ассеты <see cref="CardDefinition"/> в этом списке; отдельной системы на набор не нужно.
    /// Список поддерживает генератор контента (ChangingCard/Battle/Update Card Catalog).
    /// Карты, выведенные из игры, в списке не остаются: их прежние Id перечислены в <see cref="RetiredCards"/> вместе с заменой,
    /// и по этой таблице <see cref="ProgressStore"/> переносит старые сохранения.
    /// </summary>
    [CreateAssetMenu(fileName = "CardCatalog", menuName = "ChangingCard/Battle/Card Catalog")]
    public sealed class CardCatalog : ScriptableObject
    {
        [Tooltip("Все определения карт. Идентификаторы должны быть уникальными и непустыми.")]
        [SerializeField] private List<CardDefinition> cards = new List<CardDefinition>();

        [Tooltip("Выведенные из игры карты: прежний Id и Id замены для переноса старых сохранений. Прежние Id не переиспользовать.")]
        [SerializeField] private List<RetiredCardId> retiredCards = new List<RetiredCardId>();

        /// <summary>Все определения карт (могут встречаться пустые ссылки — их отмечает проверка).</summary>
        public IReadOnlyList<CardDefinition> Cards => cards;

        /// <summary>Выведенные из игры карты (без пустых записей).</summary>
        public IReadOnlyList<RetiredCardId> RetiredCards => retiredCards != null ? retiredCards.FindAll(entry => entry != null && entry.OldId.Length > 0)
                                                                                 : new List<RetiredCardId>();

        /// <summary>
        /// Задаёт список карт. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newCards">Карты, участвующие в операции.</param>
        public void Configure(IEnumerable<CardDefinition> newCards)
        {
            cards = new List<CardDefinition>(newCards);
        }

        /// <summary>
        /// Задаёт таблицу выведенных карт. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="retired">Таблица идентификаторов выведенных из игры карт.</param>
        public void ConfigureRetired(IEnumerable<RetiredCardId> retired)
        {
            retiredCards = new List<RetiredCardId>(retired ?? new RetiredCardId[0]);
        }

        /// <summary>
        /// Создаёт реестр для поиска карт по идентификатору.
        /// </summary>
        public CardRegistry CreateRegistry()
        {
            return new CardRegistry(cards);
        }
    }
}
