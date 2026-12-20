using System.Linq;
using ChangingCard.Battle;
using ChangingCard.Battle.EditorTools;
using ChangingCard.Battle.Presentation;
using ChangingCard.CameraControl;
using ChangingCard.Common;
using ChangingCard.Menu.Deck;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;

namespace ChangingCard.Menu.EditorTools
{
    /// <summary>
    /// Превращает сцену главного меню в стол, на который камера смотрит сверху: тёмная деревянная столешница,
    /// керосиновая лампа и тёплый свет, немного декора, точки раскладки карт, надписи и связи компонентов меню.
    /// Ничего не перезаписывает: существующие объекты (в том числе передвинутые или добавленные вручную) не трогаются,
    /// ссылки назначаются только пустым полям. Объекты прежней комнаты удаляются, только если найдены по старым путям.
    /// </summary>
    public static class MainMenuTableSetup
    {
        private const string ScenePath = "Assets/Scenes/MainMenu.unity";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string MenuConfigPath = "Assets/MainMenu/Config/MainMenuConfig.asset";
        private const string TableMaterialPath = "Assets/MainMenu/Materials/M_Menu_TableWood.mat";

        /// <summary>Высота поверхности стола, метры.</summary>
        public const float TableTop = 0.76f;

        // Ракурсы: почти вертикально вниз; экран колоды — чуть ближе к раскладке.
        private static readonly Vector3 NormalViewPosition = new Vector3(0f, TableTop + 1.2f, -0.13f);
        private static readonly Vector3 DeckViewPosition = new Vector3(0f, TableTop + 1.12f, -0.12f);
        private const float ViewPitch = 84f;
        private const float FieldOfView = 40f;

        /// <summary>
        /// Настраивает сцену главного меню и сохраняет её.
        /// </summary>
        [MenuItem("ChangingCard/Menu/Setup Main Menu Table")]
        public static void Setup()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == "MainMenu") ?? new GameObject("MainMenu");

