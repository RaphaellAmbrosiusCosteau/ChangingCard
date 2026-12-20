using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Данные одной карты: имя, фракция, стоимость, атака, здоровье и способности.
    /// Основная способность — прежнее перечисление <see cref="CardAbility"/>; дополнительные собираются из данных
    /// (<see cref="CardAbilitySpec"/>: триггер, эффект, цель, ограничения). Меняются в Inspector без изменения игровой логики.
    /// </summary>
    [CreateAssetMenu(fileName = "Card", menuName = "ChangingCard/Battle/Card")]
    public sealed class CardDefinition : ScriptableObject
    {
        [Tooltip("Постоянный идентификатор карты для коллекции и сохранения. Не зависит от имени файла и названия; не менять после выпуска.")]
        [SerializeField] private string id;

        [Tooltip("Имя персонажа на карте.")]
        [SerializeField] private string displayName;

        [Tooltip("Короткая роль под портретом (например, «Тактик»).")]
        [SerializeField] private string role;

        [Tooltip("Фракция карты: только оформление (цвет, подпись). Коллекция и колоды игрока опираются на Id, а не на фракцию.")]
        [SerializeField] private Faction faction;

        [Tooltip("Стоимость розыгрыша в энергии.")]
        [SerializeField, Min(0)] private int cost = 1;

        [Tooltip("Атака.")]
        [SerializeField, Min(0)] private int attack = 1;

        [Tooltip("Здоровье.")]
        [SerializeField, Min(1)] private int health = 1;

        [Tooltip("Основная способность карты (готовый тип).")]
        [SerializeField] private CardAbility ability;

        [Tooltip("Сила способности (смысл зависит от типа).")]
        [SerializeField, Min(0)] private int abilityValue;

        [Tooltip("Дополнительные способности, собранные из данных: когда срабатывают, что делают, на кого направлены и как часто.")]
        [SerializeField] private List<CardAbilitySpec> abilities = new List<CardAbilitySpec>();

        [Tooltip("Собственный текст способностей. Если пусто — текст строится автоматически по их настройкам.")]
        [SerializeField] private string customAbilityText;

        [Tooltip("Иллюстрация карты.")]
        [SerializeField] private Texture2D portrait;

        /// <summary>Постоянный идентификатор (пусто — ещё не назначен).</summary>
        public string Id => id;

        /// <summary>Имя персонажа.</summary>
        public string DisplayName => displayName;

        /// <summary>Роль персонажа.</summary>
        public string Role => role;

        /// <summary>Фракция.</summary>
        public Faction Faction => faction;

        /// <summary>Стоимость в энергии.</summary>
        public int Cost => cost;

        /// <summary>Базовая атака.</summary>
        public int Attack => attack;

        /// <summary>Базовое здоровье.</summary>
        public int Health => health;

        /// <summary>Способность.</summary>
        public CardAbility Ability => ability;

        /// <summary>Сила способности.</summary>
        public int AbilityValue => abilityValue;

        /// <summary>Иллюстрация.</summary>
        public Texture2D Portrait => portrait;

        /// <summary>Дополнительные способности из данных.</summary>
        public IReadOnlyList<CardAbilitySpec> ExtraAbilities => abilities ?? (IReadOnlyList<CardAbilitySpec>)System.Array.Empty<CardAbilitySpec>();

        /// <summary>
        /// Все способности, которые выполняет <see cref="AbilitySystem"/>: основная (если она срабатывает по событию)
        /// и дополнительные. Постоянные модификаторы основной способности (броня, аура…) учитываются в расчёте боя.
        /// </summary>
        public IReadOnlyList<CardAbilitySpec> Abilities
        {
            get
            {
                var result = new List<CardAbilitySpec>();
                CardAbilitySpec legacy = LegacyAbilitySpecs.Create(ability, abilityValue);
                if (legacy != null)
                {
                    result.Add(legacy);
                }

                foreach (CardAbilitySpec extra in ExtraAbilities)
                {
                    if (extra != null && extra.Effect != AbilityEffectType.None)
                    {
                        result.Add(extra);
                    }
                }

                return result;
            }
        }

        /// <summary>Есть ли у карты хоть какая-то способность.</summary>
        public bool HasAbilities => ability != CardAbility.None || HasExtraAbilities;

        /// <summary>Текст способностей для карты и интерфейса (по строке на способность).</summary>
        public string AbilityText
        {
            get
            {
                if (!string.IsNullOrEmpty(customAbilityText))
                {
                    return customAbilityText;
                }

                var lines = new List<string>();
                string main = CardAbilityText.Describe(ability, abilityValue);
                if (!string.IsNullOrEmpty(main))
                {
                    lines.Add(main);
                }

                foreach (CardAbilitySpec extra in ExtraAbilities)
                {
                    if (extra != null && extra.Effect != AbilityEffectType.None)
                    {
                        lines.Add(extra.Describe());
                    }
                }

                return string.Join("\n", lines);
            }
        }

        /// <summary>Короткая фраза способности для лицевой стороны карты; собственный текст используется как есть.</summary>
        public string ShortAbilityText
        {
            get
            {
                if (!string.IsNullOrEmpty(customAbilityText))
                {
                    return customAbilityText;
                }

                if (ability != CardAbility.None)
                {
                    return CardAbilityText.Short(ability, abilityValue);
                }

                foreach (CardAbilitySpec extra in ExtraAbilities)
                {
                    if (extra != null && extra.Effect != AbilityEffectType.None)
                    {
                        return AbilitySpecText.Short(extra);
                    }
                }

                return string.Empty;
            }
        }

        private bool HasExtraAbilities
        {
            get
            {
                foreach (CardAbilitySpec extra in ExtraAbilities)
                {
                    if (extra != null && extra.Effect != AbilityEffectType.None)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// Задаёт все параметры карты. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newName">Имя определяемого объекта.</param>
        /// <param name="newRole">Новая роль карты.</param>
        /// <param name="newFaction">Фракция карты или колоды.</param>
        /// <param name="newCost">Стоимость розыгрыша карты или оценки действия.</param>
        /// <param name="newAttack">Значение атаки.</param>
        /// <param name="newHealth">Текущее здоровье.</param>
        /// <param name="newAbility">Способность карты.</param>
        /// <param name="newAbilityValue">Числовой параметр настраиваемой способности.</param>
        public void Configure(string newName, string newRole, Faction newFaction, int newCost, int newAttack, int newHealth,
                              CardAbility newAbility = CardAbility.None, int newAbilityValue = 0)
        {
            displayName = newName;
            role = newRole;
            faction = newFaction;
            cost = Mathf.Max(0, newCost);
            attack = Mathf.Max(0, newAttack);
            health = Mathf.Max(1, newHealth);
            ability = newAbility;
            abilityValue = Mathf.Max(0, newAbilityValue);
        }

        /// <summary>
        /// Задаёт дополнительные способности. Используется тестами и генератором временных данных.
        /// </summary>
        /// <param name="specs">Способности.</param>
        public void ConfigureAbilities(params CardAbilitySpec[] specs)
        {
            abilities = new List<CardAbilitySpec>(specs ?? System.Array.Empty<CardAbilitySpec>());
        }

        /// <summary>
        /// Задаёт постоянный идентификатор. Генератор контента вызывает его только для карт без Id,
        /// чтобы уже назначенные идентификаторы не менялись; тесты — для карт в памяти.
        /// </summary>
        /// <param name="newId">Идентификатор.</param>
        public void AssignId(string newId)
        {
            id = newId;
        }

        /// <summary>
        /// Назначает иллюстрацию карты.
        /// </summary>
        /// <param name="texture">Текстура портрета.</param>
        public void SetPortrait(Texture2D texture)
        {
            portrait = texture;
        }
    }
}
