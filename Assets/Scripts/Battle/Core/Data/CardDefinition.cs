using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>Редактируемое определение карты с постоянным идентификатором, портретом и базовыми характеристиками.</summary>
    [CreateAssetMenu(fileName = "Card", menuName = "ChangingCard/Battle/Card")]
    public sealed class CardDefinition : ScriptableObject
    {
        [Tooltip("Постоянный идентификатор карты. Не зависит от имени файла и названия.")]
        [SerializeField] private string id;

        [SerializeField] private string displayName;
        [SerializeField] private string role;
        [SerializeField] private Faction faction;
        [SerializeField, Min(0)] private int cost = 1;
        [SerializeField, Min(0)] private int attack = 1;
        [SerializeField, Min(1)] private int health = 1;
        [SerializeField] private Texture2D portrait;

        /// <summary>Постоянный идентификатор карты.</summary>
        public string Id => id;

        /// <summary>Имя персонажа.</summary>
        public string DisplayName => displayName;

        /// <summary>Короткая роль персонажа.</summary>
        public string Role => role;

        /// <summary>Фракция, указанная в исходных данных карты.</summary>
        public Faction Faction => faction;

        /// <summary>Стоимость розыгрыша.</summary>
        public int Cost => cost;

        /// <summary>Базовая атака.</summary>
        public int Attack => attack;

        /// <summary>Базовое здоровье.</summary>
        public int Health => health;

        /// <summary>Портрет на лицевой стороне карты.</summary>
        public Texture2D Portrait => portrait;

        /// <summary>Задаёт данные карты и ограничивает характеристики допустимыми значениями.</summary>
        /// <param name="newName">Имя персонажа.</param>
        /// <param name="newRole">Короткая роль персонажа.</param>
        /// <param name="newFaction">Фракция карты.</param>
        /// <param name="newCost">Стоимость розыгрыша.</param>
        /// <param name="newAttack">Базовая атака.</param>
        /// <param name="newHealth">Базовое здоровье.</param>
        public void Configure(string newName, string newRole, Faction newFaction, int newCost, int newAttack, int newHealth)
        {
            displayName = newName;
            role = newRole;
            faction = newFaction;
            cost = Mathf.Max(0, newCost);
            attack = Mathf.Max(0, newAttack);
            health = Mathf.Max(1, newHealth);
        }

        /// <summary>Назначает карте постоянный идентификатор.</summary>
        /// <param name="newId">Идентификатор карты.</param>
        public void AssignId(string newId)
        {
            id = newId;
        }

        /// <summary>Назначает иллюстрацию карты.</summary>
        /// <param name="texture">Текстура портрета.</param>
        public void SetPortrait(Texture2D texture)
        {
            portrait = texture;
        }
    }
}
