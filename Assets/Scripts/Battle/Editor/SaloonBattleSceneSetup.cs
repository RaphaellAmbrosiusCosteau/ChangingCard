using System.Linq;
using ChangingCard.Battle.Presentation;
using ChangingCard.CameraControl;
using ChangingCard.Common;
using ChangingCard.Pause;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChangingCard.Battle.EditorTools
{
    /// <summary>
    /// Встраивает бой в существующую сцену салуна, не трогая окружение: добавляет ракурс руки, точки руки
    /// и кисти, держащие карты, к существующей камере, ставит обзорный ракурс почти вертикально над столом,
    /// делает существующие ячейки PlayerSlot/OpponentSlot линиями с тиснёным орнаментом, ближнюю зону DeckZone — конечной колодой добора
    /// (две другие зоны выключаются),
    /// ячейки ConsumableSlot — жетонами предметов со значками, ставит рисованного босса за стойку,
    /// создаёт контроллер, интерфейс и связи. Повторный запуск обновляет те же объекты, а не создаёт дубликаты.
    /// </summary>
    public static class SaloonBattleSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/Saloon.unity";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const float DeckLabelSize = 0.30f;

        // Орнамент места карты: чуть больше карты на столе (0.18 x 0.252 м), чтобы узор оставался виден вокруг неё.
        private static readonly Vector2 OrnamentSize = new Vector2(0.225f, 0.30f);

        // Обзорный ракурс: почти перпендикулярно столу, весь ряд линий, колоды и предметы в кадре 16:9.
        private static readonly Vector3 OverviewTarget = new Vector3(0f, 1.06f, 0.05f);
        private const float OverviewPitch = 74f;
        private const float OverviewDistance = 1.28f;

        // Поясной портрет босса за стойкой: нижний край (мировая высота) и высота рисунка, метры.
        private const float BossArtBottom = 0.90f;
        private const float BossArtHeight = 1.02f;

        /// <summary>
        /// Настраивает сцену салуна для боя и сохраняет её.
        /// </summary>
        [MenuItem("ChangingCard/Battle/Setup Saloon Battle Scene")]
        public static void Setup()
        {
            if (AssetDatabase.LoadAssetAtPath<BattleConfig>(BattleContentGenerator.ConfigPath) == null
                || AssetDatabase.LoadAssetAtPath<BattleIconSet>(BattleContentGenerator.IconSetPath) == null)
            {
                BattleContentGenerator.Generate();
            }

            // Открытие сцены выгружает неиспользуемые ассеты, поэтому ассеты загружаются уже после него.
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var config = AssetDatabase.LoadAssetAtPath<BattleConfig>(BattleContentGenerator.ConfigPath);
            var cardPrefab = AssetDatabase.LoadAssetAtPath<BattleCardView>(BattleContentGenerator.CardPrefabPath);
            var iconSet = AssetDatabase.LoadAssetAtPath<BattleIconSet>(BattleContentGenerator.IconSetPath);
            var tokenMaterial = AssetDatabase.LoadAssetAtPath<Material>(BattleContentGenerator.Root + "/Materials/M_Battle_Token.mat");
            var iconMaterial = AssetDatabase.LoadAssetAtPath<Material>(BattleContentGenerator.IconMaterialPath);
            var ornamentMaterial = AssetDatabase.LoadAssetAtPath<Material>(BattleContentGenerator.LaneOrnamentMaterialPath);
            var bossMaterial = AssetDatabase.LoadAssetAtPath<Material>(BattleContentGenerator.BossMaterialPath);
            var cardMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/MainMenu/Models/SM_MenuCard.fbx");
            var cardMaterials = new[]
            {
                AssetDatabase.LoadAssetAtPath<Material>("Assets/MainMenu/Materials/M_Menu_CardBack.mat"),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/MainMenu/Materials/M_Menu_CardFace.mat")
            };

            // Камера: ракурс руки, точки руки и быстрый обзор сверху у существующей камеры.
            Transform rig = Find("CameraRig");
            Transform playerCamera = Find("CameraRig/PlayerCamera");
            var viewController = rig.GetComponent<CameraViewController>();
            Transform handView = Child(rig, "ViewPoint_Hand");
            handView.localPosition = new Vector3(0f, 1.44f, 0.03f);
            handView.localRotation = Quaternion.Euler(30f, 0f, 0f);
            SetReference(viewController, "handViewPoint", handView);
            SetupOverview(rig);
            SetFloat(viewController, "transitionDuration", 0.4f);

            Transform handAnchor = Child(playerCamera, "HandAnchor");
            handAnchor.localPosition = new Vector3(0f, -0.42f, 0.30f);
            handAnchor.localRotation = Quaternion.Euler(35f, 0f, 0f);
            Transform heldAnchor = Child(playerCamera, "HeldCardAnchor");
            // Выбранная карта во время выбора линии — у нижнего края кадра слева от «Отмены», под рядом линий игрока.
            heldAnchor.localPosition = new Vector3(-0.13f, -0.165f, 0.36f);
            heldAnchor.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            GameObject hands = SetupHands(handAnchor);

            // W/S салуна обрабатывает контроллер боя с теми же назначениями (W — обзор, S — назад, ещё S — рука).
            var cameraInput = rig.GetComponent<CameraViewInput>();
            if (cameraInput != null)
            {
                cameraInput.enabled = false;
                EditorUtility.SetDirty(cameraInput);
            }

            Transform battle = Child(Find("Gameplay"), "Battle");
            battle.localPosition = Vector3.zero;

            // Линии на существующих ячейках: позиции и коллайдеры те же, вместо плашек — орнамент на коврике.
            float matSurface = MatSurface();
            BattleLaneView[] playerLanes = Enumerable.Range(0, 5).Select(i => SetupLane(Find($"Gameplay/CardZones/PlayerField/PlayerSlot_0{i + 1}"), BattleSide.Player, i, matSurface, ornamentMaterial)).ToArray();
            BattleLaneView[] bossLanes = Enumerable.Range(0, 5).Select(i => SetupLane(Find($"Gameplay/CardZones/OpponentField/OpponentSlot_0{i + 1}"), BattleSide.Boss, i, matSurface, ornamentMaterial)).ToArray();

            // Одна конечная колода добора — на ближней к игроку зоне. Две другие зоны прежних колод
            // не удаляются, а выключаются вместе со стопками и подписями (их можно вернуть для сброса и т. п.).
            BattleDeckView deck = SetupDeck(Find("Gameplay/DeckZones/DeckZone_01"), cardMesh, cardMaterials);
            DisableDeckZone(Find("Gameplay/DeckZones/DeckZone_02"));
            DisableDeckZone(Find("Gameplay/DeckZones/DeckZone_03"));

            // Жетоны предметов на существующих ячейках расходников: два варианта раунда и активный предмет.
            BattleItemTokenView[] tokens =
            {
                SetupToken(Find("Gameplay/ConsumableZone/ConsumableSlot_01"), BattleItemTokenView.Kind.Consumable, 0, tokenMaterial, iconMaterial),
                SetupToken(Find("Gameplay/ConsumableZone/ConsumableSlot_02"), BattleItemTokenView.Kind.Consumable, 1, tokenMaterial, iconMaterial)
            };
            BattleItemTokenView itemToken = SetupToken(Find("Gameplay/ConsumableZone/ConsumableSlot_03"), BattleItemTokenView.Kind.ActiveItem, 0, tokenMaterial, iconMaterial);

            Transform bossCards = Child(battle, "BossCardPoint");
            bossCards.position = new Vector3(0f, 1.12f, 0.62f);
            Transform bossHero = Child(battle, "BossHeroPoint");
            bossHero.position = new Vector3(0f, 1.50f, 1.10f);
            Transform playerHero = Child(battle, "PlayerHeroPoint");
            playerHero.position = new Vector3(0f, 1.08f, -0.50f);

            var floatingText = GetOrAdd<FloatingTextSpawner>(battle.gameObject);
            SetReference(floatingText, "viewCamera", playerCamera.GetComponent<Camera>());

            var hand = GetOrAdd<BattleHandView>(battle.gameObject);
            hand.Configure(handAnchor, heldAnchor, hands);
            ResetToDefaults(hand, "raisedLocalPosition", "raisedLocalEuler", "loweredLocalPosition", "loweredLocalEuler", "poseSmoothTime", "depthStep",
                            "fanRadius", "fanAngleStep", "maxFanAngle");
            EditorUtility.SetDirty(hand);

            var board = GetOrAdd<BattleBoardView>(battle.gameObject);
            board.Configure(cardPrefab, iconSet, playerLanes, bossLanes, deck, tokens, itemToken, bossCards, bossHero, playerHero, hand, floatingText);
            ResetToDefaults(board, "tableCardScale", "drawDelay", "playDelay", "damageDelay", "effectDelay", "destroyDelay");
            EditorUtility.SetDirty(board);

            // Интерфейс боя — отдельный холст под существующим объектом UI (окно паузы остаётся поверх).
            Transform ui = Find("UI");
            Transform hudTransform = ui.Find("BattleHud");
            if (hudTransform == null)
            {
                var hudObject = new GameObject("BattleHud", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
                hudObject.transform.SetParent(ui, false);
                hudTransform = hudObject.transform;
            }

            var hudCanvas = hudTransform.GetComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 10;
            hudCanvas.pixelPerfect = false;
            var hud = GetOrAdd<BattleHud>(hudTransform.gameObject);
            ResetToDefaults(hud, "referenceResolution");

            // Контроллер боя.
            var controller = GetOrAdd<BattleController>(battle.gameObject);
            var pause = Object.FindAnyObjectByType<PauseController>(FindObjectsInactive.Include);
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("config").objectReferenceValue = config;
            serialized.FindProperty("viewController").objectReferenceValue = viewController;
            serialized.FindProperty("board").objectReferenceValue = board;
            serialized.FindProperty("hud").objectReferenceValue = hud;
            serialized.FindProperty("sceneLoader").objectReferenceValue = pause != null ? pause.GetComponent<SceneLoader>() : null;
            serialized.FindProperty("pointerCamera").objectReferenceValue = playerCamera.GetComponent<Camera>();
            serialized.FindProperty("viewUpAction").objectReferenceValue = ActionReference("Camera/ViewOverview");
            serialized.FindProperty("viewDownAction").objectReferenceValue = ActionReference("Camera/ViewNormal");
            serialized.FindProperty("pointAction").objectReferenceValue = ActionReference("UI/Point");
            serialized.FindProperty("selectAction").objectReferenceValue = ActionReference("UI/Click");
            serialized.FindProperty("cancelAction").objectReferenceValue = ActionReference("UI/RightClick");
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Пауза выключает ввод боя вместе с остальным игровым вводом.
            if (pause != null)
            {
                var pauseSerialized = new SerializedObject(pause);
                SerializedProperty list = pauseSerialized.FindProperty("gameplayBehaviours");
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                {
                    present |= list.GetArrayElementAtIndex(i).objectReferenceValue == controller;
                }

                if (!present)
                {
                    list.InsertArrayElementAtIndex(list.arraySize);
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = controller;
                    pauseSerialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            SetupBoss(bossMaterial);

            // Экран награды за первую победу — рядом с интерфейсом боя (только если его ещё нет).
            BossRewardSetup.AddRewardScreen();

            // Рисованное оформление салуна (материалы туши, задняя стойка, свет) — поверх назначенных выше материалов боя.
            ChangingCard.Environment.EditorTools.SaloonInkArtPass.Apply();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"{nameof(SaloonBattleSceneSetup)}: Saloon battle scene is set up.");
        }

        /// <summary>
        /// Обзор стола: камера почти вертикально над серединой поля, чуть со стороны игрока,
        /// чтобы сохранялась перспектива. Позиция задаётся относительно существующей точки обзора.
        /// </summary>
        /// <param name="rig">Компонент или объект камеры и её ракурсов.</param>
        private static void SetupOverview(Transform rig)
        {
            Transform overview = Child(rig, "ViewPoint_Overview");
            Quaternion rotation = Quaternion.Euler(OverviewPitch, 0f, 0f);
            overview.SetPositionAndRotation(OverviewTarget - rotation * Vector3.forward * OverviewDistance, rotation);
            SetReference(rig.GetComponent<CameraViewController>(), "overviewViewPoint", overview);
        }

        /// <summary>
        /// Кисти, держащие карты: модель — дочерний объект точки руки, без коллайдеров и теней,
        /// поэтому не мешает выбору карт и не затеняет стол.
        /// </summary>
        /// <param name="handAnchor">Опорная точка ряда карт в руке.</param>
        private static GameObject SetupHands(Transform handAnchor)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BattleContentGenerator.HandsModelPath);
            Transform existing = handAnchor.Find("BattleHands");
            if (model == null)
            {
                return existing != null ? existing.gameObject : null;
            }

            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            var hands = (GameObject)PrefabUtility.InstantiatePrefab(model, handAnchor);
            hands.name = "BattleHands";
            // Модель экспортирована лицом к -Y Blender; поворот кладёт ладони за карты, а большие пальцы — перед ними.
            hands.transform.localPosition = Vector3.zero;
            hands.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            hands.transform.localScale = Vector3.one;
            var skin = AssetDatabase.LoadAssetAtPath<Material>(BattleContentGenerator.HandSkinMaterialPath);
            var cuff = AssetDatabase.LoadAssetAtPath<Material>(BattleContentGenerator.HandCuffMaterialPath);
            foreach (Renderer renderer in hands.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Length > 1 ? new[] { skin, cuff } : new[] { skin };
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            foreach (Collider collider in hands.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }

            return hands;
        }

        /// <summary>
        /// Рисованная ковбойша за стойкой: существующий щит портрета на месте босса получает пропорции иллюстрации,
        /// а прямоугольная заглушка за ним скрывается, чтобы был виден только силуэт. Портрет получает
        /// <see cref="BossPortraitView"/>, который меняет оформление по фазам босса.
        /// </summary>
        /// <param name="bossMaterial">Материал портрета босса.</param>
        private static void SetupBoss(Material bossMaterial)
        {
            Transform opponent = Find("Gameplay/OpponentArea/Opponent_SpriteAnchor/Opponent_SizePlaceholder");
            if (opponent == null || bossMaterial == null)
            {
                return;
            }

            Transform portrait = opponent.parent.Find("BossPortrait");
            if (portrait == null)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "BossPortrait";
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(opponent.parent, false);
                portrait = quad.transform;
            }

            // Иллюстрация — поясной портрет: низ (бёдра) уходит за стойку, ремень — у дальнего края стола,
            // шляпа — на росте человека за стойкой. Ширина — по пропорциям рисунка (руки в бока целиком в кадре).
            Texture texture = bossMaterial.GetTexture("_BaseMap");
            float aspect = texture != null && texture.height > 0 ? texture.width / (float)texture.height : opponent.lossyScale.x / opponent.lossyScale.y;
            portrait.position = new Vector3(opponent.position.x, BossArtBottom + BossArtHeight * 0.5f, opponent.position.z);
            portrait.rotation = Quaternion.identity;
            portrait.localScale = new Vector3(BossArtHeight * aspect, BossArtHeight, 1f);
            var renderer = portrait.GetComponent<Renderer>();
            // В салуне портрет рисуется материалом туши (его создаёт художественный проход салуна); общий материал
            // портрета остаётся для меню.
            var inkMaterial = AssetDatabase.LoadAssetAtPath<Material>(ChangingCard.Environment.EditorTools.SaloonInkArtPass.BossMaterialPath);
            renderer.sharedMaterial = inkMaterial != null ? inkMaterial : bossMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            opponent.GetComponent<Renderer>().enabled = false;
            if (portrait.GetComponent<BossPortraitView>() == null)
            {
                portrait.gameObject.AddComponent<BossPortraitView>();
            }

            EditorUtility.SetDirty(renderer);
        }

        /// <summary>
        /// Верх коврика стола: на нём лежат орнаменты и карты.
        /// </summary>
        private static float MatSurface()
        {
            Transform mat = Find("Gameplay/CardZones/PlaySurface_Mat");
            return mat != null ? mat.position.y + mat.lossyScale.y * 0.5f : 1.052f;
        }

        /// <summary>Создаёт визуальные объекты и компонент конкретной боевой линии.</summary>
        /// <param name="slot">Ячейка или объект позиции на столе.</param>
        /// <param name="side">Сторона боя.</param>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        /// <param name="matSurface">Высота поверхности игрового сукна.</param>
        /// <param name="ornamentMaterial">Материал декоративного орнамента поля.</param>
        private static BattleLaneView SetupLane(Transform slot, BattleSide side, int index, float matSurface, Material ornamentMaterial)
        {
            var box = slot.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = slot.gameObject.AddComponent<BoxCollider>();
            }

            // Коллайдер линии остаётся на месте и в прежних границах по столу, но опускается к коврику,
            // чтобы карта на линии была выше него и получала клики первой.
            float bottom = matSurface - 0.001f;
            float top = matSurface + 0.002f;
            float scaleY = Mathf.Max(1e-5f, slot.lossyScale.y);
            box.center = new Vector3(0f, ((bottom + top) * 0.5f - slot.position.y) / scaleY, 0f);
            box.size = new Vector3(1f, (top - bottom) / scaleY, 1f);

            // Прежняя прямоугольная плашка скрыта; место карты показывает орнамент.
            var slotRenderer = slot.GetComponent<Renderer>();
            if (slotRenderer != null)
            {
                slotRenderer.enabled = false;
            }

            Transform field = slot.parent;
            Transform anchor = Child(field, slot.name + "_CardAnchor");
            anchor.position = new Vector3(slot.position.x, matSurface + 0.0055f, slot.position.z);
            anchor.rotation = Quaternion.Euler(90f, 0f, 0f);

            Transform ornament = field.Find(slot.name + "_Ornament");
            if (ornament == null)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = slot.name + "_Ornament";
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(field, false);
                ornament = quad.transform;
            }

            // Узор симметричен; у босса он повёрнут к нему.
            ornament.position = new Vector3(slot.position.x, matSurface + 0.0006f, slot.position.z);
            ornament.rotation = Quaternion.Euler(90f, side == BattleSide.Boss ? 180f : 0f, 0f);
            ornament.localScale = new Vector3(OrnamentSize.x, OrnamentSize.y, 1f);
            var ornamentRenderer = ornament.GetComponent<Renderer>();
            ornamentRenderer.sharedMaterial = ornamentMaterial;
            ornamentRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ornamentRenderer.receiveShadows = true;

            // Номера линий больше не печатаются: место карты понятно по орнаменту.
            Transform number = field.Find(slot.name + "_Number");
            if (number != null)
            {
                Object.DestroyImmediate(number.gameObject);
            }

            var lane = GetOrAdd<BattleLaneView>(slot.gameObject);
            lane.Configure(side, index, anchor, ornamentRenderer, box);
            ResetToDefaults(lane, "availableStrength", "pulseAmplitude", "pulseSpeed");
            EditorUtility.SetDirty(lane);
            return lane;
        }

        /// <summary>
        /// Выключает неиспользуемую зону колоды: убирает с неё компонент колоды, а зону, стопку и подпись
        /// делает неактивными, не удаляя объекты сцены.
        /// </summary>
        /// <param name="zone">Игровая зона, которой назначается представление.</param>
        private static void DisableDeckZone(Transform zone)
        {
            if (zone == null)
            {
                return;
            }

            var view = zone.GetComponent<BattleDeckView>();
            if (view != null)
            {
                Object.DestroyImmediate(view);
            }

            foreach (string objectName in new[] { zone.name, zone.name.Replace("Zone", "Stack"), zone.name.Replace("Zone", "Label") })
            {
                Transform target = zone.parent.Find(objectName);
                if (target != null)
                {
                    target.gameObject.SetActive(false);
                    EditorUtility.SetDirty(target.gameObject);
                }
            }
        }

        /// <summary>Настраивает объект колоды на столе.</summary>
        /// <param name="zone">Игровая зона, которой назначается представление.</param>
        /// <param name="cardMesh">Модель геометрии карты.</param>
        /// <param name="cardMaterials">Материалы поверхностей карты.</param>
        private static BattleDeckView SetupDeck(Transform zone, Mesh cardMesh, Material[] cardMaterials)
        {
            if (zone.GetComponent<Collider>() == null)
            {
                zone.gameObject.AddComponent<BoxCollider>();
            }

            float surface = zone.position.y + zone.lossyScale.y * 0.5f;
            Transform stack = Child(zone.parent, zone.name.Replace("Zone", "Stack"));
            stack.position = new Vector3(zone.position.x, surface, zone.position.z);
            stack.rotation = Quaternion.identity;
            var backs = new Renderer[6];
            for (int i = 0; i < backs.Length; i++)
            {
                Transform back = Child(stack, $"Back_{i + 1}");
                back.localPosition = new Vector3(0f, 0.0025f + i * 0.0045f, 0f);
                back.localRotation = Quaternion.Euler(-90f, 0f, (i % 2 == 0 ? -1f : 1f) * (1.5f + i * 0.6f));
                back.localScale = Vector3.one * 1.9f;
                GetOrAdd<MeshFilter>(back.gameObject).sharedMesh = cardMesh;
                var renderer = GetOrAdd<MeshRenderer>(back.gameObject);
                renderer.sharedMaterials = cardMaterials;
                backs[i] = renderer;
            }

            Transform spawn = Child(stack, "SpawnPoint");
            spawn.localPosition = new Vector3(0f, 0.06f, 0f);
            spawn.localRotation = Quaternion.identity;

            // Подпись колоды — TextMeshPro (SDF), чтобы оставалась чёткой под углом и издалека.
            string labelName = zone.name.Replace("Zone", "Label");
            Transform oldLabel = zone.parent.Find(labelName);
            if (oldLabel != null && oldLabel.GetComponent<TextMeshPro>() == null)
            {
                Object.DestroyImmediate(oldLabel.gameObject);
            }

            // Под стопкой, ближе к игроку: справа от колоды подпись уходила за край кадра, а теперь это
            // единственное место, где виден остаток конечной колоды и размер сброса.
            TextMeshPro label = WorldText(zone.parent, labelName, DeckLabelSize, TextAlignmentOptions.Midline, new Vector2(0.32f, 0.08f), "Колода");
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.transform.position = new Vector3(zone.position.x, surface + 0.0005f, zone.position.z - zone.lossyScale.z * 0.5f - 0.04f);
            label.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var deck = GetOrAdd<BattleDeckView>(zone.gameObject);
            zone.gameObject.SetActive(true);
            stack.gameObject.SetActive(true);
            label.gameObject.SetActive(true);
            deck.Configure(backs, label, zone.GetComponent<Renderer>(), spawn);
            EditorUtility.SetDirty(deck);
            return deck;
        }

        /// <summary>Настраивает жетон предмета в заданной позиции.</summary>
        /// <param name="slot">Ячейка или объект позиции на столе.</param>
        /// <param name="kind">Тип действия или объекта, определяющий его обработку.</param>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        /// <param name="material">Материал создаваемого или настраиваемого объекта.</param>
        /// <param name="iconMaterial">Материал значка.</param>
        private static BattleItemTokenView SetupToken(Transform slot, BattleItemTokenView.Kind kind, int index, Material material, Material iconMaterial)
        {
            float surface = slot.position.y + slot.lossyScale.y * 0.5f;
            string tokenName = slot.name.Replace("ConsumableSlot", "ItemToken");
            Transform token = slot.parent.Find(tokenName);
            if (token == null)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = tokenName;
                cube.transform.SetParent(slot.parent, false);
                token = cube.transform;
            }

            token.position = new Vector3(slot.position.x, surface + 0.004f, slot.position.z);
            token.rotation = Quaternion.identity;
            token.localScale = new Vector3(slot.lossyScale.x * 0.85f, 0.008f, slot.lossyScale.z * 0.85f);
            var renderer = token.GetComponent<Renderer>();
            renderer.sharedMaterial = material;

            // Значок предмета лежит на жетоне; постоянной подписи с названием больше нет.
            Transform label = slot.parent.Find(slot.name.Replace("ConsumableSlot", "ItemLabel"));
            if (label != null)
            {
                Object.DestroyImmediate(label.gameObject);
            }

            string iconName = slot.name.Replace("ConsumableSlot", "ItemIcon");
            Transform icon = slot.parent.Find(iconName);
            if (icon == null)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = iconName;
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(slot.parent, false);
                icon = quad.transform;
            }

            float iconSize = Mathf.Min(token.lossyScale.x, token.lossyScale.z) * 0.92f;
            icon.position = new Vector3(token.position.x, token.position.y + token.lossyScale.y * 0.5f + 0.0006f, token.position.z);
            icon.rotation = Quaternion.Euler(90f, 0f, 0f);
            icon.localScale = new Vector3(iconSize, iconSize, 1f);
            var iconRenderer = icon.GetComponent<Renderer>();
            iconRenderer.sharedMaterial = iconMaterial;
            iconRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var view = GetOrAdd<BattleItemTokenView>(token.gameObject);
            view.Configure(kind, index, renderer, iconRenderer, token.GetComponent<Collider>());
            EditorUtility.SetDirty(view);
            return view;
        }

        /// <summary>Создаёт подпись в мировых координатах.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="fontSize">Размер шрифта надписи.</param>
        /// <param name="alignment">Выравнивание надписи внутри её области.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="value">Значение, которое следует применить.</param>
        private static TextMeshPro WorldText(Transform parent, string objectName, float fontSize, TextAlignmentOptions alignment, Vector2 size, string value)
        {
            Transform existing = parent.Find(objectName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(objectName);
            go.transform.SetParent(parent, false);
            TextMeshPro text = GetOrAdd<TextMeshPro>(go);
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.rectTransform.sizeDelta = size;
            text.text = value;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return text;
        }

        /// <summary>
        /// Возвращает указанные сериализованные поля компонента к значениям по умолчанию из кода
        /// (сцена хранит старые значения, и новые настройки темпа и раскладки иначе не применились бы).
        /// </summary>
        /// <param name="component">Компонент Unity для настройки или поиска.</param>
        /// <param name="fields">Имена или список полей для обработки.</param>
        private static void ResetToDefaults<T>(T component, params string[] fields) where T : Component
        {
            var temp = new GameObject("DefaultsProbe") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var source = new SerializedObject(temp.AddComponent<T>());
                var target = new SerializedObject(component);
                foreach (string field in fields)
                {
                    SerializedProperty property = source.FindProperty(field);
                    if (property != null)
                    {
                        target.CopyFromSerializedProperty(property);
                    }
                }

                target.ApplyModifiedPropertiesWithoutUndo();
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        /// <summary>Загружает ссылку на действие ввода для настройки сцены.</summary>
        /// <param name="path">Путь к объекту или файлу.</param>
        private static InputActionReference ActionReference(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(InputActionsPath).OfType<InputActionReference>()
                                .FirstOrDefault(reference => reference.action != null && $"{reference.action.actionMap.name}/{reference.action.name}" == path);
        }

        /// <summary>Ищет объект сцены по указанному пути.</summary>
        /// <param name="path">Путь к объекту или файлу.</param>
        private static Transform Find(string path)
        {
            string[] parts = path.Split('/');
            GameObject root = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(go => go.name == "Saloon");
            Transform current = root != null ? root.transform : null;
            foreach (string part in parts)
            {
                if (current == null)
                {
                    break;
                }

                current = FindDeep(current, part);
            }

            if (current == null)
            {
                Debug.LogError($"{nameof(SaloonBattleSceneSetup)}: object '{path}' not found in the Saloon scene.");
            }

            return current;
        }

        /// <summary>Рекурсивно ищет дочерний объект с указанным именем.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="childName">Имя дочернего объекта.</param>
        private static Transform FindDeep(Transform parent, string childName)
        {
            Transform direct = parent.Find(childName);
            if (direct != null)
            {
                return direct;
            }

            foreach (Transform child in parent)
            {
                Transform found = FindDeep(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>Находит или создаёт дочерний объект.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="childName">Имя дочернего объекта.</param>
        private static Transform Child(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            if (child == null)
            {
                child = new GameObject(childName).transform;
                child.SetParent(parent, false);
            }

            return child;
        }

        /// <summary>Возвращает компонент заданного типа, добавляя его при необходимости.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }

        /// <summary>Назначает ссылку сериализованному свойству компонента.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="property">Имя сериализуемого свойства.</param>
        /// <param name="value">Значение, которое следует применить.</param>
        private static void SetReference(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Назначает числовое значение сериализованному свойству компонента.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="property">Имя сериализуемого свойства.</param>
        /// <param name="value">Значение, которое следует применить.</param>
        private static void SetFloat(Object target, string property, float value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
