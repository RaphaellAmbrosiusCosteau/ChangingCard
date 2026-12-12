namespace ChangingCard.Battle
{
    /// <summary>Цветовое оформление карты. Числа сохраняются в ассетах карт.</summary>
    public enum Faction
    {
        /// <summary>Устаревшее значение для сохранения совместимости с ассетами.</summary>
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

        /// <summary>Розыгрыш карт игроком.</summary>
        PlayerTurn = 1,

        /// <summary>Одновременные атаки.</summary>
        Combat = 3,

        /// <summary>Бой завершён победой или поражением.</summary>
        Finished = 4
    }

    /// <summary>
    /// Итог боя.
    /// </summary>
    public enum BattleOutcome
    {
        /// <summary>Бой продолжается.</summary>
        None = 0,

        /// <summary>Игрок выиграл бой.</summary>
        Victory = 1,

        /// <summary>Игрок проиграл бой.</summary>
        Defeat = 2
    }
}
