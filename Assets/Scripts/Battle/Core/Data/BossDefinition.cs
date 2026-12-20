using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Особая способность босса.
    /// </summary>
    public enum BossAbilityType
    {
        /// <summary>Самая ценная из карт босса под угрозой получает щит N до конца раунда.</summary>
        ShieldThreatened = 0
    }

    /// <summary>
    /// Босс: фазы боя (у каждой — свой сегмент здоровья и оформление), колода, особая способность и награда за первую
    /// победу над ним (тематический набор карт и уникальный активный предмет), а также описание, сцена боя и условие
    /// открытия для выбора противника в главном меню. Награду выдаёт <see cref="BossRewards"/> по этим данным; правила боя о ней не знают.
    /// Босс без заданных фаз (старые данные) сражается в одной фазе со здоровьем <see cref="Health"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "Boss", menuName = "ChangingCard/Battle/Boss")]
    public sealed class BossDefinition : ScriptableObject
    {
        [Tooltip("Постоянный идентификатор для сохранения прогресса.")]
        [SerializeField] private string id;

        [Tooltip("Имя босса.")]
        [SerializeField] private string displayName;

        [Tooltip("Короткий титул под именем.")]
        [SerializeField] private string title;

        [Tooltip("Здоровье босса без фаз: используется, только если список фаз пуст (одна фаза с этим здоровьем).")]
        [SerializeField, Min(1)] private int health = 25;

        [Tooltip("Фазы боя по порядку. Победа — после исчерпания последней фазы.")]
        [SerializeField] private List<BossPhaseDefinition> phases = new List<BossPhaseDefinition>();

        [Tooltip("Собственная колода босса.")]
        [SerializeField] private DeckDefinition deck;

        [Header("Ability")]
        [Tooltip("Тип особой способности.")]
        [SerializeField] private BossAbilityType abilityType;

        [Tooltip("Название способности.")]
        [SerializeField] private string abilityName;

        [Tooltip("Описание способности.")]
        [SerializeField] private string abilityDescription;

        [Tooltip("Сила способности.")]
        [SerializeField, Min(0)] private int abilityAmount = 3;

        [Tooltip("Сколько раундов способность недоступна после применения.")]
        [SerializeField, Min(0)] private int abilityCooldown = 2;

        [Header("Reward")]
        [Tooltip("Постоянный идентификатор награды для сохранения (выдаётся один раз). Пусто — «<Id босса>.reward». Не менять после выпуска.")]
        [SerializeField] private string rewardId;

        [Tooltip("Тематический набор карт, открываемый после первой победы (необязательно).")]
        [SerializeField] private CardSetDefinition rewardCardSet;

        [Tooltip("Уникальный активный предмет, открываемый после первой победы (необязательно).")]
        [SerializeField] private ActiveItemDefinition rewardItem;

        [Tooltip("Описание награды для экрана награды и выбора противника.")]
        [SerializeField, TextArea(2, 4)] private string rewardDescription;

        [Tooltip("Портрет босса.")]
        [SerializeField] private Texture2D portrait;

        [Header("Menu")]
        [Tooltip("Краткое описание противника для выбора босса в главном меню.")]
        [SerializeField, TextArea(2, 4)] private string description;

        [Tooltip("Сцена (из Build Settings), в которой проходит бой с этим боссом.")]
        [SerializeField] private string sceneName = "Saloon";

        [Tooltip("Босс открыт, когда побеждены все перечисленные боссы (пусто — открыт сразу).")]
        [SerializeField] private List<BossDefinition> requiredBosses = new List<BossDefinition>();

        /// <summary>Идентификатор.</summary>
        public string Id => id;

        /// <summary>Имя.</summary>
        public string DisplayName => displayName;

        /// <summary>Титул.</summary>
        public string Title => title;

        /// <summary>Здоровье босса без фаз (для данных, где фазы не заданы).</summary>
        public int Health => health;

        /// <summary>Заданы ли фазы в данных.</summary>
        public bool HasConfiguredPhases => phases != null && phases.Exists(phase => phase != null);

        /// <summary>
        /// Фазы боя по порядку (без пустых ссылок). Если фазы не заданы — одна фаза со здоровьем <see cref="Health"/>.
        /// </summary>
        public IReadOnlyList<BossPhaseDefinition> Phases
        {
            get
            {
                var result = new List<BossPhaseDefinition>();
                if (phases != null)
                {
                    result.AddRange(phases.FindAll(phase => phase != null));
                }

                if (result.Count == 0)
                {
                    result.Add(new BossPhaseDefinition(displayName, description, health));
                }

                return result;
            }
        }

        /// <summary>Здоровье всех фаз вместе.</summary>
        public int TotalHealth
        {
            get
            {
                int total = 0;
                foreach (BossPhaseDefinition phase in Phases)
                {
                    total += phase.MaxHealth;
                }

                return total;
            }
        }

        /// <summary>Колода.</summary>
        public DeckDefinition Deck => deck;

        /// <summary>Тип способности.</summary>
        public BossAbilityType AbilityType => abilityType;

        /// <summary>Название способности.</summary>
        public string AbilityName => abilityName;

        /// <summary>Описание способности.</summary>
        public string AbilityDescription => abilityDescription;

        /// <summary>Сила способности.</summary>
        public int AbilityAmount => abilityAmount;

        /// <summary>Перезарядка способности.</summary>
        public int AbilityCooldown => abilityCooldown;

        /// <summary>
        /// Идентификатор награды: заданный, иначе «&lt;Id босса&gt;.reward» (пусто, если у босса нет Id).
        /// </summary>
        public string RewardId => !string.IsNullOrEmpty(rewardId) ? rewardId : string.IsNullOrEmpty(id) ? string.Empty : id + ".reward";

        /// <summary>Набор карт — награда (может отсутствовать).</summary>
        public CardSetDefinition RewardCardSet => rewardCardSet;

        /// <summary>Предмет-награда (может отсутствовать).</summary>
        public ActiveItemDefinition RewardItem => rewardItem;

        /// <summary>Описание награды.</summary>
        public string RewardDescription => rewardDescription;

        /// <summary>Есть ли у босса награда.</summary>
        public bool HasReward => rewardCardSet != null || rewardItem != null;

        /// <summary>Портрет.</summary>
        public Texture2D Portrait => portrait;

        /// <summary>Краткое описание для меню.</summary>
        public string Description => description;

        /// <summary>Сцена боя.</summary>
        public string SceneName => sceneName;

        /// <summary>Боссы, которых нужно победить, чтобы открыть этого.</summary>
        public IReadOnlyList<BossDefinition> RequiredBosses => requiredBosses;

        /// <summary>
        /// Задаёт параметры босса. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newId">Идентификатор записи.</param>
        /// <param name="newName">Имя определяемого объекта.</param>
        /// <param name="newTitle">Заголовок элемента.</param>
        /// <param name="newHealth">Текущее здоровье.</param>
        /// <param name="newDeck">Колода или её состав.</param>
        /// <param name="newAbilityName">Название настраиваемой способности.</param>
        /// <param name="newAbilityDescription">Описание настраиваемой способности.</param>
        /// <param name="newAbilityAmount">Величина эффекта настраиваемой способности.</param>
        /// <param name="newAbilityCooldown">Период восстановления настраиваемой способности.</param>
        /// <param name="newReward">Набор карт, назначаемый наградой.</param>
        public void Configure(string newId, string newName, string newTitle, int newHealth, DeckDefinition newDeck,
                              string newAbilityName, string newAbilityDescription, int newAbilityAmount, int newAbilityCooldown,
                              ActiveItemDefinition newReward)
        {
            id = newId;
            displayName = newName;
            title = newTitle;
            health = Mathf.Max(1, newHealth);
            deck = newDeck;
            abilityType = BossAbilityType.ShieldThreatened;
            abilityName = newAbilityName;
            abilityDescription = newAbilityDescription;
            abilityAmount = Mathf.Max(0, newAbilityAmount);
            abilityCooldown = Mathf.Max(0, newAbilityCooldown);
            rewardItem = newReward;
        }

        /// <summary>
        /// Задаёт фазы боя. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newPhases">Упорядоченные определения фаз противника.</param>
        public void ConfigurePhases(IEnumerable<BossPhaseDefinition> newPhases)
        {
            phases = newPhases != null ? new List<BossPhaseDefinition>(newPhases) : new List<BossPhaseDefinition>();
        }

        /// <summary>
        /// Назначает портрет босса.
        /// </summary>
        /// <param name="texture">Текстура оформления объекта.</param>
        public void SetPortrait(Texture2D texture)
        {
            portrait = texture;
        }

        /// <summary>
        /// Задаёт награду за первую победу (предмет-награду тоже). Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newRewardId">Стабильный идентификатор награды.</param>
        /// <param name="cardSet">Тематический набор карт.</param>
        /// <param name="item">Определение предмета.</param>
        /// <param name="newDescription">Подробное описание.</param>
        public void ConfigureReward(string newRewardId, CardSetDefinition cardSet, ActiveItemDefinition item, string newDescription)
        {
            rewardId = newRewardId;
            rewardCardSet = cardSet;
            rewardItem = item;
            rewardDescription = newDescription;
        }

        /// <summary>
        /// Задаёт данные для выбора босса в меню. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newDescription">Подробное описание.</param>
        /// <param name="newSceneName">Имя сцены, назначаемой противнику.</param>
        /// <param name="required">Требуемое количество или условие.</param>
        public void ConfigureMenu(string newDescription, string newSceneName, IEnumerable<BossDefinition> required = null)
        {
            description = newDescription;
            sceneName = newSceneName;
            requiredBosses = required != null ? new List<BossDefinition>(required) : new List<BossDefinition>();
        }
    }
}
