using System.Collections.Generic;
using System.IO;
using ChangingCard.Battle.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using Hat = ChangingCard.Battle.EditorTools.PlaceholderPortraitPainter.Hat;
using Look = ChangingCard.Battle.EditorTools.PlaceholderPortraitPainter.Look;
using Prop = ChangingCard.Battle.EditorTools.PlaceholderPortraitPainter.Prop;
using Backdrop = ChangingCard.Battle.EditorTools.PlaceholderPortraitPainter.Backdrop;

namespace ChangingCard.Battle.EditorTools
{
    /// <summary>
    /// Создаёт стартовый контент боя: карты двух стартовых фракций игрока — «Лесные существа» и «Воины» (по 10) — и их колоды
    /// (шаблоны начальной коллекции), смешанную стартовую колоду игрока, колоду босса, расходники, активные предметы, босса,
    /// настройку боя, временные портреты, набор значков, материалы и префаб карты.
    /// Уже существующие ассеты данных не перезаписываются, чтобы не потерять ручную балансировку; портреты-заглушки рисуются
    /// только для карт, у которых файла портрета ещё нет (замененные вручную изображения не трогаются); материалы и префаб
    /// карты пересоздаются. Карты прежних фракций (айтишники, богатыри, татары) выведены из игры: их Id и замены перечислены
    /// в таблице реестра (<see cref="RetiredCards"/>), а ассеты удаляет <see cref="MigrateFactions"/>. Рисованные ассеты (значки, орнамент линий,
    /// иллюстрация босса) лежат в Assets/Battle/Art и создаются скриптами из ArtSource — здесь только их импорт.
    /// Картам без постоянного Id назначается Id из их описания; уже назначенные Id не меняются. Все карты собираются
    /// в реестр <see cref="CardCatalog"/>, а идентификаторы проверяются на пропуски и повторы (см. <see cref="UpdateCardCatalog"/>).
    /// </summary>
    public static class BattleContentGenerator
    {
        /// <summary>Корневая папка контента боя.</summary>
        public const string Root = "Assets/Battle";

        /// <summary>Путь к настройке боя.</summary>
        public const string ConfigPath = Root + "/Data/BattleConfig.asset";

        /// <summary>Путь к префабу карты.</summary>
        public const string CardPrefabPath = Root + "/Prefabs/BattleCard.prefab";

        /// <summary>Путь к материалу портрета босса.</summary>
        public const string BossMaterialPath = Root + "/Materials/M_Battle_BossPortrait.mat";

        /// <summary>Путь к реестру всех карт.</summary>
        public const string CatalogPath = Root + "/Data/CardCatalog.asset";

        /// <summary>Путь к набору значков боя.</summary>
        public const string IconSetPath = Root + "/Data/BattleIconSet.asset";

        /// <summary>Путь к материалу орнамента линии.</summary>
        public const string LaneOrnamentMaterialPath = Root + "/Materials/M_Battle_LaneOrnament.mat";

        /// <summary>Путь к материалу значков (карты, жетоны).</summary>
        public const string IconMaterialPath = Root + "/Materials/M_Battle_Icon.mat";

        /// <summary>Путь к материалу кожи рук.</summary>
        public const string HandSkinMaterialPath = Root + "/Materials/M_Battle_HandSkin.mat";

        /// <summary>Путь к материалу манжет рук.</summary>
        public const string HandCuffMaterialPath = Root + "/Materials/M_Battle_HandCuff.mat";

        /// <summary>Путь к модели рук, держащих карты.</summary>
        public const string HandsModelPath = Root + "/Models/SM_BattleHands.fbx";

        /// <summary>Краткое описание хозяйки салуна для выбора противника в меню.</summary>
        public const string BossDescription = "Держит салун железной рукой. Играет завсегдатаями заведения и прикрывает щитом самую ценную карту, оказавшуюся под ударом.";

        private const string IconsFolder = Root + "/Art/Icons";
        private const string LaneOrnamentPath = Root + "/Art/T_Lane_Ornament.png";
        // Иллюстрация хозяйки салуна — обработанный sprite1 из корня проекта (фон удалён, руки дорисованы; см. ArtSource/Boss/Sprite1).
        // Прежняя векторная ковбойша T_Boss_Cowgirl.png остаётся в проекте, но боссу больше не назначается.
        private const string BossArtPath = Root + "/Art/T_Boss_Cowgirl_Sprite1.png";

        private const string CardBodyMeshPath = "Assets/MainMenu/Models/SM_MenuCard.fbx";
        private const string CardBackMaterialPath = "Assets/MainMenu/Materials/M_Menu_CardBack.mat";
        private const string CardFaceMaterialPath = "Assets/MainMenu/Materials/M_Menu_CardFace.mat";

        // Начальная коллекция игрока — все карты двух стартовых фракций (шаблонные колоды фракций, а не обязательные колоды).
        private static readonly string[] StarterDeckNames = { "Deck_ForestCreatures", "Deck_Warriors" };

        // Колоды выведенных фракций: удаляются при переходе на новые фракции.
        private static readonly string[] RetiredDeckNames = { "Deck_ItSpecialists", "Deck_Bogatyrs", "Deck_Tatars" };

        private const string StarterDeckName = "Deck_Starter";

        /// <summary>Параметры карты для генерации начального контента в редакторе.</summary>
        private sealed class CardSpec
        {
            /// <summary>Имя файла ассета и портрета.</summary>
            public string Id;

            /// <summary>Постоянный идентификатор карты; назначается один раз и дальше не зависит от имени файла.</summary>
            public string CardId;

            public string Name;
            public string Role;
            public Faction Faction;
            public int Cost;
            public int Attack;
            public int Health;
            public CardAbility Ability;
            public int Value;
            public CardAbilitySpec[] Extra;
            public Look Look;
        }

