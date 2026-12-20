using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChangingCard.Battle.EditorTools
{
    /// <summary>
    /// Механики фаз босса салуна: создаёт ассеты особых атак с QTE (<see cref="QteAttackRule"/>) и подключает их к фазам,
    /// у которых такой механики ещё нет. Три фазы получают разные атаки: одиночный выстрел (пробел, без наказания
    /// за промах клавишей), «быструю руку» (случайная клавиша, меньше времени, неверная клавиша — провал) и «веер пуль»
    /// (ещё меньше времени, урон и герою, и картам на столе, при успехе рикошет в босса, отсчёт заново с началом фазы).
    /// Существующие ассеты и вручную подключённые правила не перезаписываются, поэтому команду можно запускать повторно.
    /// </summary>
    public static class BossMechanicsSetup
    {
        private const string BossPath = BattleContentGenerator.Root + "/Data/Bosses/Boss_SaloonOwner.asset";
        private const string RulesFolder = BattleContentGenerator.Root + "/Data/Bosses/PhaseRules";

        /// <summary>
        /// Подключает к фазам босса салуна недостающие механики.
        /// </summary>
        [MenuItem("ChangingCard/Battle/Setup Boss Phase Mechanics")]
        public static void SetupMechanics()
        {
            var boss = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossPath);
            if (boss == null || !boss.HasConfiguredPhases)
            {
                Debug.LogError($"{nameof(BossMechanicsSetup)}: нет босса салуна с фазами — сначала ChangingCard/Battle/Setup Boss Phases.");
                return;
            }

            Directory.CreateDirectory(RulesFolder);
            IReadOnlyList<BossPhaseDefinition> phases = boss.Phases;
            int added = 0;
            for (int i = 0; i < phases.Count && i < 3; i++)
            {
                BossPhaseDefinition phase = phases[i];
                bool hasQte = false;
                foreach (BossPhaseRule rule in phase.Rules)
                {
                    hasQte |= rule is QteAttackRule;
                }

                if (hasQte)
                {
                    continue;
                }

                QteAttackRule attack = LoadOrCreate(i);
                var rules = new List<BossPhaseRule>(phase.Rules) { attack };
                phase.ConfigureRules(rules);
                added++;
            }

            if (added > 0)
            {
                EditorUtility.SetDirty(boss);
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"{nameof(BossMechanicsSetup)}: босс «{boss.DisplayName}» — механик подключено: {added}.");
        }

        /// <summary>Загружает или создаёт ассет механики для фазы босса.</summary>
        /// <param name="phaseIndex">Индекс фазы босса.</param>
        private static QteAttackRule LoadOrCreate(int phaseIndex)
        {
            string[] names = { "Qte_Saloon_1_Shot", "Qte_Saloon_2_QuickDraw", "Qte_Saloon_3_BulletFan" };
            string path = $"{RulesFolder}/{names[phaseIndex]}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<QteAttackRule>(path);
            if (existing != null)
            {
                return existing;
            }

            var rule = ScriptableObject.CreateInstance<QteAttackRule>();
            switch (phaseIndex)
            {
                case 0:
                    rule.Configure("Выстрел", new SpecialEventSchedule(3, 3, 3),
                        new QteChallenge("Хозяйка выхватывает револьвер!", "Успейте нажать, чтобы увернуться", new[] { QteKey.Space }, 2.5f, false,
                                         null, new[] { new QteOutcome(QteOutcomeType.DamagePlayerHero, 3) },
                                         "Увернулись!", "Попадание!"));
                    break;
                case 1:
                    rule.Configure("Быстрая рука", new SpecialEventSchedule(3, 2, 3),
                        new QteChallenge("Два выстрела от бедра!", "Нажмите показанную клавишу — другая клавиша не спасёт",
                                         new[] { QteKey.F, QteKey.J, QteKey.K }, 1.6f, true,
                                         null, new[] { new QteOutcome(QteOutcomeType.DamagePlayerHero, 4) },
                                         "Обе пули мимо!", "Попадание!"));
                    break;
                default:
                    rule.Configure("Веер пуль", new SpecialEventSchedule(3, 2, 2, true, 1),
                        new QteChallenge("Хозяйка палит по всему столу!", "Нажмите показанную клавишу — другая клавиша не спасёт",
                                         new[] { QteKey.F, QteKey.J, QteKey.K, QteKey.L }, 1.2f, true,
                                         new[] { new QteOutcome(QteOutcomeType.DamageBossHero, 2) },
                                         new[] { new QteOutcome(QteOutcomeType.DamagePlayerHero, 3), new QteOutcome(QteOutcomeType.DamagePlayerCards, 2) },
                                         "Пуля срикошетила в хозяйку!", "Пули прошили стол!"));
                    break;
            }

            AssetDatabase.CreateAsset(rule, path);
            return rule;
        }
    }
}
