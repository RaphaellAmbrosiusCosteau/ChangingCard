namespace ChangingCard.Battle
{
    /// <summary>
    /// Клавиша задания QTE. Имена совпадают с клавишами системы ввода, поэтому интерфейс сопоставляет их по имени,
    /// а правила боя не зависят от системы ввода. Значения хранятся в ассетах — не переставлять.
    /// </summary>
    public enum QteKey
    {
        Space = 0,
        A = 1,
        B = 2,
        C = 3,
        D = 4,
        E = 5,
        F = 6,
        G = 7,
        H = 8,
        I = 9,
        J = 10,
        K = 11,
        L = 12,
        M = 13,
        N = 14,
        O = 15,
        P = 16,
        Q = 17,
        R = 18,
        S = 19,
        T = 20,
        U = 21,
        V = 22,
        W = 23,
        X = 24,
        Y = 25,
        Z = 26
    }

    /// <summary>
    /// Подписи клавиш QTE для подсказок.
    /// </summary>
    public static class QteKeyText
    {
        /// <summary>
        /// Короткая подпись клавиши: «Пробел» или буква.
        /// </summary>
        /// <param name="key">Клавиша или ключ идентификации записи.</param>
        public static string Label(QteKey key)
        {
            return key == QteKey.Space ? "Пробел" : key.ToString();
        }
    }
}
