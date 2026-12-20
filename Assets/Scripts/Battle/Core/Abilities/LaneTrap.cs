namespace ChangingCard.Battle
{
    /// <summary>
    /// Ловушка на линии одной стороны, поставленная её противником. Срабатывает, когда сторона выкладывает карту
    /// в эту линию; после последнего заряда убирается. Живёт только в состоянии текущего боя
    /// (<see cref="SideState.Traps"/>) и снимается при его завершении.
    /// </summary>
    public sealed class LaneTrap
    {
        /// <summary>Создаёт ловушку с ограниченным числом срабатываний в выбранной линии.</summary>
        /// <param name="owner">Сторона, которой принадлежит объект.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="sourceName">Отображаемое имя источника эффекта.</param>
        /// <param name="effect">Эффект и его правила.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        /// <param name="charges">Количество оставшихся или начальных срабатываний.</param>
        internal LaneTrap(BattleSide owner, int lane, string sourceName, AbilityEffectType effect, int amount, int charges)
        {
            Owner = owner;
            Lane = lane;
            SourceName = sourceName ?? string.Empty;
            Effect = effect;
            Amount = amount;
            ChargesLeft = charges;
        }

        /// <summary>Кто поставил ловушку.</summary>
        public BattleSide Owner { get; }

        /// <summary>Линия (на стороне противника владельца).</summary>
        public int Lane { get; }

        /// <summary>Имя карты, поставившей ловушку.</summary>
        public string SourceName { get; }

        /// <summary>Что ловушка делает с картой.</summary>
        public AbilityEffectType Effect { get; }

        /// <summary>Сила эффекта.</summary>
        public int Amount { get; }

        /// <summary>Осталось срабатываний.</summary>
        public int ChargesLeft { get; internal set; }

        /// <summary>Описание для подсказки.</summary>
        public string Describe()
        {
            return $"Ловушка ({SourceName}): {AbilitySpecText.TrapEffectText(Effect, Amount)}, зарядов {ChargesLeft}";
        }
    }
}
