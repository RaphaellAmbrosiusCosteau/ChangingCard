using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Одна фаза боя с боссом: название, описание, собственный сегмент здоровья, оформление, поведение босса
    /// (ограничения розыгрыша и веса решений ИИ) и особые правила.
    /// Это только данные из <see cref="BossDefinition"/>: какая фаза идёт в бою, решает <see cref="BossPhaseTracker"/>,
    /// а показывает фазу интерфейс боя.
    /// </summary>
    [Serializable]
    public sealed class BossPhaseDefinition
    {
        /// <summary>Здоровье фазы по умолчанию (временное значение для баланса).</summary>
        public const int DefaultHealth = 15;

        [Tooltip("Название фазы (показывается при переходе).")]
        [SerializeField] private string displayName;

        [Tooltip("Описание фазы.")]
        [SerializeField, TextArea(2, 4)] private string description;

        [Tooltip("Здоровье фазы — отдельный сегмент. Излишек урона на следующую фазу не переносится.")]
        [SerializeField, Min(1)] private int maxHealth = DefaultHealth;

        [Tooltip("Оформление фазы: портрет, подпись состояния, цвет сегмента здоровья, реплика при переходе.")]
        [SerializeField] private BossPhaseVisuals visuals = new BossPhaseVisuals();

        [Tooltip("Поведение босса в этой фазе: сколько карт он разыгрывает и держит на поле, насколько охотно атакует и защищается.")]
        [SerializeField] private BossBehaviour behaviour = new BossBehaviour();

        [Tooltip("Особые правила фазы (способности босса, поведение ИИ, события). Пусто — фаза без особых правил.")]
        [SerializeField] private List<BossPhaseRule> rules = new List<BossPhaseRule>();

        /// <summary>
        /// Пустая фаза (для сериализации).
        /// </summary>
        public BossPhaseDefinition()
        {
        }

        /// <summary>
        /// Создаёт фазу. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="name">Имя определяемого объекта.</param>
        /// <param name="newDescription">Подробное описание.</param>
        /// <param name="health">Текущее здоровье.</param>
        /// <param name="look">Параметры изображения персонажа.</param>
        /// <param name="phaseRules">Правила особых событий фазы.</param>
        public BossPhaseDefinition(string name, string newDescription, int health, BossPhaseVisuals look = null, params BossPhaseRule[] phaseRules)
            : this(name, newDescription, health, look, null, phaseRules)
        {
        }

        /// <summary>
        /// Создаёт фазу с поведением босса. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="name">Имя определяемого объекта.</param>
        /// <param name="newDescription">Подробное описание.</param>
        /// <param name="health">Текущее здоровье.</param>
        /// <param name="look">Параметры изображения персонажа.</param>
        /// <param name="bossBehaviour">Параметры решений и ограничений босса.</param>
        /// <param name="phaseRules">Правила особых событий фазы.</param>
        public BossPhaseDefinition(string name, string newDescription, int health, BossPhaseVisuals look, BossBehaviour bossBehaviour,
                                   params BossPhaseRule[] phaseRules)
        {
            displayName = name;
            description = newDescription;
            maxHealth = Mathf.Max(1, health);
            visuals = look ?? new BossPhaseVisuals();
            behaviour = bossBehaviour ?? new BossBehaviour();
            rules = new List<BossPhaseRule>(phaseRules ?? new BossPhaseRule[0]);
        }

        /// <summary>Название.</summary>
        public string DisplayName => displayName ?? string.Empty;

        /// <summary>Описание.</summary>
        public string Description => description ?? string.Empty;

        /// <summary>Здоровье сегмента фазы (не меньше 1).</summary>
        public int MaxHealth => Mathf.Max(1, maxHealth);

        /// <summary>Оформление.</summary>
        public BossPhaseVisuals Visuals => visuals ??= new BossPhaseVisuals();

        /// <summary>Поведение босса в фазе (не настроено — поведение по умолчанию).</summary>
        public BossBehaviour Behaviour => behaviour ??= new BossBehaviour();

        /// <summary>
        /// Задаёт особые правила фазы. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="phaseRules">Правила особых событий фазы.</param>
        public void ConfigureRules(IEnumerable<BossPhaseRule> phaseRules)
        {
            rules = new List<BossPhaseRule>(phaseRules ?? new BossPhaseRule[0]);
        }

        /// <summary>Особые правила фазы (без пустых ссылок).</summary>
        public IReadOnlyList<BossPhaseRule> Rules
        {
            get
            {
                var result = new List<BossPhaseRule>();
                if (rules != null)
                {
                    result.AddRange(rules.FindAll(rule => rule != null));
                }

                return result;
            }
        }
    }

    /// <summary>
    /// Оформление фазы босса. Только данные: применяет их интерфейс боя.
    /// Пустые поля заменяются значениями по умолчанию (основной портрет босса, белый оттенок, название фазы).
    /// </summary>
    [Serializable]
    public sealed class BossPhaseVisuals
    {
        /// <summary>Цвет сегмента здоровья по умолчанию.</summary>
        public static readonly Color DefaultBarColor = new Color(0.70f, 0.20f, 0.16f, 1f);

        [Tooltip("Портрет босса в этой фазе. Пусто — основной портрет босса.")]
        [SerializeField] private Texture2D portrait;

        [Tooltip("Оттенок портрета (временная замена отдельным портретам фаз).")]
        [SerializeField] private Color portraitTint = Color.white;

        [Tooltip("Короткая подпись состояния рядом с именем босса. Пусто — название фазы.")]
        [SerializeField] private string stateLabel;

        [Tooltip("Цвет сегмента здоровья фазы.")]
        [SerializeField] private Color barColor = DefaultBarColor;

        [Tooltip("Короткая реплика босса при переходе в эту фазу (у первой фазы не показывается).")]
        [SerializeField, TextArea(1, 3)] private string transitionLine;

        /// <summary>
        /// Оформление по умолчанию.
        /// </summary>
        public BossPhaseVisuals()
        {
        }

        /// <summary>
        /// Создаёт оформление. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newPortrait">Текстура портрета для новой фазы.</param>
        /// <param name="tint">Оттенок оформления.</param>
        /// <param name="label">Текстовая подпись.</param>
        /// <param name="bar">Прямоугольник шкалы.</param>
        /// <param name="line">Линия или надпись, которую требуется обработать.</param>
        public BossPhaseVisuals(Texture2D newPortrait, Color tint, string label, Color bar, string line)
        {
            portrait = newPortrait;
            portraitTint = tint;
            stateLabel = label;
            barColor = bar;
            transitionLine = line;
        }

        /// <summary>Собственный портрет фазы (может отсутствовать).</summary>
        public Texture2D Portrait => portrait;

        /// <summary>Оттенок портрета; прозрачный (не заданный) — белый.</summary>
        public Color PortraitTint => portraitTint.a > 0f ? portraitTint : Color.white;

        /// <summary>Подпись состояния (может быть пустой).</summary>
        public string StateLabel => stateLabel ?? string.Empty;

        /// <summary>Цвет сегмента здоровья; прозрачный (не заданный) — цвет по умолчанию.</summary>
        public Color BarColor => barColor.a > 0f ? barColor : DefaultBarColor;

        /// <summary>Реплика при переходе (может быть пустой).</summary>
        public string TransitionLine => transitionLine ?? string.Empty;

        /// <summary>
        /// Портрет фазы, а если его нет — переданный основной портрет босса.
        /// </summary>
        /// <param name="bossPortrait">Текстура или представление портрета босса.</param>
        public Texture2D ResolvePortrait(Texture2D bossPortrait)
        {
            return portrait != null ? portrait : bossPortrait;
        }
    }
}
