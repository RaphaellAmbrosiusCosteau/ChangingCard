using UnityEngine;

namespace ChangingCard.Common
{
    /// <summary>
    /// Раскладка карт руки веером относительно точки руки. Общая для руки главного меню и руки в бою,
    /// чтобы карты в обеих сценах держались одинаково.
    /// </summary>
    public static class CardFanLayout
    {
        /// <summary>
        /// Вычисляет локальную позу карты в веере.
        /// </summary>
        /// <param name="index">Индекс карты слева направо.</param>
        /// <param name="count">Количество карт в веере.</param>
        /// <param name="spacing">Расстояние между центрами соседних карт, метры.</param>
        /// <param name="angleStep">Наклон карты на каждый шаг от центра, градусы.</param>
        /// <param name="arcDrop">Опускание крайних карт по дуге, метры на квадрат шага.</param>
        /// <param name="depthStep">Сдвиг по глубине между соседними картами, метры.</param>
        /// <param name="position">Локальная позиция карты.</param>
        /// <param name="rotation">Локальный поворот карты.</param>
        public static void GetPose(int index, int count, float spacing, float angleStep, float arcDrop, float depthStep,
                                   out Vector3 position, out Quaternion rotation)
        {
            float offset = index - (count - 1) * 0.5f;
            position = new Vector3(offset * spacing, -offset * offset * arcDrop, -index * depthStep);
            rotation = Quaternion.Euler(0f, 0f, -offset * angleStep);
        }

        /// <summary>
        /// Вычисляет локальную позу карты в веере, раскрытом вокруг точки хвата ниже карт (как веер в ладони):
        /// карты поворачиваются вокруг этой точки, средняя карта стоит в начале координат.
        /// </summary>
        /// <param name="index">Индекс карты слева направо.</param>
        /// <param name="count">Количество карт в веере.</param>
        /// <param name="radius">Расстояние от точки хвата до центра карты, метры.</param>
        /// <param name="angleStep">Угол между соседними картами, градусы.</param>
        /// <param name="depthStep">Сдвиг по глубине между соседними картами, метры (правые ближе к зрителю).</param>
        /// <param name="position">Локальная позиция карты.</param>
        /// <param name="rotation">Локальный поворот карты.</param>
        public static void GetArcPose(int index, int count, float radius, float angleStep, float depthStep,
                                      out Vector3 position, out Quaternion rotation)
        {
            float offset = index - (count - 1) * 0.5f;
            float angle = -offset * angleStep;
            float radians = angle * Mathf.Deg2Rad;
            position = new Vector3(-Mathf.Sin(radians) * radius, (Mathf.Cos(radians) - 1f) * radius, -index * depthStep);
            rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
