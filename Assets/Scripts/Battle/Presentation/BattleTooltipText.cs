namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Тексты всплывающих описаний: название и короткое объяснение эффекта способности, расходника
    /// или активного предмета. Берёт описания из игровых данных, ничего не меняет.
    /// </summary>
    public static class BattleTooltipText
    {
        private const string Muted = "#B8A47FFF";

        /// <summary>
        /// Описание способности карты.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="title">Заголовок элемента.</param>
        /// <param name="body">Основной текст окна или подсказки.</param>
        public static void Ability(CardDefinition card, out string title, out string body)
        {
            string shortText = card.ShortAbilityText;
            string fullText = card.AbilityText;
            bool distinct = !string.IsNullOrEmpty(shortText) && shortText != fullText;
            title = distinct ? shortText : card.DisplayName;
            body = $"{fullText}\n<color={Muted}><i>{card.DisplayName}</i></color>";
        }

        /// <summary>
        /// Описание способностей карты в бою: тексты способностей и их состояние у этой карты — как применить
        /// активируемую, перезарядка, исчерпанные заряды, копия без копирования, уклонение.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="title">Заголовок элемента.</param>
        /// <param name="body">Основной текст окна или подсказки.</param>
        public static void Ability(BattleEngine engine, CardInstance card, out string title, out string body)
        {
            Ability(card.Definition, out title, out body);
            var notes = new System.Collections.Generic.List<string>();
            foreach (AbilityState ability in card.Abilities)
            {
                string note = AbilityNote(engine, card, ability);
                if (!string.IsNullOrEmpty(note))
                {
                    notes.Add(note);
                }
            }

            if (card.EvadeCharges > 0)
            {
                notes.Add(card.EvadeCharges > 1 ? $"Уклонится от следующих {card.EvadeCharges} атак" : "Уклонится от следующей атаки");
            }

            if (card.IsCopy)
            {
                notes.Add("Это копия карты");
            }

            if (notes.Count > 0)
            {
                body += $"\n<color={Muted}>{string.Join("\n", notes)}</color>";
            }
        }

        /// <summary>
        /// Описание ловушки на линии.
        /// </summary>
        /// <param name="trap">Состояние ловушки линии.</param>
        /// <param name="title">Заголовок элемента.</param>
        /// <param name="body">Основной текст окна или подсказки.</param>
        public static void Trap(LaneTrap trap, out string title, out string body)
        {
            bool own = trap.Owner == BattleSide.Player;
            title = own ? "Ваша ловушка" : "Ловушка противника";
            string charges = trap.ChargesLeft > 1 ? $"ещё {trap.ChargesLeft} раза" : "один раз";
            body = $"Карте, выложенной на эту линию: {AbilitySpecText.TrapEffectText(trap.Effect, trap.Amount)}. Сработает {charges}.\n<color={Muted}><i>{trap.SourceName}</i></color>";
        }

        /// <summary>
        /// Состояние одной способности у карты (пусто — сказать нечего).
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="ability">Способность карты.</param>
        private static string AbilityNote(BattleEngine engine, CardInstance card, AbilityState ability)
        {
            CardAbilitySpec spec = ability.Spec;
            ActionResult status = engine.GetAbilityStatus(card, ability.Index);
            string name = AbilitySpecText.Short(spec);
            if (spec.Trigger == AbilityTrigger.Activated)
            {
                if (card.Owner != BattleSide.Player)
                {
                    return string.Empty;
                }

                if (!card.IsOnBoard)
                {
                    return $"{name}: применяется нажатием на карту на столе";
                }

                ActionResult now = engine.CanActivateAbility(card, ability.Index);
                return now.Success ? $"{name}: нажмите на карту, чтобы применить" : $"{name}: сейчас недоступно — {Lower(now.Reason)}";
            }

            if (!status.Success)
            {
                return $"{name}: {Lower(status.Reason)}";
            }

            return ability.ChargesLeft > 0 ? $"{name}: осталось {ability.ChargesLeft}" : string.Empty;
        }

        /// <summary>Преобразует текст подсказки к нижнему регистру.</summary>
        /// <param name="text">Текст отображаемой надписи.</param>
        private static string Lower(string text)
        {
            return string.IsNullOrEmpty(text) ? text : char.ToLowerInvariant(text[0]) + text.Substring(1);
        }

        /// <summary>
        /// Описание расходника раунда.
        /// </summary>
        /// <param name="item">Определение предмета.</param>
        /// <param name="usedThisRound">Признак использования в текущем раунде.</param>
        /// <param name="title">Заголовок элемента.</param>
        /// <param name="body">Основной текст окна или подсказки.</param>
        public static void Consumable(ConsumableDefinition item, bool usedThisRound, out string title, out string body)
        {
            title = item.DisplayName;
            string note = usedThisRound ? "Припас раунда уже использован" : "Припас раунда: можно взять один из двух";
            body = $"{item.Description}\n<color={Muted}><i>{note}</i></color>";
        }

        /// <summary>
        /// Описание активного предмета.
        /// </summary>
        /// <param name="item">Определение предмета.</param>
        /// <param name="cooldown">Число раундов до повторного применения.</param>
        /// <param name="title">Заголовок элемента.</param>
        /// <param name="body">Основной текст окна или подсказки.</param>
        public static void ActiveItem(ActiveItemDefinition item, int cooldown, out string title, out string body)
        {
            title = item.DisplayName;
            string note = cooldown > 0 ? $"Перезарядка: ещё {cooldown} р." : "Готов к применению";
            body = $"{item.Description}\n<color={Muted}><i>{note}</i></color>";
        }
    }
}