        /// <summary>
        /// Создаёт недостающий контент и пересоздаёт заглушки оформления.
        /// </summary>
        [MenuItem("ChangingCard/Battle/Generate Battle Content")]
        public static void Generate()
        {
            EnsureFolders();
            Texture2D badge = SaveTexture(PlaceholderPortraitPainter.PaintBadge(256), Root + "/Art/T_Battle_Badge.png", true);

            Dictionary<Faction, List<CardDefinition>> cardsByFaction = EnsureCards();
            DeckDefinition starterDeck = EnsurePlayerDecks(cardsByFaction);
            DeckDefinition bossDeck = Deck("Deck_Saloon", "Завсегдатаи салуна", Faction.Saloon, cardsByFaction[Faction.Saloon]);

            var consumables = new List<ConsumableDefinition>
            {
                Consumable("Consumable_ChakChak", "Чак-чак", "+2 энергии (не выше максимума)", ConsumableType.EnergySnack, 2),
                Consumable("Consumable_HerbalTea", "Травяной отвар", "Лечит вас на 3", ConsumableType.Heal, 3),
                Consumable("Consumable_Charm", "Оберег", "Своя карта: -2 урона от каждого удара до конца раунда", ConsumableType.Protect, 2),
                Consumable("Consumable_ThrowingKnife", "Метательный нож", "2 урона карте противника", ConsumableType.SmallDamage, 2),
                Consumable("Consumable_SpringWater", "Ключевая вода", "Снимает ослабления со своей карты", ConsumableType.Cleanse, 0)
            };

            ActiveItemDefinition whetstone = ActiveItem("ActiveItem_Whetstone", "whetstone", "Точильный камень", "Своя карта: +1 атаки навсегда. Перезарядка 2 р.", ActiveItemType.Whetstone, 1, 0, 2);
            ActiveItemDefinition cover = ActiveItem("ActiveItem_SaloonCover", "saloon_cover", "Покровительство салуна", "Своя карта: щит 2 до конца раунда и +2 здоровья. Перезарядка 2 р.", ActiveItemType.SaloonCover, 2, 2, 2);

            BossDefinition boss = LoadOrCreate<BossDefinition>($"{Root}/Data/Bosses/Boss_SaloonOwner.asset", out bool bossCreated);
            if (bossCreated)
            {
                boss.Configure("saloon_owner", "Долли Шпора", "хозяйка салуна", 25, bossDeck,
                               "Крыша заведения", "Раз в 3 раунда: щит 3 самой ценной карте под ударом", 3, 2, cover);
                boss.ConfigureMenu(BossDescription, "Saloon");
            }

            // Босс — рисованная ковбойша (ArtSource/Boss); заглушка рисуется, только если иллюстрации нет.
            Texture2D bossPortrait = ImportBossArt();
            if (bossPortrait == null)
            {
                bossPortrait = SaveTexture(PlaceholderPortraitPainter.PaintStanding(new Look
                {
                    Background = new Color(0.30f, 0.20f, 0.14f), Cloth = new Color(0.28f, 0.22f, 0.20f), Accent = new Color(0.20f, 0.14f, 0.10f),
                    Hair = new Color(0.20f, 0.18f, 0.16f), Hat = Hat.Cowboy, Eyepatch = true, Moustache = true, Width = 1.25f, Prop = Prop.Bottle
                }, 480, 1024, 99), $"{Root}/Art/T_Boss_SaloonOwner.png", false);
            }

            boss.SetPortrait(bossPortrait);
            EditorUtility.SetDirty(boss);

            BattleConfig config = LoadOrCreate<BattleConfig>(ConfigPath, out bool configCreated);
            if (configCreated)
            {
                config.Configure(starterDeck, consumables, boss, whetstone, new[] { whetstone, cover });
                config.ConfigureBosses(new[] { boss });
            }

            EditorUtility.SetDirty(config);
            BuildIconSet();
            BuildMaterials(badge, bossPortrait);
            ImportHandsModel();
            BuildCardPrefab();
            AssetDatabase.SaveAssets();
            UpdateCardCatalog();

            // Наборы карт и награды боссов: только недостающее, ручные правки не перезаписываются.
            BossRewardSetup.SetupRewards();
            BossPhaseSetup.SetupPhases();
            BossMechanicsSetup.SetupMechanics();
            MigrateFactions();
            AssetDatabase.Refresh();
            Debug.Log($"{nameof(BattleContentGenerator)}: battle content is ready in {Root}.");
        }

        /// <summary>
        /// Переход на стартовые фракции «Лесные существа» и «Воины»: создаёт их карты, портреты-заглушки (если файлов нет)
        /// и колоды, делает смешанную стартовую колоду колодой игрока, а колоды фракций — начальной коллекцией (если там
        /// были колоды прежних фракций), записывает в реестр таблицу выведенных карт и удаляет из проекта ассеты выведенных
        /// карт, их портреты-заглушки и колоды. Повторный запуск ничего не меняет.
        /// </summary>
        [MenuItem("ChangingCard/Battle/Migrate To Forest And Warriors")]
        public static void MigrateFactions()
        {
            EnsureFolders();
            Dictionary<Faction, List<CardDefinition>> cardsByFaction = EnsureCards();
            DeckDefinition starterDeck = EnsurePlayerDecks(cardsByFaction);

            var retiredIds = new HashSet<string>();
            foreach (RetiredCardId entry in RetiredCards())
            {
                retiredIds.Add(entry.OldId);
            }

            var config = AssetDatabase.LoadAssetAtPath<BattleConfig>(ConfigPath);
            var catalog = AssetDatabase.LoadAssetAtPath<CardCatalog>(CatalogPath);
            if (config != null)
            {
                if (config.PlayerDeck == null || IsRetiredDeck(config.PlayerDeck))
                {
                    config.ConfigurePlayerDeck(starterDeck);
                }

                bool oldStarters = config.StarterDecks.Count == 0;
                foreach (DeckDefinition deck in config.StarterDecks)
                {
                    oldStarters |= deck == null || IsRetiredDeck(deck);
                }

                if (oldStarters)
                {
                    var starters = new List<DeckDefinition>();
                    foreach (string deckName in StarterDeckNames)
                    {
                        starters.Add(AssetDatabase.LoadAssetAtPath<DeckDefinition>($"{Root}/Data/Decks/{deckName}.asset"));
                    }

                    config.ConfigureCollection(config.CardCatalog != null ? config.CardCatalog : catalog, starters);
                }

                EditorUtility.SetDirty(config);
            }

            if (catalog != null)
            {
                // Порядок показа в коллекции: лесные существа, воины, затем остальные (карты боссов).
                var kept = new List<CardDefinition>(cardsByFaction[Faction.ForestCreatures]);
                kept.AddRange(cardsByFaction[Faction.Warriors]);
                foreach (CardDefinition card in catalog.Cards)
                {
                    if (card != null && !retiredIds.Contains(card.Id) && !kept.Contains(card))
                    {
                        kept.Add(card);
                    }
                }

                catalog.Configure(kept);
                catalog.ConfigureRetired(RetiredCards());
                EditorUtility.SetDirty(catalog);
            }

            int removed = 0;
            foreach (CardDefinition card in FindCardAssets())
            {
                if (!retiredIds.Contains(card.Id))
                {
                    continue;
                }

                string portraitPath = card.Portrait != null ? AssetDatabase.GetAssetPath(card.Portrait) : null;
                AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(card));
                if (!string.IsNullOrEmpty(portraitPath) && portraitPath.StartsWith($"{Root}/Art/Portraits/T_Portrait_", System.StringComparison.Ordinal))
                {
                    AssetDatabase.DeleteAsset(portraitPath);
                }

                removed++;
            }

            foreach (string deckName in RetiredDeckNames)
            {
                AssetDatabase.DeleteAsset($"{Root}/Data/Decks/{deckName}.asset");
            }

            foreach (string folder in new[] { "ItSpecialists", "Bogatyrs", "Tatars" })
            {
                string path = $"{Root}/Data/Cards/{folder}";
                if (AssetDatabase.IsValidFolder(path) && AssetDatabase.FindAssets(string.Empty, new[] { path }).Length == 0)
                {
                    AssetDatabase.DeleteAsset(path);
                }
            }

            AssetDatabase.SaveAssets();
            UpdateCardCatalog();
            Debug.Log($"{nameof(BattleContentGenerator)}: стартовые фракции — лесные существа и воины; выведено карт: {removed}.");
        }

        /// <summary>
        /// Выведенные из игры карты прежних фракций и их замены. Каждой прежней карте игрока соответствует своя новая карта
        /// со схожей ролью, поэтому колода из старого сохранения сохраняет размер и не получает лишних копий.
        /// Прежние Id не переиспользуются.
        /// </summary>
        public static IReadOnlyList<RetiredCardId> RetiredCards()
        {
            return new[]
            {
                // Айтишники.
                new RetiredCardId("it_intern", "wr_recruit"),
                new RetiredCardId("it_developer", "wr_mercenary"),
                new RetiredCardId("it_tester", "fr_witch"),
                new RetiredCardId("it_sysadmin", "fr_herbalist"),
                new RetiredCardId("it_engineer", "fr_navka"),
                new RetiredCardId("it_teamlead", "wr_standard_bearer"),

                // Богатыри.
                new RetiredCardId("bg_ilya_muromets", "wr_fallen_knight"),
                new RetiredCardId("bg_dobrynya_nikitich", "wr_shieldbearer"),
                new RetiredCardId("bg_alyosha_popovich", "wr_spearman"),
                new RetiredCardId("bg_ratibor", "wr_man_at_arms"),
                new RetiredCardId("bg_svetozar", "wr_swordsman"),
                new RetiredCardId("bg_mikula_selyaninovich", "fr_vodyanoy"),

                // Татары.
                new RetiredCardId("tt_aidar", "fr_leshy"),
                new RetiredCardId("tt_bulat", "wr_archer"),
                new RetiredCardId("tt_rustam", "fr_rusalka"),
                new RetiredCardId("tt_kamil", "fr_kikimora"),
                new RetiredCardId("tt_zarina", "wr_robber"),
                new RetiredCardId("tt_tagir", "fr_werewolf")
            };
        }

