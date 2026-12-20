using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Тематический набор карт: название, описание и ссылки на существующие определения карт из <see cref="CardCatalog"/>
    /// (копий карт набор не создаёт — одна и та же карта может входить в колоду босса и в набор).
    /// Набор открывается как награда босса: босс ссылается на него в <see cref="BossDefinition.RewardCardSet"/>.
    /// Открытый набор добавляет свои карты в коллекцию игрока; колоду можно собирать из любых открытых карт,
    /// независимо от набора. Новый набор — новый ассет, назначенный награде босса; код менять не нужно.
    /// </summary>
    [CreateAssetMenu(fileName = "CardSet", menuName = "ChangingCard/Battle/Card Set")]
    public sealed class CardSetDefinition : ScriptableObject
    {
        [Tooltip("Постоянный идентификатор для сохранения прогресса. Не менять после выпуска.")]
        [SerializeField] private string id;

        [Tooltip("Название набора в интерфейсе.")]
        [SerializeField] private string displayName;

        [Tooltip("Описание набора.")]
        [SerializeField, TextArea(2, 4)] private string description;

        [Tooltip("Карты набора — существующие определения карт из реестра. Порядок — порядок показа.")]
        [SerializeField] private List<CardDefinition> cards = new List<CardDefinition>();

        /// <summary>Идентификатор.</summary>
        public string Id => id;

        /// <summary>Название.</summary>
        public string DisplayName => displayName;

        /// <summary>Описание.</summary>
        public string Description => description;

        /// <summary>
        /// Карты набора в порядке показа, без пустых ссылок и повторов.
        /// </summary>
        public IReadOnlyList<CardDefinition> Cards
        {
            get
            {
                var result = new List<CardDefinition>();
                foreach (CardDefinition card in cards)
                {
                    if (card != null && !result.Contains(card))
                    {
                        result.Add(card);
                    }
                }

                return result;
            }
        }

        /// <summary>
        /// Входит ли карта в набор.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public bool Contains(CardDefinition card)
        {
            return card != null && cards.Contains(card);
        }

        /// <summary>
        /// Задаёт содержимое набора. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newId">Идентификатор записи.</param>
        /// <param name="newName">Имя определяемого объекта.</param>
        /// <param name="newDescription">Подробное описание.</param>
        /// <param name="newCards">Карты, участвующие в операции.</param>
        public void Configure(string newId, string newName, string newDescription, IEnumerable<CardDefinition> newCards)
        {
            id = newId;
            displayName = newName;
            description = newDescription;
            cards = new List<CardDefinition>(newCards);
        }
    }
}
