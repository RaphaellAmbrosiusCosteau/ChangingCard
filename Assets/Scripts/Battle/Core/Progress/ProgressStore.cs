using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Сохраняемый прогресс игрока между боями.
    /// </summary>
    [Serializable]
    public sealed class BattleProgressData
    {
        /// <summary>Версия формата, которую пишет эта сборка.</summary>
        public const int CurrentVersion = 1;

        /// <summary>
        /// Версия формата. 0 — файл до появления коллекции (в нём нет этого поля), 1 — с коллекцией и личной колодой.
        /// </summary>
        public int saveVersion;

        /// <summary>Идентификаторы открытых активных предметов.</summary>
        public List<string> unlockedItemIds = new List<string>();

        /// <summary>Идентификаторы побеждённых боссов.</summary>
        public List<string> defeatedBossIds = new List<string>();

        /// <summary>Выбранный активный предмет (пусто — стартовый).</summary>
        public string equippedItemId = string.Empty;

        /// <summary>Число побед.</summary>
        public int wins;

        /// <summary>Число поражений.</summary>
        public int losses;

        /// <summary>Идентификаторы открытых карт (коллекция игрока).</summary>
        public List<string> unlockedCardIds = new List<string>();

        /// <summary>Личная колода: идентификаторы карт с числом копий.</summary>
        public List<DeckCardEntry> deckCards = new List<DeckCardEntry>();

        /// <summary>
        /// Выбранный противник (пусто — босс по умолчанию). Необязательное поле версии 1: в файлах без него
        /// остаётся пустым, поэтому номер версии не меняется.
        /// </summary>
        public string selectedBossId = string.Empty;

        /// <summary>
        /// Идентификаторы открытых тематических наборов карт. Необязательное поле версии 1 (как и следующее):
        /// в старых файлах его нет, наборы побеждённых боссов восстанавливает <see cref="BossRewards.RestoreEarned"/>.
        /// </summary>
        public List<string> unlockedCardSetIds = new List<string>();

        /// <summary>Идентификаторы уже выданных наград боссов: каждая награда выдаётся один раз.</summary>
        public List<string> claimedRewardIds = new List<string>();
    }

    /// <summary>
    /// Итог загрузки прогресса.
    /// </summary>
    public enum ProgressLoadStatus
    {
        /// <summary>Загрузка не выполнялась.</summary>
        NotLoaded = 0,

        /// <summary>Файла нет — начат новый прогресс (на диск ещё не записан).</summary>
        Created = 1,

        /// <summary>Файл прочитан без изменений формата.</summary>
        Loaded = 2,

        /// <summary>Файл старого формата перенесён в текущий в памяти; на диск он попадёт при следующем сохранении (после резервной копии).</summary>
        Migrated = 3,

        /// <summary>Файл не удалось прочитать: снята резервная копия, начат новый прогресс, см. <see cref="ProgressStore.LoadError"/>.</summary>
        Unreadable = 4,

        /// <summary>Файл записан более новой версией игры: он не изменяется, запись прогресса отключена.</summary>
        NewerVersion = 5
    }

    /// <summary>
    /// Хранит прогресс в JSON-файле. Открытия только добавляются: поражение их не удаляет.
    /// При загрузке со стартовым содержимым (<see cref="ProgressDefaults"/>) Id выведенных из игры карт заменяются
    /// по таблице реестра (<see cref="CardCatalog.RetiredCards"/>) в коллекции и колоде без повторов, а все карты стартовой
    /// коллекции добавляются в коллекцию (новые стартовые карты доступны и старым сохранениям). Формат файла при этом
    /// не меняется; если Id заменены, перед первой перезаписью снимается копия исходного файла.
    /// Запись выполняется через временный файл, чтобы сбой не оставил повреждённое сохранение.
    /// Старый формат переносится в текущий без потери полей; исходный файл перед первой перезаписью копируется рядом.
    /// Нечитаемый файл не заменяется молча: сначала снимается его копия и сообщается ошибка.
    /// Выбор предмета и босса здесь только запоминается; что можно выбрать, проверяют <see cref="ActiveItemLoadout"/> и <see cref="BossRoster"/>.
    /// Награды боссов здесь только хранятся (наборы, карты, предметы, выданные награды); что и когда выдавать, решает <see cref="BossRewards"/>.
    /// Неизвестные идентификаторы в файле не удаляются (их может знать более новая версия игры) и просто не используются.
    /// </summary>
    public sealed class ProgressStore
    {
        /// <summary>Имя файла сохранения в каталоге постоянных данных приложения.</summary>
        public const string DefaultFileName = "battle_progress.json";

        private readonly string filePath;
        private bool saveBlocked;
        private string backupBeforeSaveTag;

        /// <summary>
        /// Создаёт хранилище для указанного файла.
        /// </summary>
        /// <param name="filePath">Полный путь к файлу сохранения.</param>
        public ProgressStore(string filePath)
        {
            this.filePath = filePath;
            Data = new BattleProgressData();
        }

        /// <summary>
        /// Хранилище в стандартном месте (<see cref="Application.persistentDataPath"/>).
        /// </summary>
        public static ProgressStore CreateDefault()
        {
            return new ProgressStore(Path.Combine(Application.persistentDataPath, DefaultFileName));
        }

        /// <summary>Текущие данные прогресса.</summary>
        public BattleProgressData Data { get; private set; }

        /// <summary>Путь к файлу сохранения.</summary>
        public string FilePath => filePath;

        /// <summary>Итог последней загрузки.</summary>
        public ProgressLoadStatus LoadStatus { get; private set; }

        /// <summary>Описание ошибки загрузки (null — ошибки не было).</summary>
        public string LoadError { get; private set; }

        /// <summary>Путь к последней снятой резервной копии (null — копия не снималась).</summary>
        public string BackupPath { get; private set; }

        /// <summary>Разрешена ли запись на диск (запрещена, если файл нельзя заменить без потери данных).</summary>
        public bool CanSave => !saveBlocked;

        /// <summary>
        /// Загружает прогресс без стартового содержимого: старый формат остаётся старым (версия 0), новый прогресс — без коллекции.
        /// </summary>
        public ProgressLoadStatus Load()
        {
            return Load(null);
        }

        /// <summary>
        /// Загружает прогресс. Новый прогресс и прогресс старого формата получают стартовую коллекцию и колоду
        /// из <paramref name="defaults"/>; уже сохранённые победы, поражения, боссы и предметы не меняются.
        /// Сам файл при загрузке не перезаписывается.
        /// </summary>
        /// <param name="defaults">Стартовое содержимое; null или неполное — коллекция не заполняется.</param>
        /// <returns>Итог загрузки (также в <see cref="LoadStatus"/>).</returns>
        public ProgressLoadStatus Load(ProgressDefaults defaults)
        {
            if (defaults != null && !defaults.IsUsable)
            {
                Debug.LogWarning($"{nameof(ProgressStore)}: стартовая коллекция или колода не настроены — коллекция в прогресс не добавляется.");
                defaults = null;
            }

            Data = new BattleProgressData();
            LoadError = null;
            BackupPath = null;
            saveBlocked = false;
            backupBeforeSaveTag = null;

            if (!File.Exists(filePath))
            {
                FillNew(defaults);
                return LoadStatus = ProgressLoadStatus.Created;
            }

            BattleProgressData loaded;
            try
            {
                string json = File.ReadAllText(filePath);
                loaded = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<BattleProgressData>(json);
            }
            catch (Exception exception)
            {
                return Fail(ProgressLoadStatus.Unreadable, exception.Message, defaults);
            }

            if (loaded == null)
            {
                return Fail(ProgressLoadStatus.Unreadable, "файл пуст или не содержит данных", defaults);
            }

            if (loaded.saveVersion > BattleProgressData.CurrentVersion)
            {
                return Fail(ProgressLoadStatus.NewerVersion,
                            $"версия формата {loaded.saveVersion} новее поддерживаемой ({BattleProgressData.CurrentVersion})", defaults);
            }

            Data = loaded;
            Normalize(Data);
            if (defaults == null)
            {
                return LoadStatus = ProgressLoadStatus.Loaded;
            }

            bool migrated = false;
            if (Data.saveVersion < BattleProgressData.CurrentVersion)
            {
                backupBeforeSaveTag = $"v{Data.saveVersion}";
                Migrate(Data, defaults);
                migrated = true;
            }

            if (ReplaceRetiredCards(Data, defaults.RetiredCards))
            {
                backupBeforeSaveTag ??= "retired-cards";
                migrated = true;
            }

            GrantStarterCards(Data, defaults);
            return LoadStatus = migrated ? ProgressLoadStatus.Migrated : ProgressLoadStatus.Loaded;
        }

        /// <summary>
        /// Записывает прогресс на диск. Перед первой перезаписью файла старого формата снимает его копию.
        /// </summary>
        /// <returns>True, если запись удалась.</returns>
        public bool Save()
        {
            if (saveBlocked)
            {
                Debug.LogError($"{nameof(ProgressStore)}: прогресс не записан — файл '{filePath}' нельзя заменить без потери данных. {LoadError}");
                return false;
            }

            try
            {
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                if (backupBeforeSaveTag != null && File.Exists(filePath))
                {
                    BackupPath = CreateBackup(backupBeforeSaveTag);
                }

                WriteSnapshot();
                backupBeforeSaveTag = null;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"{nameof(ProgressStore)}: could not save '{filePath}'. {exception.Message}");
                return false;
            }
        }

        /// <summary>Пишет JSON рядом с файлом назначения и заменяет предыдущую запись атомарно.</summary>
        private void WriteSnapshot()
        {
            string temporary = $"{filePath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(Data, true));
                if (File.Exists(filePath))
                {
                    File.Replace(temporary, filePath, null);
                }
                else
                {
                    File.Move(temporary, filePath);
                }
            }
            finally
            {
                TryRemoveTemporaryFile(temporary);
            }
        }

        /// <summary>Удаляет временный файл после записи или отказа записи.</summary>
        /// <param name="path">Путь к временному JSON этого вызова.</param>
        private static void TryRemoveTemporaryFile(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"{nameof(ProgressStore)}: could not remove temporary file '{path}'. {exception.Message}");
            }
        }

        /// <summary>
        /// Открыт ли предмет.
        /// </summary>
        /// <param name="itemId">Идентификатор предмета.</param>
        public bool IsUnlocked(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && Data.unlockedItemIds.Contains(itemId);
        }

        /// <summary>
        /// Коллекция игрока по сохранённым идентификаторам карт.
        /// </summary>
        public CardCollection CreateCollection()
        {
            return new CardCollection(Data.unlockedCardIds);
        }

        /// <summary>
        /// Личная колода игрока по сохранённым идентификаторам карт.
        /// </summary>
        public DeckList CreateDeck()
        {
            return new DeckList(Data.deckCards);
        }

        /// <summary>
        /// Запоминает личную колоду и сразу сохраняет прогресс. Состав не проверяется — это задача <see cref="DeckValidator"/>.
        /// </summary>
        /// <returns>True, если запись удалась.</returns>
        /// <param name="deck">Колода или её состав.</param>
        public bool SetDeck(DeckList deck)
        {
            List<DeckCardEntry> previous = Data.deckCards;
            Data.deckCards = deck.ToEntries();
            if (Save())
            {
                return true;
            }

            Data.deckCards = previous;
            return false;
        }

        /// <summary>
        /// Записывает победу: число побед и побеждённого босса. Сразу сохраняет прогресс.
        /// Награду не выдаёт — её до этого открывает <see cref="BossRewards.RecordVictory"/>, чтобы всё попало в одну запись.
        /// </summary>
        /// <param name="bossId">Идентификатор побеждённого босса (пусто — только число побед).</param>
        /// <returns>True, если босс побеждён впервые.</returns>
        public bool RecordVictory(string bossId)
        {
            Data.wins++;
            bool first = AddUnique(Data.defeatedBossIds, bossId);
            Save();
            return first;
        }

        /// <summary>
        /// Открывает активный предмет (без записи на диск). Выбранный предмет не меняется.
        /// </summary>
        /// <returns>True, если предмет открыт впервые.</returns>
        /// <param name="itemId">Стабильный идентификатор предмета.</param>
        public bool UnlockItem(string itemId)
        {
            return AddUnique(Data.unlockedItemIds, itemId);
        }

        /// <summary>
        /// Добавляет карту в коллекцию (без записи на диск).
        /// </summary>
        /// <returns>True, если карта открыта впервые.</returns>
        /// <param name="cardId">Стабильный идентификатор карты.</param>
        public bool UnlockCard(string cardId)
        {
            return AddUnique(Data.unlockedCardIds, cardId);
        }

        /// <summary>
        /// Отмечает тематический набор открытым (без записи на диск). Карты набора добавляются отдельно (<see cref="UnlockCard"/>).
        /// </summary>
        /// <returns>True, если набор открыт впервые.</returns>
        /// <param name="setId">Стабильный идентификатор тематического набора.</param>
        public bool UnlockCardSet(string setId)
        {
            return AddUnique(Data.unlockedCardSetIds, setId);
        }

        /// <summary>
        /// Открыт ли тематический набор.
        /// </summary>
        /// <param name="setId">Стабильный идентификатор тематического набора.</param>
        public bool IsCardSetUnlocked(string setId)
        {
            return !string.IsNullOrEmpty(setId) && Data.unlockedCardSetIds.Contains(setId);
        }

        /// <summary>
        /// Отмечает награду выданной (без записи на диск).
        /// </summary>
        /// <returns>True, если награда отмечена впервые.</returns>
        /// <param name="rewardId">Стабильный идентификатор награды.</param>
        public bool ClaimReward(string rewardId)
        {
            return AddUnique(Data.claimedRewardIds, rewardId);
        }

        /// <summary>
        /// Выдана ли награда.
        /// </summary>
        /// <param name="rewardId">Стабильный идентификатор награды.</param>
        public bool IsRewardClaimed(string rewardId)
        {
            return !string.IsNullOrEmpty(rewardId) && Data.claimedRewardIds.Contains(rewardId);
        }

        /// <summary>
        /// Записывает поражение. Открытый контент не изменяется. Сразу сохраняет прогресс.
        /// </summary>
        public void RecordDefeat()
        {
            Data.losses++;
            Save();
        }

        /// <summary>
        /// Побеждён ли босс хотя бы раз.
        /// </summary>
        /// <param name="bossId">Стабильный идентификатор противника.</param>
        public bool IsBossDefeated(string bossId)
        {
            return !string.IsNullOrEmpty(bossId) && Data.defeatedBossIds.Contains(bossId);
        }

        /// <summary>
        /// Запоминает активный предмет для следующих боёв (пустой Id — стартовый предмет) и сразу сохраняет прогресс.
        /// </summary>
        /// <returns>True, если запись удалась.</returns>
        /// <param name="itemId">Стабильный идентификатор предмета.</param>
        public bool Equip(string itemId)
        {
            string previous = Data.equippedItemId;
            Data.equippedItemId = itemId ?? string.Empty;
            if (Save())
            {
                return true;
            }

            Data.equippedItemId = previous;
            return false;
        }

        /// <summary>
        /// Запоминает выбранного противника (пустой Id — босс по умолчанию) и сразу сохраняет прогресс.
        /// </summary>
        /// <returns>True, если запись удалась.</returns>
        /// <param name="bossId">Стабильный идентификатор противника.</param>
        public bool SelectBoss(string bossId)
        {
            string previous = Data.selectedBossId;
            Data.selectedBossId = bossId ?? string.Empty;
            if (Save())
            {
                return true;
            }

            Data.selectedBossId = previous;
            return false;
        }

        /// <summary>
        /// Сбрасывает прогресс к стартовому: победы, поражения, побеждённые боссы, выданные награды, открытые наборы, предметы и карты,
        /// выбор предмета и противника. Коллекция и личная колода становятся стартовыми из <paramref name="defaults"/>.
        /// Пишет в тот же файл; перед перезаписью снимает его копию рядом (battle_progress.reset-….json).
        /// Не выполняется, если запись запрещена (<see cref="CanSave"/>) или стартовое содержимое неполное.
        /// </summary>
        /// <param name="defaults">Стартовая коллекция и колода.</param>
        /// <param name="error">Причина отказа (null — сброс выполнен).</param>
        /// <returns>True, если новый прогресс записан.</returns>
        public bool ResetProgress(ProgressDefaults defaults, out string error)
        {
            error = null;
            if (saveBlocked)
            {
                error = "Сохранение нельзя перезаписать без потери данных — сброс отменён.";
                return false;
            }

            if (defaults == null || !defaults.IsUsable)
            {
                error = "Стартовая коллекция не настроена — сброс отменён.";
                return false;
            }

            try
            {
                if (File.Exists(filePath))
                {
                    BackupPath = CreateBackup("reset");
                }
            }
            catch (Exception exception)
            {
                error = $"Не удалось снять копию сохранения — сброс отменён. {exception.Message}";
                Debug.LogError($"{nameof(ProgressStore)}: {error}");
                return false;
            }

            BattleProgressData previous = Data;
            backupBeforeSaveTag = null;
            FillNew(defaults);
            if (!Save())
            {
                Data = previous;
                error = "Не удалось записать сброшенный прогресс — подробности в журнале.";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Определяет активный предмет игрока: выбранный и открытый, иначе стартовый.
        /// </summary>
        /// <param name="config">Настройка боя.</param>
        public ActiveItemDefinition ResolveEquippedItem(BattleConfig config)
        {
            if (IsUnlocked(Data.equippedItemId))
            {
                ActiveItemDefinition equipped = config.FindActiveItem(Data.equippedItemId);
                if (equipped != null)
                {
                    return equipped;
                }
            }

            return config.DefaultActiveItem;
        }

        /// <summary>
        /// Переносит данные старого формата в текущий: добавляет коллекцию и личную колоду, если их нет.
        /// Остальные поля не меняются.
        /// </summary>
        /// <param name="data">Данные, которые обрабатывает метод.</param>
        /// <param name="defaults">Стартовые значения и содержимое нового сохранения.</param>
        internal static void Migrate(BattleProgressData data, ProgressDefaults defaults)
        {
            // 0 → 1: до коллекции игрок владел картами трёх колод фракций и играл нынешней колодой.
            if (data.saveVersion < 1)
            {
                if (data.unlockedCardIds.Count == 0)
                {
                    data.unlockedCardIds.AddRange(defaults.UnlockedCardIds);
                }

                if (data.deckCards.Count == 0)
                {
                    data.deckCards = defaults.Deck.ToEntries();
                }

                data.saveVersion = 1;
            }
        }

        /// <summary>
        /// Заменяет Id выведенных из игры карт в коллекции и колоде: на карту-замену, а без замены — убирает.
        /// Повторов не появляется: замена уже открытой карты не добавляет её второй раз, а строки колоды с одной и той же
        /// картой объединяются (лишние копии потом отрежет <see cref="PlayerDeckResolver"/>). Повторный вызов ничего не меняет.
        /// </summary>
        /// <returns>True, если что-то заменено или убрано.</returns>
        /// <param name="data">Данные, которые обрабатывает метод.</param>
        /// <param name="retired">Таблица идентификаторов выведенных из игры карт.</param>
        internal static bool ReplaceRetiredCards(BattleProgressData data, IReadOnlyList<RetiredCardId> retired)
        {
            if (retired == null || retired.Count == 0)
            {
                return false;
            }

            var map = new Dictionary<string, string>();
            foreach (RetiredCardId entry in retired)
            {
                if (entry != null && entry.OldId.Length > 0 && !map.ContainsKey(entry.OldId))
                {
                    map.Add(entry.OldId, entry.ReplacementId);
                }
            }

            bool changed = false;
            var cards = new List<string>();
            foreach (string id in data.unlockedCardIds)
            {
                string current = id;
                if (map.TryGetValue(id, out string replacement))
                {
                    current = replacement;
                    changed = true;
                }

                AddUnique(cards, current);
            }

            var deck = new List<DeckCardEntry>();
            foreach (DeckCardEntry entry in data.deckCards)
            {
                string current = entry.cardId;
                if (current != null && map.TryGetValue(current, out string replacement))
                {
                    current = replacement;
                    changed = true;
                    if (string.IsNullOrEmpty(current))
                    {
                        continue;
                    }
                }

                DeckCardEntry same = deck.Find(existing => existing.cardId == current);
                if (same != null && !string.IsNullOrEmpty(current))
                {
                    same.copies += entry.copies;
                    continue;
                }

                deck.Add(new DeckCardEntry(current, entry.copies));
            }

            if (changed)
            {
                data.unlockedCardIds = cards;
                data.deckCards = deck;
            }

            return changed;
        }

        /// <summary>
        /// Добавляет в коллекцию все карты стартовой коллекции, которых в ней ещё нет (прогресс без коллекции не трогает).
        /// </summary>
        /// <param name="data">Данные, которые обрабатывает метод.</param>
        /// <param name="defaults">Стартовые значения и содержимое нового сохранения.</param>
        private static void GrantStarterCards(BattleProgressData data, ProgressDefaults defaults)
        {
            if (data.saveVersion < 1)
            {
                return;
            }

            foreach (string id in defaults.UnlockedCardIds)
            {
                AddUnique(data.unlockedCardIds, id);
            }
        }

        /// <summary>
        /// Заполняет отсутствующие поля и убирает из списков пустые идентификаторы и повторы.
        /// Неизвестные, но непустые идентификаторы остаются как есть.
        /// </summary>
        /// <param name="data">Данные, которые обрабатывает метод.</param>
        private static void Normalize(BattleProgressData data)
        {
            data.unlockedItemIds = CleanIds(data.unlockedItemIds);
            data.defeatedBossIds = CleanIds(data.defeatedBossIds);
            data.equippedItemId ??= string.Empty;
            data.unlockedCardIds = CleanIds(data.unlockedCardIds);
            data.deckCards ??= new List<DeckCardEntry>();
            data.deckCards.RemoveAll(entry => entry == null);
            data.selectedBossId ??= string.Empty;
            data.unlockedCardSetIds = CleanIds(data.unlockedCardSetIds);
            data.claimedRewardIds = CleanIds(data.claimedRewardIds);
        }

        /// <summary>Удаляет пустые и повторяющиеся идентификаторы при чтении прогресса.</summary>
        /// <param name="ids">Идентификаторы записей.</param>
        private static List<string> CleanIds(List<string> ids)
        {
            var result = new List<string>();
            if (ids != null)
            {
                foreach (string id in ids)
                {
                    AddUnique(result, id);
                }
            }

            return result;
        }

        /// <summary>Добавляет непустой идентификатор только один раз.</summary>
        /// <param name="ids">Идентификаторы записей.</param>
        /// <param name="id">Идентификатор записи.</param>
        private static bool AddUnique(List<string> ids, string id)
        {
            if (string.IsNullOrEmpty(id) || ids.Contains(id))
            {
                return false;
            }

            ids.Add(id);
            return true;
        }

        /// <summary>
        /// Новый прогресс. Без стартового содержимого он остаётся в версии 0, чтобы коллекция добавилась при следующей загрузке.
        /// </summary>
        /// <param name="defaults">Стартовые значения и содержимое нового сохранения.</param>
        private void FillNew(ProgressDefaults defaults)
        {
            Data = new BattleProgressData();
            if (defaults != null)
            {
                Migrate(Data, defaults);
            }
        }

        /// <summary>Обрабатывает отказ чтения, пытается сохранить копию и определяет возможность дальнейшей записи.</summary>
        /// <param name="status">Текущий статус операции.</param>
        /// <param name="reason">Причина ограничения или отказа.</param>
        /// <param name="defaults">Стартовые значения и содержимое нового сохранения.</param>
        private ProgressLoadStatus Fail(ProgressLoadStatus status, string reason, ProgressDefaults defaults)
        {
            FillNew(defaults);
            try
            {
                BackupPath = CreateBackup(status == ProgressLoadStatus.NewerVersion ? "newer" : "unreadable");
            }
            catch (Exception exception)
            {
                reason += $"; копию снять не удалось: {exception.Message}";
            }

            // Без копии нечитаемый файл не заменяется; файл новой версии не заменяется никогда.
            saveBlocked = status == ProgressLoadStatus.NewerVersion || BackupPath == null;
            string backupText = BackupPath != null ? $" Копия исходного файла: '{BackupPath}'." : string.Empty;
            string saveText = saveBlocked
                ? " Запись прогресса отключена, исходный файл не изменён."
                : " Начат новый прогресс; исходный файл будет заменён только при следующем сохранении.";
            LoadError = $"Сохранение '{filePath}' не прочитано: {reason}.{backupText}{saveText}";
            Debug.LogError($"{nameof(ProgressStore)}: {LoadError}");
            return LoadStatus = status;
        }

        /// <summary>Копирует существующее сохранение рядом с исходным файлом под свободным именем.</summary>
        /// <param name="tag">Метка назначения резервной копии.</param>
        private string CreateBackup(string tag)
        {
            string directory = Path.GetDirectoryName(filePath) ?? string.Empty;
            string name = Path.GetFileNameWithoutExtension(filePath);
            string extension = Path.GetExtension(filePath);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string backup = Path.Combine(directory, $"{name}.{tag}-{stamp}{extension}");
            for (int index = 2; File.Exists(backup); index++)
            {
                backup = Path.Combine(directory, $"{name}.{tag}-{stamp}-{index}{extension}");
            }

            File.Copy(filePath, backup, false);
            return backup;
        }
    }
}