        /// <summary>Определяет, относится ли колода к выведенному из обращения контенту.</summary>
        /// <param name="deck">Колода или её состав.</param>
        private static bool IsRetiredDeck(DeckDefinition deck)
        {
            return System.Array.IndexOf(RetiredDeckNames, deck.name) >= 0;
        }

        /// <summary>
        /// Создаёт недостающие карты (существующие не перезаписываются) и рисует портреты-заглушки тем, у кого файла портрета нет.
        /// </summary>
        private static Dictionary<Faction, List<CardDefinition>> EnsureCards()
        {
            var cardsByFaction = new Dictionary<Faction, List<CardDefinition>>();
            int seed = 11;
            foreach (CardSpec spec in CardSpecs())
            {
                CardDefinition card = LoadOrCreate<CardDefinition>($"{Root}/Data/Cards/{spec.Faction}/{spec.Id}.asset", out bool created);
                if (created)
                {
                    card.Configure(spec.Name, spec.Role, spec.Faction, spec.Cost, spec.Attack, spec.Health, spec.Ability, spec.Value);
                    card.ConfigureAbilities(spec.Extra ?? new CardAbilitySpec[0]);
                    card.AssignId(spec.CardId);
                }

                string portraitPath = $"{Root}/Art/Portraits/T_Portrait_{spec.Id}.png";
                Texture2D portrait = AssetDatabase.LoadAssetAtPath<Texture2D>(portraitPath);
                if (portrait == null)
                {
                    portrait = SaveTexture(PlaceholderPortraitPainter.PaintPortrait(spec.Look, 640, 512, seed), portraitPath, false);
                }

                seed++;
                if (card.Portrait == null || created)
                {
                    card.SetPortrait(portrait);
                }

                EditorUtility.SetDirty(card);
                if (!cardsByFaction.TryGetValue(spec.Faction, out List<CardDefinition> list))
                {
                    cardsByFaction[spec.Faction] = list = new List<CardDefinition>();
                }

                list.Add(card);
            }

            return cardsByFaction;
        }

        /// <summary>
        /// Колоды фракций (шаблоны начальной коллекции: все карты фракции по 2 копии) и смешанная стартовая колода игрока.
        /// </summary>
        /// <returns>Стартовая колода игрока.</returns>
        /// <param name="cardsByFaction">Карты, сгруппированные по фракциям.</param>
        private static DeckDefinition EnsurePlayerDecks(Dictionary<Faction, List<CardDefinition>> cardsByFaction)
        {
            Deck(StarterDeckNames[0], "Лесные существа", Faction.ForestCreatures, cardsByFaction[Faction.ForestCreatures]);
            Deck(StarterDeckNames[1], "Воины", Faction.Warriors, cardsByFaction[Faction.Warriors]);

            // Стартовая колода — простые карты обеих фракций вперемешку (18 карт): можно сразу идти в бой и перестраивать.
            var starter = new List<CardDefinition>();
            foreach (string id in new[] { "fr_drowned", "fr_bog_dweller", "fr_witch", "fr_leshy", "fr_werewolf", "wr_recruit", "wr_spearman", "wr_archer", "wr_swordsman" })
            {
                CardDefinition card = cardsByFaction[id.StartsWith("fr_", System.StringComparison.Ordinal) ? Faction.ForestCreatures : Faction.Warriors].Find(entry => entry.Id == id);
                if (card != null)
                {
                    starter.Add(card);
                }
            }

            return Deck(StarterDeckName, "Стартовая колода", Faction.Warriors, starter);
        }

        /// <summary>
        /// Назначает Id картам без него (по описанию карты, найденному по имени ассета), собирает все карты в реестр,
        /// задаёт настройке боя реестр и начальные колоды, если они не заданы, и проверяет идентификаторы.
        /// Уже назначенные Id, порядок реестра и заданные вручную данные коллекции не меняются. Оформление не пересоздаётся.
        /// </summary>
        /// <returns>True, если идентификаторы в порядке.</returns>
        [MenuItem("ChangingCard/Battle/Update Card Ids And Catalog")]
        public static bool UpdateCardCatalog()
        {
            var specIds = new Dictionary<string, string>();
            foreach (CardSpec spec in CardSpecs())
            {
                specIds[spec.Id] = spec.CardId;
            }

            List<CardDefinition> cards = FindCardAssets();
            foreach (CardDefinition card in cards)
            {
                if (string.IsNullOrEmpty(card.Id) && specIds.TryGetValue(card.name, out string cardId))
                {
                    card.AssignId(cardId);
                    EditorUtility.SetDirty(card);
                    Debug.Log($"{nameof(BattleContentGenerator)}: card '{AssetDatabase.GetAssetPath(card)}' gets id '{cardId}'.");
                }
            }

            CardCatalog catalog = LoadOrCreate<CardCatalog>(CatalogPath, out bool catalogCreated);
            var catalogCards = new List<CardDefinition>();
            foreach (CardDefinition card in catalog.Cards)
            {
                if (card != null && !catalogCards.Contains(card))
                {
                    catalogCards.Add(card);
                }
            }

            int before = catalogCards.Count;
            foreach (CardDefinition card in cards)
            {
                if (!catalogCards.Contains(card))
                {
                    catalogCards.Add(card);
                }
            }

            if (catalogCreated || catalogCards.Count != before || catalogCards.Count != catalog.Cards.Count)
            {
                catalog.Configure(catalogCards);
                EditorUtility.SetDirty(catalog);
            }

            var config = AssetDatabase.LoadAssetAtPath<BattleConfig>(ConfigPath);
            if (config != null && (config.CardCatalog == null || config.StarterDecks.Count == 0))
            {
                var starterDecks = new List<DeckDefinition>(config.StarterDecks);
                if (starterDecks.Count == 0)
                {
                    foreach (string deckName in StarterDeckNames)
                    {
                        var deck = AssetDatabase.LoadAssetAtPath<DeckDefinition>($"{Root}/Data/Decks/{deckName}.asset");
                        if (deck != null)
                        {
                            starterDecks.Add(deck);
                        }
                    }
                }

                config.ConfigureCollection(config.CardCatalog != null ? config.CardCatalog : catalog, starterDecks);
                EditorUtility.SetDirty(config);
            }

            AssetDatabase.SaveAssets();
            return ValidateCardIds();
        }

        /// <summary>
        /// Проверяет, что у всех карт проекта есть уникальный Id и все они есть в реестре. Ничего не меняет.
        /// </summary>
        /// <returns>True, если проблем нет.</returns>
        [MenuItem("ChangingCard/Battle/Validate Card Ids")]
        public static bool ValidateCardIds()
        {
            List<CardDefinition> cards = FindCardAssets();
            CardIdReport report = CardIdReport.Inspect(cards);
            var problems = new List<string>();
            if (!report.IsValid)
            {
                problems.Add(report.Describe(AssetDatabase.GetAssetPath));
            }

            var catalog = AssetDatabase.LoadAssetAtPath<CardCatalog>(CatalogPath);
            if (catalog == null)
            {
                problems.Add($"Нет реестра карт {CatalogPath}.");
            }
            else
            {
                CardIdReport catalogReport = CardIdReport.Inspect(catalog.Cards);
                if (catalogReport.NullEntries > 0)
                {
                    problems.Add($"В реестре пустых ссылок: {catalogReport.NullEntries}.");
                }

                foreach (CardDefinition card in cards)
                {
                    if (!ContainsCard(catalog, card))
                    {
                        problems.Add($"Карты {AssetDatabase.GetAssetPath(card)} нет в реестре.");
                    }
                }
            }

            if (problems.Count > 0)
            {
                Debug.LogError($"{nameof(BattleContentGenerator)}: {string.Join("\n", problems)}");
                return false;
            }

            Debug.Log($"{nameof(BattleContentGenerator)}: {cards.Count} cards, ids are unique and all cards are in the catalog.");
            return true;
        }