            RemoveLegacyRoom(root.transform);
            Transform table = BuildTable(root.transform);
            Camera camera = BuildCamera(root.transform, out CameraViewController views);
            BuildLighting(root.transform, table);
            BuildMenu(root.transform, table, camera, views);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{nameof(MainMenuTableSetup)}: стол главного меню готов в {ScenePath}.");
        }

        // ---------------------------------------------------------------- Прежняя комната

        /// <summary>
        /// Удаляет объекты прежней комнаты меню (окружение, рука, ячейка), если они ещё есть. Ассеты не удаляются.
        /// </summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        private static void RemoveLegacyRoom(Transform root)
        {
            string[] legacy =
            {
                "Environment", "Lighting/Light_FloorLamp", "Lighting/Light_Fill", "Menu/CardSlot", "Menu/PlayedCardsPile",
                "CameraRig/PlayerCamera/HandAnchor", "CameraRig/PlayerCamera/HeldCardAnchor", "CameraRig/ViewPoint_Hand"
            };
            foreach (string path in legacy)
            {
                Transform found = root.Find(path);
                if (found != null)
                {
                    Object.DestroyImmediate(found.gameObject);
                }
            }

            Transform systems = root.Find("Menu/MenuSystems");
            if (systems != null)
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(systems.gameObject);
            }
        }

        // ---------------------------------------------------------------- Стол и декор

        /// <summary>Собирает стол главного меню и его игровые зоны.</summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        private static Transform BuildTable(Transform root)
        {
            Transform table = Ensure(root, "MenuTable", null);
            Ensure(table, "TableTop", parent =>
            {
                GameObject top = GameObject.CreatePrimitive(PrimitiveType.Cube);
                top.name = "TableTop";
                top.transform.SetParent(parent, false);
                top.transform.localPosition = new Vector3(0f, TableTop - 0.03f, 0f);
                top.transform.localScale = new Vector3(3.2f, 0.06f, 2.0f);
                top.GetComponent<Renderer>().sharedMaterial = TableMaterial();
                return top.transform;
            });

            Transform decor = Ensure(table, "Decor", null);
            Ensure(decor, "KeroseneLamp", parent => Model(parent, "Assets/Saloon/Models/SM_KeroseneLamp.fbx", "KeroseneLamp", new Vector3(0.82f, TableTop, -0.40f), 20f));
            Ensure(decor, "ShotGlass", parent => Model(parent, "Assets/Saloon/Models/SM_Glass_Shot.fbx", "ShotGlass", new Vector3(0.64f, TableTop, -0.43f), 0f));
            Ensure(decor, "CardStack", BuildCardStack);
            Ensure(decor, "ScoreNote", BuildScoreNote);
            return table;
        }

        /// <summary>Готовит материал поверхности стола главного меню.</summary>
        private static Material TableMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(TableMaterialPath);
            if (material != null)
            {
                return material;
            }

            // Отдельный материал стола меню, чтобы не менять дерево салуна: та же текстура тёмных досок, плотнее по тайлингу.
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Saloon/Materials/M_Saloon_Wood_Dark.mat"));
            material.mainTextureScale = new Vector2(4.5f, 2.8f);
            material.SetFloat("_Smoothness", 0.32f);
            material.SetColor("_BaseColor", new Color(0.82f, 0.74f, 0.68f, 1f));
            AssetDatabase.CreateAsset(material, TableMaterialPath);
            return material;
        }

        /// <summary>Создаёт экземпляр модели в сцене главного меню.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="path">Путь к объекту или файлу.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="yaw">Угол поворота вокруг вертикальной оси.</param>
        private static Transform Model(Transform parent, string path, string objectName, Vector3 position, float yaw)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.name = objectName;
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = position;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return instance.transform;
        }

        /// <summary>
        /// Небрежная стопка карт рубашкой вверх — только изображение, без выбора мышью.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        private static Transform BuildCardStack(Transform parent)
        {
            var stack = new GameObject("CardStack").transform;
            stack.SetParent(parent, false);
            stack.localPosition = new Vector3(-0.74f, TableTop, -0.30f);
            var prefab = AssetDatabase.LoadAssetAtPath<MenuCard>("Assets/MainMenu/Prefabs/MenuCard.prefab");
            for (int i = 0; i < 5; i++)
            {
                var card = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject);
                PrefabUtility.UnpackPrefabInstance(card, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                card.name = $"StackCard_{i}";
                Object.DestroyImmediate(card.GetComponent<MenuCard>());
                foreach (Collider collider in card.GetComponentsInChildren<Collider>())
                {
                    Object.DestroyImmediate(collider);
                }

                foreach (TextMesh text in card.GetComponentsInChildren<TextMesh>(true))
                {
                    Object.DestroyImmediate(text.gameObject);
                }

                card.transform.SetParent(stack, false);
                card.transform.localScale = Vector3.one * 2f;
                card.transform.localPosition = new Vector3(i * 0.004f, 0.007f + i * 0.0125f, i * -0.003f);
                card.transform.localRotation = Quaternion.Euler(-90f, 10f + i * 7f, 0f);
            }

            return stack;
        }

        /// <summary>
        /// Записка со счётом побед и поражений (текст пишет <see cref="MenuTableView"/>).
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        private static Transform BuildScoreNote(Transform parent)
        {
            GameObject note = GameObject.CreatePrimitive(PrimitiveType.Cube);
            note.name = "ScoreNote";
            Object.DestroyImmediate(note.GetComponent<Collider>());
            note.transform.SetParent(parent, false);
            note.transform.localPosition = new Vector3(0.66f, TableTop + 0.0015f, 0.04f);
            note.transform.localRotation = Quaternion.Euler(0f, -7f, 0f);
            note.transform.localScale = new Vector3(0.17f, 0.002f, 0.12f);
            note.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Saloon/Materials/M_Prop_Label_Paper.mat");

            var text = new GameObject("ScoreText", typeof(RectTransform)).AddComponent<TextMeshPro>();
            text.transform.SetParent(parent, false);
            text.transform.localPosition = note.transform.localPosition + new Vector3(0f, 0.0015f, 0f);
            text.transform.localRotation = Quaternion.Euler(90f, -7f, 0f);
            text.rectTransform.sizeDelta = new Vector2(0.15f, 0.10f);
            text.fontSize = 0.16f;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Italic;
            text.color = new Color(0.25f, 0.15f, 0.10f, 1f);
            text.text = "Побед: 0\nПоражений: 0";
            return note.transform;
        }

        // ---------------------------------------------------------------- Камера и свет

        /// <summary>Создаёт камеру меню и настраивает её ракурсы.</summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        /// <param name="views">Контроллер или список ракурсов.</param>
        private static Camera BuildCamera(Transform root, out CameraViewController views)
        {
            Transform rig = Ensure(root, "CameraRig", null);
            views = GetOrAdd<CameraViewController>(rig.gameObject);
            Transform cameraTransform = Ensure(rig, "PlayerCamera", parent =>
            {
                var go = new GameObject("PlayerCamera", typeof(Camera), typeof(AudioListener));
                go.transform.SetParent(parent, false);
                return go.transform;
            });

            Camera camera = cameraTransform.GetComponent<Camera>();
            Transform normal = Ensure(rig, "ViewPoint_Normal", parent => Point(parent, "ViewPoint_Normal", NormalViewPosition));
            Transform overview = Ensure(rig, "ViewPoint_Overview", parent => Point(parent, "ViewPoint_Overview", DeckViewPosition));

            // Прежние точки обзора комнаты переставляются один раз — пока камера ещё смотрит не вниз.
            if (normal.localEulerAngles.x < 60f)
            {
                Place(normal, NormalViewPosition);
                Place(overview, DeckViewPosition);
                Place(cameraTransform, NormalViewPosition);
                camera.fieldOfView = FieldOfView;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 20f;
            }

            var so = new SerializedObject(views);
            SetIfEmpty(so, "cameraTransform", cameraTransform);
            SetIfEmpty(so, "normalViewPoint", normal);
            SetIfEmpty(so, "overviewViewPoint", overview);
            so.FindProperty("handViewPoint").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            return camera;
        }

        /// <summary>Создаёт точку расположения объекта меню.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        private static Transform Point(Transform parent, string objectName, Vector3 position)
        {
            var point = new GameObject(objectName).transform;
            point.SetParent(parent, false);
            Place(point, position);
            return point;
        }

        /// <summary>Задаёт позицию объекта главного меню.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        private static void Place(Transform target, Vector3 position)
        {
            target.localPosition = position;
            target.localRotation = Quaternion.Euler(ViewPitch, 0f, 0f);
        }

        /// <summary>Настраивает освещение стола и окружения главного меню.</summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        /// <param name="table">Игровой стол или его представление.</param>
        private static void BuildLighting(Transform root, Transform table)
        {
            Transform lighting = Ensure(root, "Lighting", null);

            // Тёплый свет лампы на столе — главный источник, с мягкими тенями.
            Ensure(lighting, "Light_Lamp", parent =>
            {
                Transform lamp = table.Find("Decor/KeroseneLamp");
                Vector3 position = lamp != null ? lamp.position + new Vector3(0f, 0.22f, 0f) : new Vector3(0.82f, TableTop + 0.22f, -0.4f);
                Light light = NewLight(parent, "Light_Lamp", LightType.Point, position, Quaternion.identity);
                light.color = new Color(1f, 0.70f, 0.38f);
                light.intensity = 0.7f;
                light.range = 1.4f;
                light.shadows = LightShadows.None;
                return light.transform;
            });

            // Приглушённый верхний свет: пятно на середине стола, края уходят в темноту.
            Ensure(lighting, "Light_TableSpot", parent =>
            {
                Light light = NewLight(parent, "Light_TableSpot", LightType.Spot, new Vector3(0f, TableTop + 1.7f, 0.05f), Quaternion.Euler(90f, 0f, 0f));
                light.color = new Color(1f, 0.86f, 0.66f);
                light.intensity = 3.2f;
                light.range = 4f;
                light.spotAngle = 70f;
                light.innerSpotAngle = 30f;
                light.shadows = LightShadows.Soft;
                return light.transform;
            });

            // Прежнее «солнце» комнаты становится слабым холодным заполнением, чтобы тени не были чёрными.
            Transform sun = lighting.Find("Light_Sun");
            Light sunLight = sun != null ? sun.GetComponent<Light>() : null;
            if (sunLight != null && sunLight.intensity > 0.3f)
            {
                sunLight.intensity = 0.12f;
                sunLight.color = new Color(0.55f, 0.62f, 0.78f);
                sunLight.shadows = LightShadows.None;
                sun.localRotation = Quaternion.Euler(70f, 200f, 0f);
            }

            Transform volume = lighting.Find("Global Volume");
            Volume globalVolume = volume != null ? volume.GetComponent<Volume>() : null;
            if (globalVolume != null)
            {
                var saloonProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Saloon/Settings/Saloon_VolumeProfile.asset");
                if (saloonProfile != null && globalVolume.sharedProfile != null && globalVolume.sharedProfile.name.StartsWith("Menu_"))
                {
                    globalVolume.sharedProfile = saloonProfile;
                }
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.08f, 0.07f);
        }

        /// <summary>Создаёт источник света нужного типа в сцене меню.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="type">Тип создаваемого объекта или применяемого эффекта.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="rotation">Поворот размещаемого объекта.</param>
        private static Light NewLight(Transform parent, string objectName, LightType type, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject(objectName, typeof(Light));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            Light light = go.GetComponent<Light>();
            light.type = type;
            return light;
        }

        // ---------------------------------------------------------------- Меню

        /// <summary>Создаёт контроллер меню, интерфейс и ввод, связывает их со сценой.</summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        /// <param name="table">Игровой стол или его представление.</param>
        /// <param name="camera">Камера, относительно которой выполняется настройка или преобразование.</param>
        /// <param name="views">Контроллер или список ракурсов.</param>
        private static void BuildMenu(Transform root, Transform table, Camera camera, CameraViewController views)
        {
            Transform menu = Ensure(root, "Menu", null);
            Transform systems = Ensure(menu, "MenuSystems", null);
            var controller = GetOrAdd<MenuController>(systems.gameObject);
            var loader = GetOrAdd<SceneLoader>(systems.gameObject);

            Transform cardsRoot = Ensure(table, "MenuCardsRoot", parent => Anchor(parent, "MenuCardsRoot", new Vector3(0f, TableTop + 0.004f, -0.06f)));
            Transform choicesRoot = Ensure(table, "ChoicesRoot", parent => Anchor(parent, "ChoicesRoot", new Vector3(-0.12f, TableTop + 0.004f, 0.06f)));
            Transform gridRoot = Ensure(table, "CollectionGrid", parent =>
            {
                Transform grid = Anchor(parent, "CollectionGrid", new Vector3(0.03f, TableTop + 0.004f, 0.06f));
                grid.localRotation = Quaternion.Euler(90f, 0f, 0f);
                return grid;
            });

            var tableView = GetOrAdd<MenuTableView>(table.gameObject);
            var tableSo = new SerializedObject(tableView);
            SetIfEmpty(tableSo, "cardPrefab", AssetDatabase.LoadAssetAtPath<MenuCard>("Assets/MainMenu/Prefabs/MenuCard.prefab"));
            SetIfEmpty(tableSo, "menuCardsRoot", cardsRoot);
            SetIfEmpty(tableSo, "choicesRoot", choicesRoot);
            Transform scoreText = table.Find("Decor/ScoreText");
            SetIfEmpty(tableSo, "scoreNote", scoreText != null ? scoreText.GetComponent<TextMeshPro>() : null);
            SetIfEmpty(tableSo, "portraitMaterial", AssetDatabase.LoadAssetAtPath<Material>(BattleContentGenerator.BossMaterialPath));
            SetIfEmpty(tableSo, "iconMaterial", AssetDatabase.LoadAssetAtPath<Material>(BattleContentGenerator.IconMaterialPath));
            tableSo.ApplyModifiedPropertiesWithoutUndo();

            var icons = AssetDatabase.LoadAssetAtPath<BattleIconSet>(BattleContentGenerator.IconSetPath);
            var collection = GetOrAdd<CollectionTableView>(table.gameObject);
            var collectionSo = new SerializedObject(collection);
            SetIfEmpty(collectionSo, "cardPrefab", AssetDatabase.LoadAssetAtPath<BattleCardView>(BattleContentGenerator.CardPrefabPath));
            SetIfEmpty(collectionSo, "icons", icons);
            SetIfEmpty(collectionSo, "viewCamera", camera);
            SetIfEmpty(collectionSo, "gridRoot", gridRoot);
            collectionSo.ApplyModifiedPropertiesWithoutUndo();

            Transform hudTransform = Ensure(menu, "MenuHud", parent =>
            {
                var go = new GameObject("MenuHud", typeof(RectTransform));
                go.transform.SetParent(parent, false);
                return go.transform;
            });
            var hud = GetOrAdd<MenuHud>(hudTransform.gameObject);

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                eventSystem.transform.SetParent(menu, false);
            }

            var menuConfig = AssetDatabase.LoadAssetAtPath<MainMenuConfig>(MenuConfigPath);
            if (menuConfig != null && menuConfig.TableCards.Count == 0)
            {
                menuConfig.Configure(MainMenuConfig.DefaultCards());
                EditorUtility.SetDirty(menuConfig);
                AssetDatabase.SaveAssets();
            }

            var so = new SerializedObject(controller);
            SetIfEmpty(so, "battleConfig", AssetDatabase.LoadAssetAtPath<BattleConfig>(BattleContentGenerator.ConfigPath));
            SetIfEmpty(so, "config", menuConfig);
            SetIfEmpty(so, "icons", icons);
            SetIfEmpty(so, "table", tableView);
            SetIfEmpty(so, "collection", collection);
            SetIfEmpty(so, "hud", hud);
            SetIfEmpty(so, "sceneLoader", loader);
            SetIfEmpty(so, "viewController", views);
            SetIfEmpty(so, "pointerCamera", camera);
            SetIfEmpty(so, "pointAction", ActionReference("UI/Point"));
            SetIfEmpty(so, "selectAction", ActionReference("UI/Click"));
            SetIfEmpty(so, "backAction", ActionReference("UI/RightClick"));
            SetIfEmpty(so, "cancelAction", ActionReference("UI/Cancel"));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Создаёт позицию привязки для объекта меню.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        private static Transform Anchor(Transform parent, string objectName, Vector3 position)
        {
            var point = new GameObject(objectName).transform;
            point.SetParent(parent, false);
            point.localPosition = position;
            return point;
        }

        // ---------------------------------------------------------------- Помощники

        /// <summary>
        /// Дочерний объект с этим именем; если его нет — создаёт (create == null — пустой объект).
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="create">Функция создания объекта.</param>
        private static Transform Ensure(Transform parent, string objectName, System.Func<Transform, Transform> create)
        {
            Transform existing = parent.Find(objectName);
            if (existing != null)
            {
                return existing;
            }

            if (create != null)
            {
                return create(parent);
            }

            var go = new GameObject(objectName).transform;
            go.SetParent(parent, false);
            return go;
        }

        /// <summary>Возвращает компонент заданного типа, добавляя его при необходимости.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            // В редакторе GetComponent возвращает «ненастоящий null», поэтому оператор ?? здесь не подходит.
            T existing = target.GetComponent<T>();
            return existing != null ? existing : target.AddComponent<T>();
        }

        /// <summary>Назначает ссылку только незаполненному полю.</summary>
        /// <param name="so">Сериализованный объект, свойства которого редактируются.</param>
        /// <param name="property">Имя сериализуемого свойства.</param>
        /// <param name="value">Значение, которое следует применить.</param>
        private static void SetIfEmpty(SerializedObject so, string property, Object value)
        {
            SerializedProperty field = so.FindProperty(property);
            if (field != null && field.objectReferenceValue == null)
            {
                field.objectReferenceValue = value;
            }
        }

        /// <summary>Загружает ссылку на действие ввода для настройки сцены.</summary>
        /// <param name="path">Путь к объекту или файлу.</param>
        private static InputActionReference ActionReference(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(InputActionsPath).OfType<InputActionReference>()
                                .FirstOrDefault(reference => reference.action != null && $"{reference.action.actionMap.name}/{reference.action.name}" == path);
        }
    }
}
