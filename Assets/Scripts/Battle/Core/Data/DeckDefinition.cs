using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Колода: название и состав (карта и число копий).
    /// </summary>
    [CreateAssetMenu(fileName = "Deck", menuName = "ChangingCard/Battle/Deck")]
    public sealed class DeckDefinition : ScriptableObject
    {
        /// <summary>
        /// Строка состава колоды.
        /// </summary>
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Карта.")]
            [SerializeField] private CardDefinition card;

            [Tooltip("Число копий в колоде.")]
            [SerializeField, Min(0)] private int copies = 2;

            /// <summary>
            /// Создаёт строку состава.
            /// </summary>
            /// <param name="card">Игровой экземпляр карты.</param>
            /// <param name="copies">Число копий карты.</param>
            public Entry(CardDefinition card, int copies)
            {
                this.card = card;
                this.copies = copies;
            }

            /// <summary>Карта.</summary>
            public CardDefinition Card => card;

            /// <summary>Число копий.</summary>
            public int Copies => copies;
        }

        [Tooltip("Название колоды в интерфейсе.")]
        [SerializeField] private string displayName;

        [Tooltip("Фракция колоды (для оформления).")]
        [SerializeField] private Faction faction;

        [Tooltip("Состав колоды.")]
        [SerializeField] private List<Entry> entries = new List<Entry>();

        /// <summary>Название колоды.</summary>
        public string DisplayName => displayName;

        /// <summary>Фракция колоды.</summary>
        public Faction Faction => faction;

        /// <summary>Состав колоды.</summary>
        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>
        /// Задаёт название, фракцию и состав колоды. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newName">Имя определяемого объекта.</param>
        /// <param name="newFaction">Фракция карты или колоды.</param>
        /// <param name="newEntries">Новый набор строк колоды.</param>
        public void Configure(string newName, Faction newFaction, IEnumerable<Entry> newEntries)
        {
            displayName = newName;
            faction = newFaction;
            entries = new List<Entry>(newEntries);
        }

        /// <summary>
        /// Разворачивает состав в список карт с учётом копий.
        /// </summary>
        /// <returns>Все карты колоды.</returns>
        public List<CardDefinition> ExpandCards()
        {
            var result = new List<CardDefinition>();
            foreach (Entry entry in entries)
            {
                if (entry == null || entry.Card == null)
                {
                    continue;
                }

                for (int i = 0; i < entry.Copies; i++)
                {
                    result.Add(entry.Card);
                }
            }

            return result;
        }
    }
}