        /// <summary>Проверяет наличие карты в каталоге.</summary>
        /// <param name="catalog">Каталог определений карт.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        private static bool ContainsCard(CardCatalog catalog, CardDefinition card)
        {
            foreach (CardDefinition entry in catalog.Cards)
            {
                if (entry == card)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Загружает зарегистрированные в проекте ассеты карт.</summary>
        private static List<CardDefinition> FindCardAssets()
        {
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(CardDefinition), new[] { Root }))
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            paths.Sort(System.StringComparer.Ordinal);
            var cards = new List<CardDefinition>();
            foreach (string path in paths)
            {
                var card = AssetDatabase.LoadAssetAtPath<CardDefinition>(path);
                if (card != null)
                {
                    cards.Add(card);
                }
            }

            return cards;
        }

        /// <summary>Перечисляет параметры карт для генератора содержимого.</summary>
        private static IEnumerable<CardSpec> CardSpecs()
        {
            Color saloonBg = new Color(0.78f, 0.66f, 0.50f);
            Color brown = new Color(0.32f, 0.22f, 0.14f);
            Color blond = new Color(0.85f, 0.70f, 0.40f);
            Color grey = new Color(0.62f, 0.60f, 0.58f);

            // Лесные существа: тёмная чаща, болотные и бледные тона, светящиеся глаза — яд, ослабление, ловушки,
            // перемещение, лечение, возврат из сброса; телом в среднем слабее воинов, без брони и защиты соседей.
            Color forestBg = new Color(0.20f, 0.27f, 0.20f);
            Color moss = new Color(0.30f, 0.38f, 0.20f);
            Color reed = new Color(0.55f, 0.48f, 0.26f);
            yield return new CardSpec { Id = "FR_Drowned", CardId = "fr_drowned", Name = "Утопец", Role = "Нечисть", Faction = Faction.ForestCreatures, Cost = 1, Attack = 1, Health = 3,
                Look = new Look { Background = forestBg, Backdrop = Backdrop.Forest, Skin = new Color(0.60f, 0.70f, 0.62f), Cloth = new Color(0.30f, 0.34f, 0.30f), Accent = new Color(0.24f, 0.32f, 0.28f),
                                  Hair = new Color(0.18f, 0.26f, 0.22f), Long = true, GlowEyes = true, EyeColor = new Color(0.75f, 0.92f, 0.85f) } };
            yield return new CardSpec { Id = "FR_BogDweller", CardId = "fr_bog_dweller", Name = "Болотник", Role = "Нечисть болот", Faction = Faction.ForestCreatures, Cost = 2, Attack = 2, Health = 3,
                Extra = new[] { new CardAbilitySpec(AbilityTrigger.RoundEnd, AbilityEffectType.DamageCard, AbilityTarget.OppositeEnemy, 1) },
                Look = new Look { Background = forestBg, Backdrop = Backdrop.Forest, Skin = new Color(0.50f, 0.58f, 0.36f), Cloth = moss, Accent = reed, Hair = new Color(0.30f, 0.36f, 0.18f),
                                  BigBeard = true, Hat = Hat.Wreath, GlowEyes = true, Width = 1.2f, Prop = Prop.Staff } };
            yield return new CardSpec { Id = "FR_Rusalka", CardId = "fr_rusalka", Name = "Русалка", Role = "Дева омута", Faction = Faction.ForestCreatures, Cost = 2, Attack = 1, Health = 3, Ability = CardAbility.PushOpposite, Value = 1,
                Look = new Look { Background = forestBg, Backdrop = Backdrop.Forest, Skin = new Color(0.72f, 0.80f, 0.78f), Cloth = new Color(0.50f, 0.62f, 0.60f), Accent = new Color(0.88f, 0.88f, 0.95f),
                                  Hair = new Color(0.20f, 0.38f, 0.34f), Long = true, Hat = Hat.Wreath, Smile = true } };
            yield return new CardSpec { Id = "FR_Kikimora", CardId = "fr_kikimora", Name = "Кикимора", Role = "Болотная пакостница", Faction = Faction.ForestCreatures, Cost = 2, Attack = 1, Health = 2,
                Extra = new[] { new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.SetLaneTrap, AbilityTarget.ChosenEnemyLane, 0).WithTrap(AbilityEffectType.DamageCard, 2, 1) },
                Look = new Look { Background = forestBg, Backdrop = Backdrop.Forest, Skin = new Color(0.58f, 0.62f, 0.45f), Cloth = new Color(0.40f, 0.34f, 0.24f), Accent = new Color(0.35f, 0.25f, 0.18f),
                                  Hat = Hat.Headscarf, GlowEyes = true, EyeColor = new Color(0.95f, 0.62f, 0.20f), Width = 0.85f, Prop = Prop.Herbs } };
            yield return new CardSpec { Id = "FR_Witch", CardId = "fr_witch", Name = "Ведьма", Role = "Ведунья", Faction = Faction.ForestCreatures, Cost = 3, Attack = 1, Health = 3, Ability = CardAbility.WeakenTarget, Value = 2,
                Look = new Look { Background = forestBg, Backdrop = Backdrop.Forest, Skin = new Color(0.86f, 0.78f, 0.68f), Cloth = new Color(0.22f, 0.18f, 0.24f), Accent = new Color(0.55f, 0.20f, 0.20f),
                                  Hair = grey, Long = true, Hat = Hat.Hood, Prop = Prop.SkullStaff } };
            yield return new CardSpec { Id = "FR_Leshy", CardId = "fr_leshy", Name = "Леший", Role = "Хозяин чащи", Faction = Faction.ForestCreatures, Cost = 3, Attack = 3, Health = 4, Ability = CardAbility.Mobile,
                Look = new Look { Background = forestBg, Backdrop = Backdrop.Forest, Skin = new Color(0.50f, 0.40f, 0.28f), Cloth = moss, Accent = reed, Hair = new Color(0.28f, 0.36f, 0.18f),
                                  BigBeard = true, Hat = Hat.Antlers, GlowEyes = true, EyeColor = new Color(0.70f, 0.95f, 0.40f), Width = 1.2f } };
            yield return new CardSpec { Id = "FR_Herbalist", CardId = "fr_herbalist", Name = "Знахарка", Role = "Лесная травница", Faction = Faction.ForestCreatures, Cost = 3, Attack = 1, Health = 4,
                Extra = new[] { new CardAbilitySpec(AbilityTrigger.RoundEnd, AbilityEffectType.Heal, AbilityTarget.AdjacentAllies, 1) },
                Look = new Look { Background = forestBg, Backdrop = Backdrop.Forest, Cloth = new Color(0.62f, 0.58f, 0.45f), Accent = new Color(0.50f, 0.30f, 0.20f), Hair = brown,
                                  Hat = Hat.Headscarf, Smile = true, Prop = Prop.Herbs } };
            yield return new CardSpec { Id = "FR_Navka", CardId = "fr_navka", Name = "Навка", Role = "Неупокоенная", Faction = Faction.ForestCreatures, Cost = 3, Attack = 2, Health = 2,
                Extra = new[] { new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.ReturnFromDiscard, AbilityTarget.ChosenOwnDiscard, 0) },
                Look = new Look { Background = forestBg, Backdrop = Backdrop.Forest, Skin = new Color(0.80f, 0.84f, 0.86f), Cloth = new Color(0.85f, 0.86f, 0.84f), Accent = new Color(0.60f, 0.66f, 0.70f),
                                  Hair = new Color(0.12f, 0.12f, 0.14f), Long = true, GlowEyes = true, EyeColor = new Color(0.60f, 0.85f, 1f) } };
            yield return new CardSpec { Id = "FR_Werewolf", CardId = "fr_werewolf", Name = "Волколак", Role = "Оборотень", Faction = Faction.ForestCreatures, Cost = 4, Attack = 4, Health = 5,
                Look = new Look { Background = forestBg, Backdrop = Backdrop.Forest, Skin = new Color(0.48f, 0.44f, 0.40f), Cloth = new Color(0.40f, 0.38f, 0.36f), Accent = new Color(0.35f, 0.28f, 0.20f),
                                  Hair = new Color(0.32f, 0.28f, 0.24f), Beard = true, Hat = Hat.Hood, Fangs = true, GlowEyes = true, EyeColor = new Color(1f, 0.75f, 0.20f), Width = 1.3f } };
            yield return new CardSpec { Id = "FR_Vodyanoy", CardId = "fr_vodyanoy", Name = "Водяной", Role = "Владыка омутов", Faction = Faction.ForestCreatures, Cost = 5, Attack = 3, Health = 6,
                Extra = new[] { new CardAbilitySpec(AbilityTrigger.OnPlay, AbilityEffectType.DamageCard, AbilityTarget.AllEnemies, 1) },
                Look = new Look { Background = forestBg, Backdrop = Backdrop.Forest, Skin = new Color(0.40f, 0.56f, 0.52f), Cloth = new Color(0.20f, 0.32f, 0.34f), Accent = reed,
                                  Hair = new Color(0.22f, 0.38f, 0.30f), BigBeard = true, Hat = Hat.Wreath, GlowEyes = true, Width = 1.35f, Prop = Prop.Staff } };

            // Воины: грязное приземлённое средневековье — сталь, кожа, знамёна; честные характеристики, строй
            // (защита и усиление соседей), броня, контратака, удар по условию. Защита — по одной карте каждого вида.
            Color campBg = new Color(0.55f, 0.50f, 0.43f);
            Color leather = new Color(0.40f, 0.28f, 0.18f);
            Color steel = new Color(0.58f, 0.60f, 0.62f);
            Color bannerRed = new Color(0.60f, 0.16f, 0.12f);
            Color ochre = new Color(0.75f, 0.55f, 0.20f);
            yield return new CardSpec { Id = "WR_Recruit", CardId = "wr_recruit", Name = "Новобранец", Role = "Ополченец", Faction = Faction.Warriors, Cost = 1, Attack = 2, Health = 1,
                Look = new Look { Background = campBg, Backdrop = Backdrop.Banner, Cloth = new Color(0.50f, 0.40f, 0.28f), Accent = bannerRed, Hair = brown, Prop = Prop.Staff } };
            yield return new CardSpec { Id = "WR_Mercenary", CardId = "wr_mercenary", Name = "Наёмник", Role = "Меч за плату", Faction = Faction.Warriors, Cost = 2, Attack = 3, Health = 2,
                Look = new Look { Background = campBg, Backdrop = Backdrop.Banner, Cloth = leather, Accent = ochre, Hair = brown, Hat = Hat.Coif, Moustache = true, Prop = Prop.Axe } };
            yield return new CardSpec { Id = "WR_Spearman", CardId = "wr_spearman", Name = "Копейщик", Role = "Пехота", Faction = Faction.Warriors, Cost = 2, Attack = 2, Health = 3, Ability = CardAbility.GiantSlayer, Value = 2,
                Look = new Look { Background = campBg, Backdrop = Backdrop.Banner, Cloth = new Color(0.45f, 0.42f, 0.38f), Accent = bannerRed, Hair = brown, Hat = Hat.Helmet, Beard = true, Prop = Prop.Spear } };
            yield return new CardSpec { Id = "WR_Archer", CardId = "wr_archer", Name = "Лучник", Role = "Стрелок", Faction = Faction.Warriors, Cost = 2, Attack = 2, Health = 2, Ability = CardAbility.OpenLaneStrike, Value = 2,
                Look = new Look { Background = campBg, Backdrop = Backdrop.Banner, Cloth = new Color(0.35f, 0.33f, 0.22f), Accent = new Color(0.30f, 0.38f, 0.22f), Hair = blond, Hat = Hat.Hood, Prop = Prop.Bow } };
            yield return new CardSpec { Id = "WR_Swordsman", CardId = "wr_swordsman", Name = "Мечник", Role = "Пехота", Faction = Faction.Warriors, Cost = 3, Attack = 3, Health = 4,
                Look = new Look { Background = campBg, Backdrop = Backdrop.Banner, Cloth = steel, Accent = ochre, Hair = brown, Hat = Hat.Coif, Beard = true, Prop = Prop.Sword } };
            yield return new CardSpec { Id = "WR_Shieldbearer", CardId = "wr_shieldbearer", Name = "Щитоносец", Role = "Строй", Faction = Faction.Warriors, Cost = 3, Attack = 1, Health = 5, Ability = CardAbility.GuardNeighbors, Value = 1,
                Look = new Look { Background = campBg, Backdrop = Backdrop.Banner, Cloth = leather, Accent = bannerRed, Hair = brown, Hat = Hat.Helmet, Moustache = true, Width = 1.2f, Prop = Prop.TowerShield } };
            yield return new CardSpec { Id = "WR_Robber", CardId = "wr_robber", Name = "Разбойник", Role = "Лесной тать", Faction = Faction.Warriors, Cost = 3, Attack = 2, Health = 2, Ability = CardAbility.Outflank,
                Look = new Look { Background = campBg, Backdrop = Backdrop.Banner, Cloth = new Color(0.20f, 0.18f, 0.16f), Accent = new Color(0.30f, 0.26f, 0.22f), Hair = Color.black, Hat = Hat.Hood,
                                  Eyepatch = true, Smile = true, Prop = Prop.Dagger } };
            yield return new CardSpec { Id = "WR_StandardBearer", CardId = "wr_standard_bearer", Name = "Знаменосец", Role = "Отряд", Faction = Faction.Warriors, Cost = 4, Attack = 2, Health = 4, Ability = CardAbility.AllyAttackAura, Value = 1,
                Look = new Look { Background = campBg, Backdrop = Backdrop.Banner, Cloth = new Color(0.48f, 0.44f, 0.40f), Accent = bannerRed, Hair = grey, Hat = Hat.PlumedHelmet, Beard = true, Prop = Prop.Spear } };
            yield return new CardSpec { Id = "WR_ManAtArms", CardId = "wr_man_at_arms", Name = "Латник", Role = "Тяжёлая пехота", Faction = Faction.Warriors, Cost = 4, Attack = 3, Health = 5, Ability = CardAbility.Armor, Value = 1,
                Look = new Look { Background = campBg, Backdrop = Backdrop.Banner, Cloth = steel, Accent = new Color(0.30f, 0.34f, 0.44f), Hair = brown, Hat = Hat.Helmet, Width = 1.25f, Prop = Prop.RoundShield } };
            yield return new CardSpec { Id = "WR_FallenKnight", CardId = "wr_fallen_knight", Name = "Падший рыцарь", Role = "Наёмный клинок", Faction = Faction.Warriors, Cost = 5, Attack = 4, Health = 6,
                Extra = new[] { new CardAbilitySpec(AbilityTrigger.OnDamaged, AbilityEffectType.DamageCard, AbilityTarget.Source, 2).WithLimits(0, 1) },
                Look = new Look { Background = campBg, Backdrop = Backdrop.Banner, Cloth = new Color(0.18f, 0.17f, 0.18f), Accent = new Color(0.55f, 0.45f, 0.20f), Hair = grey, Hat = Hat.Helmet,
                                  BigBeard = true, Width = 1.2f, Prop = Prop.Sword } };

            // Колода босса: завсегдатаи салуна.
            yield return new CardSpec { Id = "SL_Drunkard", CardId = "sl_drunkard", Name = "Пьяный ковбой", Role = "Завсегдатай", Faction = Faction.Saloon, Cost = 1, Attack = 1, Health = 2,
                Look = new Look { Background = saloonBg, Cloth = new Color(0.55f, 0.35f, 0.25f), Accent = new Color(0.45f, 0.30f, 0.18f), Hair = brown, Hat = Hat.Cowboy, Beard = true, Prop = Prop.Bottle } };
            yield return new CardSpec { Id = "SL_Barmaid", CardId = "sl_barmaid", Name = "Буфетчица Глаша", Role = "Завсегдатай", Faction = Faction.Saloon, Cost = 2, Attack = 0, Health = 3, Ability = CardAbility.EnergyGenerator, Value = 1,
                Look = new Look { Background = saloonBg, Cloth = new Color(0.65f, 0.30f, 0.30f), Accent = Color.white, Hair = new Color(0.55f, 0.25f, 0.15f), Long = true, Smile = true, Prop = Prop.Tray } };
            yield return new CardSpec { Id = "SL_Cardsharp", CardId = "sl_cardsharp", Name = "Шулер", Role = "Завсегдатай", Faction = Faction.Saloon, Cost = 2, Attack = 2, Health = 2, Ability = CardAbility.WeakenOpposite, Value = 1,
                Look = new Look { Background = saloonBg, Cloth = new Color(0.20f, 0.20f, 0.22f), Accent = new Color(0.65f, 0.15f, 0.12f), Hair = Color.black, Moustache = true, Tie = true, Prop = Prop.Cards } };
            yield return new CardSpec { Id = "SL_Bouncer", CardId = "sl_bouncer", Name = "Вышибала", Role = "Завсегдатай", Faction = Faction.Saloon, Cost = 3, Attack = 2, Health = 4, Ability = CardAbility.GuardNeighbors, Value = 1,
                Look = new Look { Background = saloonBg, Cloth = new Color(0.35f, 0.35f, 0.38f), Accent = new Color(0.25f, 0.25f, 0.25f), Bald = true, Moustache = true, Hair = brown, Width = 1.3f } };
            yield return new CardSpec { Id = "SL_Gunslinger", CardId = "sl_gunslinger", Name = "Стрелок", Role = "Завсегдатай", Faction = Faction.Saloon, Cost = 3, Attack = 3, Health = 2, Ability = CardAbility.OpenLaneStrike, Value = 1,
                Look = new Look { Background = saloonBg, Cloth = new Color(0.50f, 0.40f, 0.28f), Accent = new Color(0.30f, 0.20f, 0.12f), Hair = brown, Hat = Hat.Cowboy, Moustache = true } };
            yield return new CardSpec { Id = "SL_Brute", CardId = "sl_brute", Name = "Громила", Role = "Завсегдатай", Faction = Faction.Saloon, Cost = 5, Attack = 4, Health = 6, Ability = CardAbility.Armor, Value = 1,
                Look = new Look { Background = saloonBg, Cloth = new Color(0.40f, 0.28f, 0.20f), Accent = new Color(0.25f, 0.18f, 0.12f), Hair = brown, Bald = true, BigBeard = true, Width = 1.4f } };
        }

        /// <summary>Создаёт или обновляет ассет колоды из набора карт.</summary>
        /// <param name="fileName">Имя файла создаваемого ассета.</param>
        /// <param name="title">Заголовок элемента.</param>
        /// <param name="faction">Фракция карты или колоды.</param>
        /// <param name="cards">Карты, участвующие в операции.</param>
        private static DeckDefinition Deck(string fileName, string title, Faction faction, List<CardDefinition> cards)
        {
            DeckDefinition deck = LoadOrCreate<DeckDefinition>($"{Root}/Data/Decks/{fileName}.asset", out bool created);
            if (created)
            {
                var entries = new List<DeckDefinition.Entry>();
                foreach (CardDefinition card in cards)
                {
                    entries.Add(new DeckDefinition.Entry(card, 2));
                }

                deck.Configure(title, faction, entries);
                EditorUtility.SetDirty(deck);
            }

            return deck;
        }

        /// <summary>Создаёт или обновляет описание расходуемого предмета.</summary>
        /// <param name="fileName">Имя файла создаваемого ассета.</param>
        /// <param name="title">Заголовок элемента.</param>
        /// <param name="description">Подробное описание.</param>
        /// <param name="type">Тип создаваемого объекта или применяемого эффекта.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        private static ConsumableDefinition Consumable(string fileName, string title, string description, ConsumableType type, int amount)
        {
            ConsumableDefinition item = LoadOrCreate<ConsumableDefinition>($"{Root}/Data/Consumables/{fileName}.asset", out bool created);
            if (created)
            {
                item.Configure(title, description, type, amount);
                EditorUtility.SetDirty(item);
            }

            return item;
        }

        /// <summary>Создаёт или обновляет описание активного предмета.</summary>
        /// <param name="fileName">Имя файла создаваемого ассета.</param>
        /// <param name="id">Идентификатор записи.</param>
        /// <param name="title">Заголовок элемента.</param>
        /// <param name="description">Подробное описание.</param>
        /// <param name="type">Тип создаваемого объекта или применяемого эффекта.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="secondary">Дополнительный числовой параметр эффекта.</param>
        /// <param name="cooldown">Число раундов до повторного применения.</param>
        private static ActiveItemDefinition ActiveItem(string fileName, string id, string title, string description, ActiveItemType type, int amount, int secondary, int cooldown)
        {
            ActiveItemDefinition item = LoadOrCreate<ActiveItemDefinition>($"{Root}/Data/Items/{fileName}.asset", out bool created);
            if (created)
            {
                item.Configure(id, title, description, type, amount, secondary, cooldown);
                EditorUtility.SetDirty(item);
            }

            return item;
        }

        /// <summary>Загружает ассет по пути или создаёт его при первом запуске генератора.</summary>
        /// <param name="path">Путь к объекту или файлу.</param>
        /// <param name="created">Признак создания нового объекта вместо загрузки существующего.</param>
        private static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;
            if (created)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? Root);
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        /// <summary>Экспортирует PNG и применяет настройки импорта в Unity.</summary>
        /// <param name="texture">Текстура оформления объекта.</param>
        /// <param name="path">Путь к объекту или файлу.</param>
        /// <param name="alpha">Непрозрачность от 0 до 1.</param>
        private static Texture2D SaveTexture(Texture2D texture, string path, bool alpha)
        {
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = alpha;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = true;
            ApplyQuality(importer, 4);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// Чёткая фильтрация для мелких деталей, которые видны под углом на столе и в руке:
        /// трилинейная фильтрация с анизотропией и сжатие высокого качества (без «ступенек» блочного сжатия).
        /// </summary>
        /// <param name="importer">Настройки импорта ассета.</param>
        /// <param name="aniso">Уровень анизотропной фильтрации текстуры.</param>
        private static void ApplyQuality(TextureImporter importer, int aniso)
        {
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = aniso;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        /// <summary>
        /// Импортирует рисованную иллюстрацию босса (если она есть) с прозрачностью и сохранением покрытия альфы в mip-уровнях.
        /// </summary>
        private static Texture2D ImportBossArt()
        {
            var importer = AssetImporter.GetAtPath(BossArtPath) as TextureImporter;
            if (importer == null)
            {
                return null;
            }

            // Спрайт с опорной точкой внизу по центру (поясной портрет «стоит» за стойкой); как текстура он же
            // используется материалом портрета и карточкой выбора босса в меню.
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            var spriteSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(spriteSettings);
            spriteSettings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            spriteSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(spriteSettings);
            importer.spritePixelsPerUnit = 1000f;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.5f;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            ApplyQuality(importer, 4);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(BossArtPath);
        }

        /// <summary>
        /// Импортирует значки как спрайты (с mip-уровнями — они видны и на столе) и собирает набор значков.
        /// Имена файлов: Ability_*, Consumable_*, ActiveItem_* по имени значения перечисления, Icon_Fallback.
        /// </summary>
        private static void BuildIconSet()
        {
            var abilities = new List<BattleIconSet.AbilityIcon>();
            foreach (CardAbility ability in System.Enum.GetValues(typeof(CardAbility)))
            {
                Sprite sprite = ability == CardAbility.None ? null : ImportIcon("Ability_" + ability);
                if (sprite != null)
                {
                    abilities.Add(new BattleIconSet.AbilityIcon { Ability = ability, Sprite = sprite });
                }
            }

            var consumables = new List<BattleIconSet.ConsumableIcon>();
            foreach (ConsumableType type in System.Enum.GetValues(typeof(ConsumableType)))
            {
                Sprite sprite = ImportIcon("Consumable_" + type);
                if (sprite != null)
                {
                    consumables.Add(new BattleIconSet.ConsumableIcon { Type = type, Sprite = sprite });
                }
            }

            var items = new List<BattleIconSet.ActiveItemIcon>();
            foreach (ActiveItemType type in System.Enum.GetValues(typeof(ActiveItemType)))
            {
                Sprite sprite = ImportIcon("ActiveItem_" + type);
                if (sprite != null)
                {
                    items.Add(new BattleIconSet.ActiveItemIcon { Type = type, Sprite = sprite });
                }
            }

            BattleIconSet set = LoadOrCreate<BattleIconSet>(IconSetPath, out _);
            set.Configure(abilities.ToArray(), consumables.ToArray(), items.ToArray(), ImportIcon("Icon_Fallback"));
            EditorUtility.SetDirty(set);
        }

        /// <summary>Загружает спрайт значка из каталога арта.</summary>
        /// <param name="fileName">Имя файла создаваемого ассета.</param>
        private static Sprite ImportIcon(string fileName)
        {
            string path = $"{IconsFolder}/{fileName}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return null;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 256;
            ApplyQuality(importer, 4);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>
        /// Настраивает импорт модели рук: без анимации, коллайдеров и собственных материалов.
        /// </summary>
        private static void ImportHandsModel()
        {
            var importer = AssetImporter.GetAtPath(HandsModelPath) as ModelImporter;
            if (importer == null)
            {
                return;
            }

            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.SaveAndReimport();
        }

        /// <summary>Готовит материалы боевого стола и портрета.</summary>
        /// <param name="badge">Текстура декоративного знака.</param>
        /// <param name="bossPortrait">Текстура или представление портрета босса.</param>
        private static void BuildMaterials(Texture2D badge, Texture2D bossPortrait)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");

            // Лицевая сторона и портрет не зависят от освещения салуна, чтобы карты читались и в руке, и на столе.
            Material portrait = MaterialAsset(Root + "/Materials/M_Battle_Portrait.mat", unlit);
            portrait.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f));

            Material face = MaterialAsset(Root + "/Materials/M_Battle_CardFace.mat", unlit);
            face.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MainMenu/Textures/T_Card_Face.png"));
            face.SetColor("_BaseColor", new Color(0.88f, 0.86f, 0.82f));

            Material flat = MaterialAsset(Root + "/Materials/M_Battle_Flat.mat", unlit);
            flat.SetColor("_BaseColor", Color.white);

            Material badgeMaterial = MaterialAsset(Root + "/Materials/M_Battle_Badge.mat", unlit);
            badgeMaterial.SetTexture("_BaseMap", badge);
            badgeMaterial.SetColor("_BaseColor", Color.white);
            badgeMaterial.SetFloat("_AlphaClip", 1f);
            badgeMaterial.SetFloat("_Cutoff", 0.5f);
            badgeMaterial.EnableKeyword("_ALPHATEST_ON");
            badgeMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;

            Material token = MaterialAsset(Root + "/Materials/M_Battle_Token.mat", lit);
            token.SetColor("_BaseColor", new Color(0.86f, 0.70f, 0.40f));
            token.SetFloat("_Smoothness", 0.2f);

            // Босс — плоская иллюстрация за стойкой: освещается лампами салуна, контур — альфа-срезом
            // (с MSAA — сглаженным alpha-to-coverage), поэтому корректно перекрывается стойкой и отбрасывает тень.
            Material boss = MaterialAsset(BossMaterialPath, lit);
            boss.SetTexture("_BaseMap", bossPortrait);
            boss.SetColor("_BaseColor", Color.white);
            boss.SetFloat("_Smoothness", 0.08f);
            boss.SetFloat("_Metallic", 0f);
            boss.SetFloat("_AlphaClip", 1f);
            boss.SetFloat("_Cutoff", 0.5f);
            boss.SetFloat("_AlphaToMask", 1f);
            boss.SetFloat("_Cull", 0f);
            boss.EnableKeyword("_ALPHATEST_ON");
            boss.SetOverrideTag("RenderType", "TransparentCutout");
            boss.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;

            // Значки на картах и жетонах: не зависят от освещения, как и лицевая сторона карты.
            Material icon = MaterialAsset(IconMaterialPath, unlit);
            SetTransparent(icon);
            icon.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconsFolder}/Icon_Fallback.png"));
            icon.SetColor("_BaseColor", Color.white);

            // Орнамент места карты: тиснение по коврику, освещается салуном; подсветка линии — слабой эмиссией.
            Material ornament = MaterialAsset(LaneOrnamentMaterialPath, lit);
            SetTransparent(ornament);
            ornament.SetTexture("_BaseMap", ImportOrnament());
            ornament.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.82f));
            ornament.SetFloat("_Metallic", 0.55f);
            ornament.SetFloat("_Smoothness", 0.42f);
            ornament.SetColor("_EmissionColor", Color.black);
            ornament.EnableKeyword("_EMISSION");
            ornament.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

            Material skin = MaterialAsset(HandSkinMaterialPath, lit);
            skin.SetColor("_BaseColor", new Color(0.88f, 0.66f, 0.52f));
            skin.SetFloat("_Smoothness", 0.32f);
            Material cuff = MaterialAsset(HandCuffMaterialPath, lit);
            cuff.SetColor("_BaseColor", new Color(0.78f, 0.72f, 0.60f));
            cuff.SetFloat("_Smoothness", 0.12f);

            foreach (Material material in new[] { portrait, face, flat, badgeMaterial, token, boss, icon, ornament, skin, cuff })
            {
                EditorUtility.SetDirty(material);
            }
        }

        /// <summary>
        /// Прозрачный материал URP (альфа-смешивание) без записи глубины.
        /// </summary>
        /// <param name="material">Материал создаваемого или настраиваемого объекта.</param>
        private static void SetTransparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_AlphaClip", 0f);

            // Блики и отражения тоже умножаются на альфу, иначе прозрачные области металлического узора
            // светились бы отражением неба.
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.DisableKeyword("_ALPHAMODULATE_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        /// <summary>Загружает орнамент линий и настраивает импорт текстуры.</summary>
        private static Texture2D ImportOrnament()
        {
            var importer = AssetImporter.GetAtPath(LaneOrnamentPath) as TextureImporter;
            if (importer == null)
            {
                return null;
            }

            // Тонкие линии видны под острым углом — сильная анизотропия, без сжатия до 512.
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            ApplyQuality(importer, 16);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(LaneOrnamentPath);
        }

        /// <summary>Загружает или создаёт материал по указанному пути.</summary>
        /// <param name="path">Путь к объекту или файлу.</param>
        /// <param name="shader">Шейдер создаваемого материала.</param>
        private static Material MaterialAsset(string path, Shader shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            return material;
        }

        /// <summary>
        /// Префаб карты: корпус карты меню, лицевая сторона, портрет, плашки и надписи TextMeshPro (SDF — чёткие
        /// при любом масштабе и угле), небольшой значок способности с собственным коллайдером для правого клика.
        /// Длинного текста способности на карте нет: описание открывается по значку.
        /// </summary>
        private static void BuildCardPrefab()
        {
            var portraitMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Battle_Portrait.mat");
            var flatMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Battle_Flat.mat");
            var badgeMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Battle_Badge.mat");
            var faceMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Battle_CardFace.mat");
            var iconMaterial = AssetDatabase.LoadAssetAtPath<Material>(IconMaterialPath);
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;

            var root = new GameObject("BattleCard");
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(0.075f, 0.105f, 0.004f);

            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(CardBodyMeshPath);
            var body = model.AddComponent<MeshRenderer>();
            body.sharedMaterials = new[]
            {
                AssetDatabase.LoadAssetAtPath<Material>(CardBackMaterialPath),
                AssetDatabase.LoadAssetAtPath<Material>(CardFaceMaterialPath)
            };

            Quad(root.transform, "Face", new Vector3(0f, 0f, -0.0011f), new Vector2(0.075f, 0.105f), faceMaterial);
            Renderer highlight = Quad(root.transform, "Highlight", new Vector3(0f, 0f, 0.0016f), new Vector2(0.083f, 0.113f), flatMaterial);
            highlight.enabled = false;
            Renderer band = Quad(root.transform, "NameBand", new Vector3(0f, 0.0425f, -0.0013f), new Vector2(0.068f, 0.0135f), flatMaterial);
            Renderer portrait = Quad(root.transform, "Portrait", new Vector3(0f, 0.0115f, -0.0013f), new Vector2(0.064f, 0.0475f), portraitMaterial);
            Renderer costBadge = Quad(root.transform, "CostBadge", new Vector3(-0.0305f, 0.046f, -0.0016f), new Vector2(0.018f, 0.018f), badgeMaterial);
            Renderer attackBadge = Quad(root.transform, "AttackBadge", new Vector3(-0.0295f, -0.0445f, -0.0016f), new Vector2(0.019f, 0.019f), badgeMaterial);
            Renderer healthBadge = Quad(root.transform, "HealthBadge", new Vector3(0.0295f, -0.0445f, -0.0016f), new Vector2(0.019f, 0.019f), badgeMaterial);

            // Значок способности: плоский квад; коллайдер тонкий (масштаб по Z) и выступает перед лицевой стороной.
            Renderer abilityRenderer = Quad(root.transform, "AbilityIcon", new Vector3(0f, -0.0245f, -0.0017f), new Vector2(0.021f, 0.021f), iconMaterial);
            abilityRenderer.transform.localScale = new Vector3(0.021f, 0.021f, 0.002f);
            var abilityCollider = abilityRenderer.gameObject.AddComponent<BoxCollider>();
            abilityCollider.size = new Vector3(1.1f, 1.1f, 1f);
            var abilityIcon = abilityRenderer.gameObject.AddComponent<BattleAbilityIcon>();

            TextMeshPro nameText = Text(root.transform, "Name", font, new Vector3(0.0045f, 0.0425f, -0.0019f), new Vector2(0.050f, 0.0128f), 0.072f, 0.034f, FontStyles.Bold, true);
            TextMeshPro costText = Text(root.transform, "Cost", font, new Vector3(-0.0305f, 0.046f, -0.0021f), new Vector2(0.018f, 0.016f), 0.112f, 0f, FontStyles.Bold, false);
            TextMeshPro attackText = Text(root.transform, "Attack", font, new Vector3(-0.0295f, -0.0445f, -0.0021f), new Vector2(0.019f, 0.016f), 0.118f, 0f, FontStyles.Bold, false);
            TextMeshPro healthText = Text(root.transform, "Health", font, new Vector3(0.0295f, -0.0445f, -0.0021f), new Vector2(0.019f, 0.016f), 0.118f, 0f, FontStyles.Bold, false);
            TextMeshPro statusText = Text(root.transform, "Status", font, new Vector3(0f, -0.0445f, -0.0019f), new Vector2(0.038f, 0.010f), 0.05f, 0.03f, FontStyles.Bold, true);

            var view = root.AddComponent<BattleCardView>();
            abilityIcon.Configure(view, abilityRenderer, abilityCollider);
            var serialized = new SerializedObject(view);
            serialized.FindProperty("bodyRenderer").objectReferenceValue = body;
            serialized.FindProperty("portraitRenderer").objectReferenceValue = portrait;
            serialized.FindProperty("bandRenderer").objectReferenceValue = band;
            serialized.FindProperty("highlightRenderer").objectReferenceValue = highlight;
            serialized.FindProperty("costBadge").objectReferenceValue = costBadge;
            serialized.FindProperty("attackBadge").objectReferenceValue = attackBadge;
            serialized.FindProperty("healthBadge").objectReferenceValue = healthBadge;
            serialized.FindProperty("abilityIcon").objectReferenceValue = abilityIcon;
            serialized.FindProperty("nameText").objectReferenceValue = nameText;
            serialized.FindProperty("costText").objectReferenceValue = costText;
            serialized.FindProperty("attackText").objectReferenceValue = attackText;
            serialized.FindProperty("healthText").objectReferenceValue = healthText;
            serialized.FindProperty("statusText").objectReferenceValue = statusText;
            serialized.FindProperty("hitCollider").objectReferenceValue = collider;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, CardPrefabPath);
            Object.DestroyImmediate(root);
        }

        /// <summary>Создаёт плоскость для оформления сцены.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="material">Материал создаваемого или настраиваемого объекта.</param>
        private static Renderer Quad(Transform parent, string objectName, Vector3 position, Vector2 size, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = objectName;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = position;
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        /// <summary>
        /// Надпись карты TextMeshPro. Размер шрифта — в единицах карты (1 = 0.1 локальной единицы на em);
        /// autoSize уменьшает длинный текст в пределах рамки, а не обрезает его.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="font">Шрифт надписи.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="fontSize">Размер шрифта надписи.</param>
        /// <param name="minSize">Минимальный размер.</param>
        /// <param name="style">Параметры визуального оформления.</param>
        /// <param name="autoSize">Включает автоматический подбор размера текста.</param>
        private static TextMeshPro Text(Transform parent, string objectName, TMP_FontAsset font, Vector3 position, Vector2 size,
                                        float fontSize, float minSize, FontStyles style, bool autoSize)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshPro>();
            if (font != null)
            {
                text.font = font;
            }

            text.rectTransform.localPosition = position;
            text.rectTransform.sizeDelta = size;
            text.fontSize = fontSize;
            text.enableAutoSizing = autoSize;
            if (autoSize)
            {
                text.fontSizeMax = fontSize;
                text.fontSizeMin = minSize;
            }

            text.fontStyle = style;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = autoSize ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.lineSpacing = -18f;
            text.text = objectName;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return text;
        }

        /// <summary>Создаёт отсутствующие папки для генерируемого контента.</summary>
        private static void EnsureFolders()
        {
            foreach (string folder in new[]
                     {
                         Root, Root + "/Data", Root + "/Data/Cards", Root + "/Data/Decks", Root + "/Data/Consumables", Root + "/Data/Items",
                         Root + "/Data/Bosses", Root + "/Art", Root + "/Art/Portraits", Root + "/Art/Icons", Root + "/Materials", Root + "/Prefabs",
                         Root + "/Models"
                     })
            {
                Directory.CreateDirectory(folder);
            }

            AssetDatabase.Refresh();
        }
    }
}
