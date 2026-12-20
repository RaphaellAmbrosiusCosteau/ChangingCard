using UnityEditor;
using UnityEngine;

namespace ChangingCard.Battle.EditorTools
{
    /// <summary>
    /// Фазы боссов: заполняет фазы босса салуна, если они ещё не заданы (три фазы по
    /// <see cref="BossPhaseDefinition.DefaultHealth"/> здоровья — временное значение для баланса). Новых портретов нет:
    /// все фазы используют основной портрет босса с разным оттенком. Поведение босса по фазам: не больше 3 карт на поле,
    /// 2 розыгрыша за раунд (в последней фазе — 3), с каждой фазой агрессивнее. Заданные вручную фазы не перезаписываются,
    /// поэтому команду можно запускать повторно; Id босса, награды и остальные поля не меняются.
    /// </summary>
    public static class BossPhaseSetup
    {
        private const string BossPath = BattleContentGenerator.Root + "/Data/Bosses/Boss_SaloonOwner.asset";

        /// <summary>
        /// Задаёт фазы босса салуна, если их нет.
        /// </summary>
        [MenuItem("ChangingCard/Battle/Setup Boss Phases")]
        public static void SetupPhases()
        {
            var boss = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossPath);
            if (boss == null)
            {
                Debug.LogError($"{nameof(BossPhaseSetup)}: нет босса салуна — сначала ChangingCard/Battle/Generate Battle Content.");
                return;
            }

            if (boss.HasConfiguredPhases)
            {
                Debug.Log($"{nameof(BossPhaseSetup)}: фазы босса «{boss.DisplayName}» уже заданы ({boss.Phases.Count}) — без изменений.");
                return;
            }

            int health = BossPhaseDefinition.DefaultHealth;
            boss.ConfigurePhases(new[]
            {
                new BossPhaseDefinition("Хозяйка салуна", "Долли держит лицо и играет по правилам заведения.", health,
                    new BossPhaseVisuals(null, Color.white, "держит лицо", new Color(0.70f, 0.20f, 0.16f, 1f), string.Empty),
                    new BossBehaviour(2, 3, 1f, 1.3f, 0.8f)),
                new BossPhaseDefinition("Взведённый курок", "Улыбка исчезла: хозяйка больше не шутит.", health,
                    new BossPhaseVisuals(null, new Color(1f, 0.70f, 0.52f, 1f), "взвела курок", new Color(0.88f, 0.48f, 0.14f, 1f),
                                         "«Ну всё, ковбой. Шутки кончились.»"),
                    new BossBehaviour(2, 3, 1f, 1.4f, 0.8f)),
                new BossPhaseDefinition("Последняя ставка", "Долли идёт ва-банк, защищая своё заведение.", health,
                    new BossPhaseVisuals(null, new Color(0.95f, 0.56f, 0.52f, 1f), "идёт ва-банк", new Color(0.64f, 0.12f, 0.30f, 1f),
                                         "«Этот салун мой — и я его не отдам!»"),
                    new BossBehaviour(3, 3, 1f, 1.6f, 0.6f))
            });
            EditorUtility.SetDirty(boss);
            AssetDatabase.SaveAssets();
            Debug.Log($"{nameof(BossPhaseSetup)}: босс «{boss.DisplayName}» — {boss.Phases.Count} фазы, всего {boss.TotalHealth} здоровья.");
        }
    }
}
