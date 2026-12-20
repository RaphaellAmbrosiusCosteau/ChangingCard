using System.Collections.Generic;
using System.Linq;
using ChangingCard.Battle.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChangingCard.Battle.EditorTools
{
    /// <summary>
    /// Награды боссов: создаёт недостающие наборы карт и заполняет пустые поля наград боссов и настройки боя,
    /// а в сцене салуна — экран награды. Всё только добавляется: заданные вручную наборы, тексты, ссылки
    /// и оформление не перезаписываются, поэтому команды можно запускать повторно.
    /// </summary>
    public static class BossRewardSetup
    {
        /// <summary>Папка тематических наборов.</summary>
        public const string CardSetsFolder = BattleContentGenerator.Root + "/Data/CardSets";

        private const string SaloonScenePath = "Assets/Scenes/Saloon.unity";
        private const string BossPath = BattleContentGenerator.Root + "/Data/Bosses/Boss_SaloonOwner.asset";

        // Порядок показа: на экране награды видны первые карты набора.
        private static readonly string[] SaloonSetCards = { "SL_Gunslinger", "SL_Brute", "SL_Bouncer", "SL_Cardsharp", "SL_Barmaid", "SL_Drunkard" };

        /// <summary>
        /// Создаёт набор карт салуна, если его нет, и назначает награду боссу салуна и список наборов настройке, если они пусты.
        /// </summary>
        [MenuItem("ChangingCard/Battle/Setup Boss Rewards")]
        public static void SetupRewards()
        {
            var config = AssetDatabase.LoadAssetAtPath<BattleConfig>(BattleContentGenerator.ConfigPath);
            var boss = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossPath);
            if (config == null || boss == null)
            {
                Debug.LogError($"{nameof(BossRewardSetup)}: нет настройки боя или босса салуна — сначала ChangingCard/Battle/Generate Battle Content.");
                return;
            }

            CardSetDefinition saloon = LoadOrCreateSet("CardSet_SaloonRegulars", set =>
            {
                List<CardDefinition> cards = SaloonSetCards
                    .Select(name => AssetDatabase.LoadAssetAtPath<CardDefinition>($"{BattleContentGenerator.Root}/Data/Cards/Saloon/{name}.asset"))
                    .Where(card => card != null)
                    .ToList();
                set.Configure("saloon_regulars", "Завсегдатаи салуна",
                              "Те самые карты, которыми играла хозяйка салуна: стрелок, громила в броне, вышибала, шулер, буфетчица и пьяный ковбой.",
                              cards);
            });

            // Поля награды заполняются, только если они пусты; предмет-награда остаётся прежним.
            var serializedBoss = new SerializedObject(boss);
            bool bossChanged = FillIfEmpty(serializedBoss, "rewardId", "saloon_owner_reward");
            bossChanged |= FillIfEmpty(serializedBoss, "rewardDescription", "Завсегдатаи салуна переходят на вашу сторону, а хозяйка оставляет вам своё покровительство.");
            SerializedProperty setProperty = serializedBoss.FindProperty("rewardCardSet");
            if (setProperty.objectReferenceValue == null)
            {
                setProperty.objectReferenceValue = saloon;
                bossChanged = true;
            }

            if (bossChanged)
            {
                serializedBoss.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(boss);
            }

            var serializedConfig = new SerializedObject(config);
            SerializedProperty sets = serializedConfig.FindProperty("cardSets");
            if (sets.arraySize == 0)
            {
                sets.InsertArrayElementAtIndex(0);
                sets.GetArrayElementAtIndex(0).objectReferenceValue = saloon;
                serializedConfig.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(config);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"{nameof(BossRewardSetup)}: награды боссов настроены (набор «{saloon.DisplayName}», {saloon.Cards.Count} карт).");
        }

        /// <summary>
        /// Добавляет в сцену салуна экран награды и связывает его с контроллером боя. Существующий экран и
        /// заданные ссылки не меняются. Сцену сохраняет.
        /// </summary>
        [MenuItem("ChangingCard/Battle/Setup Boss Reward Screen")]
        public static void SetupRewardScreen()
        {
            var scene = EditorSceneManager.OpenScene(SaloonScenePath, OpenSceneMode.Single);
            AddRewardScreen();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>
        /// Добавляет экран награды в открытую сцену боя (рядом с интерфейсом боя) без сохранения сцены.
        /// </summary>
        public static void AddRewardScreen()
        {
            var controller = Object.FindAnyObjectByType<BattleController>(FindObjectsInactive.Include);
            if (controller == null)
            {
                Debug.LogError($"{nameof(BossRewardSetup)}: в сцене нет {nameof(BattleController)} — сначала ChangingCard/Battle/Setup Saloon Battle Scene.");
                return;
            }

            var serializedController = new SerializedObject(controller);
            var hud = serializedController.FindProperty("hud").objectReferenceValue as BattleHud;
            var viewCamera = serializedController.FindProperty("pointerCamera").objectReferenceValue as Camera;

            var screen = Object.FindAnyObjectByType<BossRewardScreen>(FindObjectsInactive.Include);
            if (screen == null)
            {
                var screenObject = new GameObject("BossRewardScreen");
                Transform parent = hud != null ? hud.transform.parent : null;
                screenObject.transform.SetParent(parent, false);
                screen = screenObject.AddComponent<BossRewardScreen>();
            }

            var serializedScreen = new SerializedObject(screen);
            FillIfEmpty(serializedScreen, "cardPrefab", AssetDatabase.LoadAssetAtPath<BattleCardView>(BattleContentGenerator.CardPrefabPath));
            FillIfEmpty(serializedScreen, "icons", AssetDatabase.LoadAssetAtPath<BattleIconSet>(BattleContentGenerator.IconSetPath));
            FillIfEmpty(serializedScreen, "viewCamera", viewCamera);
            serializedScreen.ApplyModifiedPropertiesWithoutUndo();

            if (FillIfEmpty(serializedController, "rewardScreen", screen))
            {
                serializedController.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(screen);
            EditorUtility.SetDirty(controller);
            Debug.Log($"{nameof(BossRewardSetup)}: экран награды есть в сцене '{controller.gameObject.scene.name}'.");
        }

        /// <summary>Готовит ассет наградного набора карт.</summary>
        /// <param name="fileName">Имя файла создаваемого ассета.</param>
        /// <param name="configure">Действие, заполняющее свойства создаваемого объекта.</param>
        private static CardSetDefinition LoadOrCreateSet(string fileName, System.Action<CardSetDefinition> configure)
        {
            string path = $"{CardSetsFolder}/{fileName}.asset";
            var set = AssetDatabase.LoadAssetAtPath<CardSetDefinition>(path);
            if (set != null)
            {
                return set;
            }

            if (!AssetDatabase.IsValidFolder(CardSetsFolder))
            {
                AssetDatabase.CreateFolder(BattleContentGenerator.Root + "/Data", "CardSets");
            }

            set = ScriptableObject.CreateInstance<CardSetDefinition>();
            configure(set);
            AssetDatabase.CreateAsset(set, path);
            return set;
        }

        /// <summary>Заполняет сериализованное поле начальным значением, если поле ещё не заполнено.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="property">Имя сериализуемого свойства.</param>
        /// <param name="value">Значение, которое следует применить.</param>
        private static bool FillIfEmpty(SerializedObject target, string property, string value)
        {
            SerializedProperty field = target.FindProperty(property);
            if (!string.IsNullOrEmpty(field.stringValue))
            {
                return false;
            }

            field.stringValue = value;
            return true;
        }

        /// <summary>Заполняет сериализованное поле начальным значением, если поле ещё не заполнено.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="property">Имя сериализуемого свойства.</param>
        /// <param name="value">Значение, которое следует применить.</param>
        private static bool FillIfEmpty(SerializedObject target, string property, Object value)
        {
            SerializedProperty field = target.FindProperty(property);
            if (field.objectReferenceValue != null || value == null)
            {
                return false;
            }

            field.objectReferenceValue = value;
            return true;
        }
    }
}
