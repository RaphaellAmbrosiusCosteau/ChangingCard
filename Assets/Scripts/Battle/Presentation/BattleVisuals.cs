using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Общие для боя цвета: надписи на картах, всплывающие числа, фракции.
    /// </summary>
    public static class BattleVisuals
    {
        /// <summary>Цвет «чернил» на бумаге карты.</summary>
        public static readonly Color Ink = new Color(0.20f, 0.12f, 0.07f, 1f);

        /// <summary>Светлый текст на тёмных плашках.</summary>
        public static readonly Color Parchment = new Color(0.95f, 0.88f, 0.70f, 1f);

        /// <summary>Значение выше базового.</summary>
        public static readonly Color Buffed = new Color(0.30f, 0.62f, 0.25f, 1f);

        /// <summary>Значение ниже базового.</summary>
        public static readonly Color Reduced = new Color(0.78f, 0.20f, 0.14f, 1f);

        /// <summary>Урон во всплывающих числах.</summary>
        public static readonly Color Damage = new Color(1f, 0.32f, 0.22f, 1f);

        /// <summary>Лечение во всплывающих числах.</summary>
        public static readonly Color Heal = new Color(0.45f, 0.95f, 0.45f, 1f);

        /// <summary>Энергия во всплывающих числах.</summary>
        public static readonly Color Energy = new Color(1f, 0.85f, 0.30f, 1f);

        /// <summary>Щит и защита.</summary>
        public static readonly Color Shield = new Color(0.50f, 0.78f, 1f, 1f);

        /// <summary>Нейтральные сообщения.</summary>
        public static readonly Color Neutral = new Color(0.92f, 0.88f, 0.80f, 1f);

        /// <summary>
        /// Основной цвет фракции (полоса имени на карте, колода, кнопки).
        /// </summary>
        /// <param name="faction">Фракция карты или колоды.</param>
        public static Color FactionColor(Faction faction)
        {
            switch (faction)
            {
                case Faction.ItSpecialists: return new Color(0.22f, 0.36f, 0.52f, 1f);
                case Faction.Bogatyrs: return new Color(0.58f, 0.18f, 0.14f, 1f);
                case Faction.Tatars: return new Color(0.16f, 0.42f, 0.36f, 1f);
                case Faction.ForestCreatures: return new Color(0.17f, 0.30f, 0.17f, 1f);
                case Faction.Warriors: return new Color(0.34f, 0.35f, 0.38f, 1f);
                default: return new Color(0.35f, 0.24f, 0.16f, 1f);
            }
        }

        /// <summary>
        /// Название фракции для интерфейса.
        /// </summary>
        /// <param name="faction">Фракция карты или колоды.</param>
        public static string FactionName(Faction faction)
        {
            switch (faction)
            {
                case Faction.ItSpecialists: return "Айтишники";
                case Faction.Bogatyrs: return "Богатыри";
                case Faction.Tatars: return "Татары";
                case Faction.ForestCreatures: return "Лесные существа";
                case Faction.Warriors: return "Воины";
                default: return "Салун";
            }
        }
    }
}
