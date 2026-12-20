namespace ChangingCard.Battle
{
    /// <summary>
    /// Фракция карты: только оформление (цвет рамки, подпись, стиль портрета). Наборы карт, коллекция и колоды игрока
    /// опираются на <see cref="CardDefinition.Id"/>, а не на фракцию: карты разных фракций свободно смешиваются в колоде.
    /// Новая фракция — новое значение здесь, её карты и, если она выдаётся за босса, набор <see cref="CardSetDefinition"/>.
    /// Значения хранятся в ассетах — не переставлять и не удалять.
    /// </summary>
    public enum Faction
    {
        /// <summary>Устаревшая: карты айтишников выведены из игры (их Id переносятся, см. <see cref="CardCatalog.RetiredCards"/>).</summary>
        ItSpecialists = 0,

        /// <summary>Устаревшая: карты богатырей выведены из игры.</summary>
        Bogatyrs = 1,

        /// <summary>Устаревшая: карты татар выведены из игры.</summary>
        Tatars = 2,

        /// <summary>Завсегдатаи салуна (колода босса и его награда).</summary>
        Saloon = 3,

        /// <summary>Лесные существа: нечисть тёмного леса и болот — яд и урон со временем, ослабление, ловушки,
        /// перемещение, лечение и возврат из сброса; телом в среднем слабее воинов.</summary>
        ForestCreatures = 4,

        /// <summary>Воины: бойцы, наёмники и разбойники — честные характеристики, строй (защита и усиление соседей),
        /// броня, контратака и бонусы удара по условию.</summary>
        Warriors = 5
    }

    /// <summary>
    /// Сторона боя.
    /// </summary>
    public enum BattleSide
    {
        /// <summary>Игрок (нижняя сторона стола).</summary>
        Player = 0,

        /// <summary>Босс (дальняя сторона стола).</summary>
        Boss = 1
    }

    /// <summary>
    /// Фаза текущего раунда.
    /// </summary>
    public enum BattlePhase
    {
        /// <summary>Бой ещё не начат.</summary>
        NotStarted = 0,

        /// <summary>Ход игрока: взятие карт, розыгрыш, предметы.</summary>
        PlayerTurn = 1,

        /// <summary>Ход босса.</summary>
        BossTurn = 2,

        /// <summary>Одновременные атаки.</summary>
        Combat = 3,

        /// <summary>Бой завершён победой или поражением.</summary>
        Finished = 4,

        /// <summary>Особая атака босса в начале раунда: ход игрока ждёт итога QTE (<see cref="BattleEngine.ActiveQte"/>),
        /// действия недоступны.</summary>
        BossSpecial = 5
    }

    /// <summary>
    /// Итог боя.
    /// </summary>
    public enum BattleOutcome
    {
        /// <summary>Бой продолжается.</summary>
        None = 0,

        /// <summary>Здоровье босса упало до нуля.</summary>
        Victory = 1,

        /// <summary>Здоровье игрока упало до нуля.</summary>
        Defeat = 2
    }

    /// <summary>
    /// Какую цель требует действие (предмет, способность).
    /// </summary>
    public enum TargetKind
    {
        /// <summary>Цель не нужна.</summary>
        None = 0,

        /// <summary>Своя карта на поле.</summary>
        OwnCard = 1,

        /// <summary>Карта противника на поле.</summary>
        EnemyCard = 2
    }

    /// <summary>
    /// Зона стороны, в которой лежит карта боя. Карта всегда находится ровно в одной зоне своего владельца.
    /// </summary>
    public enum CardZone
    {
        /// <summary>Карты нет ни в одной зоне стороны.</summary>
        None = 0,

        /// <summary>Колода добора.</summary>
        Deck = 1,

        /// <summary>Рука.</summary>
        Hand = 2,

        /// <summary>Линия на поле.</summary>
        Board = 3,

        /// <summary>Сброс.</summary>
        Discard = 4
    }

    /// <summary>
    /// Вспомогательные операции над сторонами боя.
    /// </summary>
    public static class BattleSideExtensions
    {
        /// <summary>
        /// Возвращает противоположную сторону.
        /// </summary>
        /// <param name="side">Исходная сторона.</param>
        /// <returns>Сторона соперника.</returns>
        public static BattleSide Opponent(this BattleSide side)
        {
            return side == BattleSide.Player ? BattleSide.Boss : BattleSide.Player;
        }
    }
}
