using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Стол боя: линии, колода добора, жетоны предметов и физические карты. Сопоставляет карты боя с объектами,
    /// проигрывает события боя (появление, розыгрыш, атака, урон, гибель, эффекты, уклонение, копии и возврат
    /// карт в руку, ловушки на линиях, переход фазы босса со сменой портрета) и сверяет вид с фактическим состоянием после проигрывания.
    /// Правил не проверяет — только показывает.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleBoardView : MonoBehaviour
    {
        [Header("Prefabs")]
        [Tooltip("Префаб карты боя.")]
        [SerializeField] private BattleCardView cardPrefab;

        [Tooltip("Значки способностей и предметов.")]
        [SerializeField] private BattleIconSet iconSet;

        [Header("Table")]
        [Tooltip("Линии игрока слева направо.")]
        [SerializeField] private BattleLaneView[] playerLanes = new BattleLaneView[0];

        [Tooltip("Линии босса слева направо.")]
        [SerializeField] private BattleLaneView[] bossLanes = new BattleLaneView[0];

        [Tooltip("Колода добора игрока: из неё прилетают карты стартовой руки и добора хода.")]
        [SerializeField] private BattleDeckView deck;

        [Tooltip("Жетоны вариантов расходников.")]
        [SerializeField] private BattleItemTokenView[] consumableTokens = new BattleItemTokenView[0];

        [Tooltip("Жетон активного предмета.")]
        [SerializeField] private BattleItemTokenView activeItemToken;

        [Header("Points")]
        [Tooltip("Откуда появляются и куда уходят карты босса.")]
        [SerializeField] private Transform bossCardPoint;

        [Tooltip("Где показывается урон по боссу.")]
        [SerializeField] private Transform bossHeroPoint;

        [Tooltip("Где показывается урон по игроку.")]
        [SerializeField] private Transform playerHeroPoint;

        [Tooltip("Портрет босса (необязательно: если не назначен, ищется в сцене объект BossPortrait).")]
        [SerializeField] private BossPortraitView bossPortrait;

        [Header("Systems")]
        [SerializeField] private BattleHandView hand;
        [SerializeField] private FloatingTextSpawner floatingText;

        [Header("Layout")]
        [Tooltip("Масштаб карты на столе относительно карты в руке.")]
        [SerializeField, Min(0.1f)] private float tableCardScale = 2.4f;

        [Tooltip("Высота карты (локальные единицы префаба) — по ней считается касание цели при ударе.")]
        [SerializeField, Min(0.01f)] private float cardLength = 0.105f;

        [Tooltip("Доля длины карты, на которой ударяющая карта останавливается у цели (1 — край в край).")]
        [SerializeField, Range(0.5f, 1.1f)] private float contactFraction = 0.97f;

        [Header("Pacing (seconds)")]
        [SerializeField, Min(0f)] private float drawDelay = 0.10f;
        [SerializeField, Min(0f)] private float playDelay = 0.24f;
        [Tooltip("Пауза между стартами ударов соседних линий: удары почти одновременны, но читаются по очереди.")]
        [SerializeField, Min(0f)] private float attackStagger = 0.05f;
        [SerializeField, Min(0f)] private float damageDelay = 0.12f;
        [SerializeField, Min(0f)] private float effectDelay = 0.25f;
        [SerializeField, Min(0f)] private float destroyDelay = 0.22f;

        [Tooltip("Сколько видно предупреждение об особой атаке до начала отсчёта QTE.")]
        [SerializeField, Min(0f)] private float qteWarningDelay = 0.9f;
        [SerializeField, Min(0.05f)] private float vanishDuration = 0.2f;

        private readonly Dictionary<CardInstance, BattleCardView> views = new Dictionary<CardInstance, BattleCardView>();

        /// <summary>Рука игрока.</summary>
        public BattleHandView Hand => hand;

        /// <summary>Значки способностей и предметов.</summary>
        public BattleIconSet Icons => iconSet;

        /// <summary>Масштаб карты на столе.</summary>
        public float TableCardScale => tableCardScale;

        /// <summary>Жетон активного предмета.</summary>
        public BattleItemTokenView ActiveItemToken => activeItemToken;

        /// <summary>
        /// Назначает объекты стола (используется настройкой сцены).
        /// </summary>
        /// <param name="prefab">Префаб создаваемого объекта.</param>
        /// <param name="icons">Набор значков для интерфейса.</param>
        /// <param name="player">Состояние стороны игрока.</param>
        /// <param name="boss">Определение противника.</param>
        /// <param name="deckView">Представление колоды на столе.</param>
        /// <param name="tokens">Представления жетонов на столе.</param>
        /// <param name="itemToken">Представление жетона активного предмета.</param>
        /// <param name="bossCards">Точка размещения карточного реквизита босса.</param>
        /// <param name="bossHero">Опорная точка героя-противника.</param>
        /// <param name="playerHero">Опорная точка героя игрока.</param>
        /// <param name="handView">Представление руки игрока.</param>
        /// <param name="spawner">Компонент создания всплывающих надписей.</param>
        public void Configure(BattleCardView prefab, BattleIconSet icons, BattleLaneView[] player, BattleLaneView[] boss, BattleDeckView deckView,
                              BattleItemTokenView[] tokens, BattleItemTokenView itemToken, Transform bossCards, Transform bossHero,
                              Transform playerHero, BattleHandView handView, FloatingTextSpawner spawner)
        {
            cardPrefab = prefab;
            iconSet = icons;
            playerLanes = player;
            bossLanes = boss;
            deck = deckView;
            consumableTokens = tokens;
            activeItemToken = itemToken;
            bossCardPoint = bossCards;
            bossHeroPoint = bossHero;
            playerHeroPoint = playerHero;
            hand = handView;
            floatingText = spawner;
        }

        /// <summary>
        /// Проверяет, что все обязательные объекты стола назначены.
        /// </summary>
        /// <param name="laneCount">Число линий для одной стороны.</param>
        public bool HasValidSetup(int laneCount)
        {
            return cardPrefab != null && hand != null && floatingText != null && bossCardPoint != null && bossHeroPoint != null && playerHeroPoint != null
                   && deck != null && playerLanes.Length >= laneCount && bossLanes.Length >= laneCount;
        }

        /// <summary>
        /// Возвращает линию стороны.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="lane">Индекс линии боя.</param>
        public BattleLaneView GetLane(BattleSide side, int lane)
        {
            BattleLaneView[] lanes = side == BattleSide.Player ? playerLanes : bossLanes;
            return lane >= 0 && lane < lanes.Length ? lanes[lane] : null;
        }

        /// <summary>
        /// Находит объект карты боя.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="view">Запрошенный ракурс или объект представления.</param>
        public bool TryGetView(CardInstance card, out BattleCardView view)
        {
            view = null;
            return card != null && views.TryGetValue(card, out view) && view != null;
        }

        /// <summary>
        /// Снимает подсветку со всех линий.
        /// </summary>
        public void ClearLaneHighlights()
        {
            foreach (BattleLaneView lane in playerLanes)
            {
                lane.SetHighlight(BattleLaneView.Highlight.None);
            }

            foreach (BattleLaneView lane in bossLanes)
            {
                lane.SetHighlight(BattleLaneView.Highlight.None);
            }
        }

        /// <summary>
        /// Снимает подсветку целей со всех карт на столе.
        /// </summary>
        public void ClearCardHighlights()
        {
            foreach (BattleCardView view in views.Values)
            {
                if (view != null)
                {
                    view.SetHighlight(BattleCardView.Highlight.None);
                }
            }
        }

        /// <summary>
        /// Проигрывает одно событие боя и возвращает паузу до следующего.
        /// </summary>
        /// <param name="battleEvent">Событие.</param>
        /// <param name="engine">Бой.</param>
        /// <param name="hud">Интерфейс.</param>
        /// <param name="next">Следующее событие очереди (null — очередь пуста): серия ударов идёт почти одновременно,
        /// а урон показывается в момент касания последнего удара.</param>
        public float Play(BattleEvent battleEvent, BattleEngine engine, BattleHud hud, BattleEvent next)
        {
            switch (battleEvent.Type)
            {
                case BattleEventType.CardDrawn:
                    return PlayDraw(battleEvent);

                case BattleEventType.CardPlayed:
                    PlaceCard(battleEvent.Card, battleEvent.Lane, true);
                    return playDelay;

                case BattleEventType.CardMoved:
                    PlaceCard(battleEvent.Card, battleEvent.Lane, false);
                    return effectDelay;

                case BattleEventType.Attack:
                    float impact = PlayAttack(battleEvent);
                    return next != null && next.Type == BattleEventType.Attack ? attackStagger : impact;

                case BattleEventType.CardDamaged:
                    if (TryGetView(battleEvent.Card, out BattleCardView damaged))
                    {
                        damaged.SetStats(engine.GetAttack(battleEvent.Card), battleEvent.ValueAfter, battleEvent.Card.Definition.Attack, battleEvent.Card.MaxHealth);
                        damaged.PlayHitFlash();
                        damaged.PlayKnock(-LaneForward(battleEvent.Card.Owner));
                        Spawn(damaged.transform.position, battleEvent.Amount > 0 ? $"-{battleEvent.Amount}" : "блок", battleEvent.Amount > 0 ? BattleVisuals.Damage : BattleVisuals.Shield, 1.2f);
                    }

                    return damageDelay;

                case BattleEventType.HeroDamaged:
                    Spawn(HeroPoint(battleEvent.Side), $"-{battleEvent.Amount}", BattleVisuals.Damage, 1.8f);
                    hud.SetDisplayedHealth(battleEvent.Side, battleEvent.ValueAfter);
                    return damageDelay;

                case BattleEventType.CardDestroyed:
                    PlayDestroy(battleEvent);
                    return destroyDelay;

                case BattleEventType.CardHealed:
                    SpawnOnCard(battleEvent.Card, $"+{battleEvent.Amount}", BattleVisuals.Heal);
                    RefreshCard(engine, battleEvent.Card);
                    return effectDelay;

                case BattleEventType.HeroHealed:
                    Spawn(HeroPoint(battleEvent.Side), $"+{battleEvent.Amount}", BattleVisuals.Heal, 1.6f);
                    hud.SetDisplayedHealth(battleEvent.Side, battleEvent.ValueAfter);
                    return effectDelay;

                case BattleEventType.ShieldApplied:
                    SpawnOnCard(battleEvent.Card, $"щит {battleEvent.ValueAfter}", BattleVisuals.Shield);
                    RefreshCard(engine, battleEvent.Card);
                    return effectDelay;

                case BattleEventType.AttackChanged:
                    SpawnOnCard(battleEvent.Card, battleEvent.Amount > 0 ? $"+{battleEvent.Amount} атк" : $"{battleEvent.Amount} атк",
                                battleEvent.Amount > 0 ? BattleVisuals.Heal : BattleVisuals.Damage);
                    RefreshCard(engine, battleEvent.Card);
                    return effectDelay;

                case BattleEventType.Cleansed:
                    SpawnOnCard(battleEvent.Card, "очищено", BattleVisuals.Shield);
                    RefreshCard(engine, battleEvent.Card);
                    return effectDelay;

                case BattleEventType.EnergyChanged:
                    return PlayEnergy(battleEvent, hud);

                case BattleEventType.ConsumableUsed:
                case BattleEventType.ActiveItemUsed:
                    // Своё применение игрок видит по столу; сообщаем только о действиях босса.
                    if (battleEvent.Side == BattleSide.Boss)
                    {
                        hud.ShowToast($"Босс применяет: {battleEvent.Message}", false);
                    }

                    return effectDelay;

                case BattleEventType.BossAbility:
                    hud.ShowToast(battleEvent.Message, false);
                    return effectDelay;

                case BattleEventType.RoundStarted:
                    hud.SetDisplayedRound(battleEvent.Amount);
                    hud.ShowBanner(battleEvent.Message);
                    return 0.5f;

                case BattleEventType.PhaseChanged:
                    hud.SetDisplayedPhase((BattlePhase)battleEvent.Amount);
                    hud.ShowBanner(battleEvent.Message);
                    return 0.35f;

                case BattleEventType.DrawSkipped:
                    // Пустая колода или полная рука игрока — короткое сообщение; о руке босса не сообщаем.
                    if (battleEvent.Side == BattleSide.Player)
                    {
                        hud.ShowToast(battleEvent.Message, false);
                    }

                    return 0.1f;

                case BattleEventType.AttackEvaded:
                    if (TryGetView(battleEvent.Card, out BattleCardView evader))
                    {
                        evader.PlayDodge(Vector3.Cross(Vector3.up, LaneForward(battleEvent.Card.Owner)));
                        Spawn(evader.transform.position, "уклонение", BattleVisuals.Shield, 1.1f);
                        RefreshCard(engine, battleEvent.Card);
                    }

                    return damageDelay + 0.15f;

                case BattleEventType.EvadeGranted:
                    SpawnOnCard(battleEvent.Card, "уклонение", BattleVisuals.Shield);
                    RefreshCard(engine, battleEvent.Card);
                    return effectDelay;

                case BattleEventType.CardCreated:
                    return PlayCardToHand(battleEvent, battleEvent.Amount > 0, battleEvent.Amount > 0 ? "копия в руку" : "копия в сброс", hud);

                case BattleEventType.CardReturned:
                    return PlayCardToHand(battleEvent, true, "из сброса", hud);

                case BattleEventType.TrapSet:
                case BattleEventType.TrapTriggered:
                case BattleEventType.TrapRemoved:
                    return PlayTrap(battleEvent, engine, hud);

                case BattleEventType.BossPhaseChanged:
                    return PlayBossPhase(battleEvent, engine, hud);

                case BattleEventType.DeckReshuffled:
                    // Сброс вернулся в колоду: у игрока — надпись у колоды на столе и короткое сообщение; счётчики колоды обновит SyncAll.
                    if (battleEvent.Side != BattleSide.Player)
                    {
                        return 0.1f;
                    }

                    Spawn(deck != null ? deck.SpawnPoint.position : transform.position, "сброс → колода", BattleVisuals.Neutral, 1f);
                    hud.ShowToast(battleEvent.Message, false);
                    return effectDelay;

                case BattleEventType.QteStarted:
                {
                    // Предупреждение и клавиша видны чуть раньше, чем пойдёт отсчёт (его запускает состояние QTE после проигрывания).
                    QteSession session = engine.ActiveQte;
                    hud.Qte.ShowChallenge(battleEvent.Message, (QteKey)battleEvent.Amount, session != null ? session.Challenge.Prompt : string.Empty,
                                          session != null ? session.TimeLimit : 0f);
                    return qteWarningDelay;
                }

                case BattleEventType.QteResolved:
                    hud.Qte.ShowResult((QteState)battleEvent.Amount, battleEvent.Message);
                    if ((QteState)battleEvent.Amount == QteState.Succeeded)
                    {
                        Spawn(HeroPoint(BattleSide.Player), "уклонение", BattleVisuals.Heal, 1.4f);
                    }

                    return (QteState)battleEvent.Amount == QteState.Cancelled ? 0.3f : effectDelay * 2f;

                case BattleEventType.BattleEnded:
                    return 0.6f;

                default:
                    return 0.1f;
            }
        }

        /// <summary>
        /// Приводит все объекты стола в соответствие с фактическим состоянием боя.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        public void SyncAll(BattleEngine engine)
        {
            foreach (KeyValuePair<CardInstance, BattleCardView> pair in views)
            {
                if (pair.Value == null)
                {
                    continue;
                }

                RefreshCard(engine, pair.Key);
                if (pair.Key.IsOnBoard)
                {
                    BattleLaneView lane = GetLane(pair.Key.Owner, pair.Key.Lane);
                    if (lane != null && pair.Value.transform.parent != lane.CardAnchor)
                    {
                        pair.Value.MoveTo(lane.CardAnchor, Vector3.zero, Quaternion.identity, tableCardScale);
                    }
                }
            }

            for (int lane = 0; lane < engine.Rules.LaneCount; lane++)
            {
                GetLane(BattleSide.Player, lane)?.SetTrap(engine.Player.GetTrap(lane));
                GetLane(BattleSide.Boss, lane)?.SetTrap(engine.Boss.GetTrap(lane));
            }

            BossPhaseVisuals look = engine.BossPhases.Current.Visuals;
            BossPortraitView portrait = Portrait();
            if (portrait != null)
            {
                portrait.Show(look.ResolvePortrait(engine.BossDefinition.Portrait), look.PortraitTint);
            }

            bool playerTurn = engine.Phase == BattlePhase.PlayerTurn;
            SideState player = engine.Player;
            DeckPile pile = player.Deck;
            deck.Show(pile.DisplayName, pile.Faction, pile.Count, player.Discard.Count);

            for (int i = 0; i < consumableTokens.Length; i++)
            {
                bool hasOffer = i < player.Offers.Count;
                consumableTokens[i].Show(hasOffer ? Icon(player.Offers[i]) : null, playerTurn && hasOffer && !player.ConsumableUsedThisRound);
            }

            if (activeItemToken != null)
            {
                int cooldown = engine.GetActiveItemCooldown(BattleSide.Player);
                activeItemToken.Show(Icon(player.ActiveItem), playerTurn && cooldown == 0);
            }
        }

        /// <summary>
        /// Обновляет числа, стоимость и строку состояния карты по фактическому состоянию.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        public void RefreshCard(BattleEngine engine, CardInstance card)
        {
            if (!TryGetView(card, out BattleCardView view))
            {
                return;
            }

            CardDefinition definition = card.Definition;
            view.SetStats(engine.GetAttack(card), card.Health, definition.Attack, card.MaxHealth);
            if (!card.IsOnBoard && card.Owner == BattleSide.Player)
            {
                int cost = engine.GetPlayCost(card);
                view.SetCost(cost, cost < definition.Cost);
                view.SetDimmed(engine.Phase == BattlePhase.PlayerTurn && !engine.CanPlay(card).Success);
                view.SetStatus(string.Empty, BattleVisuals.Ink);
                return;
            }

            view.SetCost(definition.Cost, false);
            view.SetDimmed(false);
            view.SetStatus(BuildStatus(engine, card), BattleVisuals.Ink);
        }

        /// <summary>
        /// Короткая строка состояния карты на столе.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        public static string BuildStatus(BattleEngine engine, CardInstance card)
        {
            var parts = new List<string>();
            if (card.IsOnBoard && card.PlacedRound >= engine.Round && engine.Phase == BattlePhase.PlayerTurn)
            {
                parts.Add("в бой со след. раунда");
            }

            if (card.Shield > 0)
            {
                parts.Add($"щит {card.Shield}");
            }

            if (card.Weakness > 0)
            {
                parts.Add($"ослаблен -{card.Weakness}");
            }

            if (card.EvadeCharges > 0)
            {
                parts.Add(card.EvadeCharges > 1 ? $"уклонение ×{card.EvadeCharges}" : "уклонение");
            }

            if (card.IsCopy)
            {
                parts.Add("копия");
            }

            if (card.IsOnBoard && card.Owner == BattleSide.Player && engine.Phase == BattlePhase.PlayerTurn)
            {
                // Активируемая способность, которую можно применить прямо сейчас (нажатием на карту).
                foreach (AbilityState ability in card.Abilities)
                {
                    if (ability.Spec.Trigger == AbilityTrigger.Activated && engine.CanActivateAbility(card, ability.Index).Success)
                    {
                        parts.Add(ability.Spec.Effect == AbilityEffectType.MoveToLane ? "может шагнуть" : "способность готова");
                        break;
                    }
                }
            }

            return string.Join(" · ", parts);
        }

        /// <summary>
        /// Значок расходника (null — нет предмета или набора значков).
        /// </summary>
        /// <param name="item">Определение предмета.</param>
        public Sprite Icon(ConsumableDefinition item)
        {
            return iconSet != null ? iconSet.For(item) : null;
        }

        /// <summary>
        /// Значок активного предмета (null — нет предмета или набора значков).
        /// </summary>
        /// <param name="item">Определение предмета.</param>
        public Sprite Icon(ActiveItemDefinition item)
        {
            return iconSet != null ? iconSet.For(item) : null;
        }

        /// <summary>Проигрывает перемещение новой карты из колоды к руке.</summary>
        /// <param name="battleEvent">Событие, сформированное движком боя.</param>
        private float PlayDraw(BattleEvent battleEvent)
        {
            if (battleEvent.Side != BattleSide.Player)
            {
                return 0.05f;
            }

            BattleCardView view = CreateView(battleEvent.Card, deck != null ? deck.SpawnPoint : transform, 0.6f);
            hand.Add(view);
            return drawDelay;
        }

        /// <summary>
        /// Карта, созданная способностью или вернувшаяся из сброса: у игрока она прилетает в руку от колоды
        /// (или от погибшей карты); ушедшая в сброс копия и карты босса отмечаются только надписью.
        /// </summary>
        /// <param name="battleEvent">Событие, сформированное движком боя.</param>
        /// <param name="toHand">Признак переноса карты в руку.</param>
        /// <param name="label">Текстовая подпись.</param>
        /// <param name="hud">Экранный интерфейс.</param>
        private float PlayCardToHand(BattleEvent battleEvent, bool toHand, string label, BattleHud hud)
        {
            if (battleEvent.Side != BattleSide.Player)
            {
                Spawn(bossCardPoint.position, label, BattleVisuals.Neutral, 1f);
                hud.ShowToast(battleEvent.Message, false);
                return effectDelay;
            }

            Transform from = deck != null ? deck.SpawnPoint : transform;
            if (!toHand)
            {
                Spawn(from.position, label, BattleVisuals.Neutral, 1f);
                hud.ShowToast(battleEvent.Message, false);
                return effectDelay;
            }

            if (TryGetView(battleEvent.Card, out BattleCardView existing))
            {
                hand.Remove(existing);
                views.Remove(battleEvent.Card);
                Destroy(existing.gameObject);
            }

            BattleCardView view = CreateView(battleEvent.Card, from, 0.6f);
            hand.Add(view);
            Spawn(from.position, label, BattleVisuals.Heal, 1f);
            hud.ShowToast(battleEvent.Message, false);
            return playDelay;
        }

        /// <summary>
        /// Переход фазы босса: интерфейс затемняет стол и называет новую фазу, портрет меняется под затемнением.
        /// Проигрывание остальных событий (и действия игрока) ждёт, пока переход не закончится.
        /// </summary>
        /// <param name="battleEvent">Событие, сформированное движком боя.</param>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="hud">Экранный интерфейс.</param>
        private float PlayBossPhase(BattleEvent battleEvent, BattleEngine engine, BattleHud hud)
        {
            float duration = hud.ShowBossPhaseTransition(battleEvent.Amount, out float swapAt);
            IReadOnlyList<BossPhaseDefinition> phases = engine.BossPhases.Phases;
            BossPortraitView portrait = Portrait();
            if (portrait != null && battleEvent.Amount >= 0 && battleEvent.Amount < phases.Count)
            {
                BossPhaseVisuals look = phases[battleEvent.Amount].Visuals;
                portrait.ShowAfter(swapAt, look.ResolvePortrait(engine.BossDefinition.Portrait), look.PortraitTint);
            }

            return duration;
        }

        /// <summary>
        /// Портрет босса: назначенный или найденный в сцене при первом обращении.
        /// </summary>
        private BossPortraitView Portrait()
        {
            if (bossPortrait == null)
            {
                bossPortrait = BossPortraitView.FindInScene();
            }

            return bossPortrait;
        }

        /// <summary>
        /// Ловушки: обозначение линии обновляется по фактическому состоянию, срабатывание отмечается надписью и вспышкой карты.
        /// </summary>
        /// <param name="battleEvent">Событие, сформированное движком боя.</param>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="hud">Экранный интерфейс.</param>
        private float PlayTrap(BattleEvent battleEvent, BattleEngine engine, BattleHud hud)
        {
            BattleLaneView lane = GetLane(battleEvent.Side, battleEvent.Lane);
            LaneTrap current = engine.GetSide(battleEvent.Side).GetTrap(battleEvent.Lane);
            if (lane != null)
            {
                lane.SetTrap(current);
            }

            Vector3 point = lane != null && lane.CardAnchor != null ? lane.CardAnchor.position : HeroPoint(battleEvent.Side);
            switch (battleEvent.Type)
            {
                case BattleEventType.TrapSet:
                    Spawn(point, "ловушка", battleEvent.Side == BattleSide.Player ? BattleVisuals.Damage : BattleVisuals.Energy, 1f);
                    if (battleEvent.Side == BattleSide.Player)
                    {
                        hud.ShowToast($"Противник ставит ловушку на вашу линию {battleEvent.Lane + 1}", false);
                    }

                    return effectDelay;
                case BattleEventType.TrapTriggered:
                    Spawn(point, "ловушка!", BattleVisuals.Damage, 1.2f);
                    if (TryGetView(battleEvent.Card, out BattleCardView caught))
                    {
                        caught.PlayHitFlash();
                    }

                    hud.ShowToast(battleEvent.Message, false);
                    return effectDelay + 0.1f;
                default:
                    return 0.1f;
            }
        }

        /// <summary>Перемещает визуальную карту на указанную боевую линию.</summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="fromHand">Признак размещения карты из руки.</param>
        private void PlaceCard(CardInstance card, int lane, bool fromHand)
        {
            BattleLaneView laneView = GetLane(card.Owner, lane);
            if (laneView == null)
            {
                return;
            }

            if (!TryGetView(card, out BattleCardView view))
            {
                view = CreateView(card, bossCardPoint, tableCardScale * 0.5f);
            }
            else if (fromHand)
            {
                hand.Remove(view);
            }

            view.SetInteractable(true);
            view.SetHighlight(BattleCardView.Highlight.None);
            view.SetHoverAxis(Vector3.back);
            view.MoveTo(laneView.CardAnchor, Vector3.zero, Quaternion.identity, tableCardScale);
        }

        /// <summary>
        /// Удар строго по линии атаки: от точки линии атакующего к точке линии цели (или к пустой линии напротив),
        /// без учёта текущего смещения карт, чтобы одновременные удары не сбивали направление друг другу.
        /// </summary>
        /// <returns>Время до касания цели.</returns>
        /// <param name="battleEvent">Событие, сформированное движком боя.</param>
        private float PlayAttack(BattleEvent battleEvent)
        {
            CardInstance attackerCard = battleEvent.Card;
            if (!TryGetView(attackerCard, out BattleCardView attacker))
            {
                return attackStagger;
            }

            BattleSide opponent = attackerCard.Owner.Opponent();
            BattleLaneView from = GetLane(attackerCard.Owner, attackerCard.Lane);
            BattleLaneView to = battleEvent.Target != null && battleEvent.Target.IsOnBoard
                ? GetLane(battleEvent.Target.Owner, battleEvent.Target.Lane)
                : GetLane(opponent, attackerCard.Lane);
            if (from == null || to == null)
            {
                attacker.PlayStrike(LaneForward(attackerCard.Owner), cardLength * tableCardScale * 0.4f);
                return attacker.StrikeImpactDelay;
            }

            Vector3 delta = to.CardAnchor.position - from.CardAnchor.position;
            delta.y = 0f;
            float reach = Mathf.Max(0f, delta.magnitude - cardLength * tableCardScale * contactFraction);
            attacker.PlayStrike(delta, reach);
            return attacker.StrikeImpactDelay;
        }

        /// <summary>
        /// Гибель карты: короткая вспышка уже показана уроном, карта быстро сжимается на месте и исчезает.
        /// </summary>
        /// <param name="battleEvent">Событие, сформированное движком боя.</param>
        private void PlayDestroy(BattleEvent battleEvent)
        {
            if (!TryGetView(battleEvent.Card, out BattleCardView view))
            {
                return;
            }

            views.Remove(battleEvent.Card);
            Spawn(view.transform.position, "повержен", BattleVisuals.Neutral, 1f);
            view.SetInteractable(false);
            view.PlayHitFlash();
            Transform parent = view.transform.parent;
            Vector3 lifted = parent != null ? parent.InverseTransformPoint(view.transform.position + Vector3.up * 0.03f) : view.transform.position;
            view.MoveTo(parent, lifted, view.transform.localRotation, 0f);
            Destroy(view.gameObject, vanishDuration + 0.05f);
        }

        /// <summary>Отображает изменение энергии после игрового события.</summary>
        /// <param name="battleEvent">Событие, сформированное движком боя.</param>
        /// <param name="hud">Экранный интерфейс.</param>
        private float PlayEnergy(BattleEvent battleEvent, BattleHud hud)
        {
            if (battleEvent.Side != BattleSide.Player)
            {
                return 0f;
            }

            hud.SetDisplayedEnergy(battleEvent.ValueAfter);
            if (battleEvent.Amount <= 0)
            {
                return 0.05f;
            }

            Vector3 position = TryGetView(battleEvent.Card, out BattleCardView source) ? source.transform.position : HeroPoint(BattleSide.Player);
            Spawn(position, $"+{battleEvent.Amount} эн.", BattleVisuals.Energy, 1.1f);
            return effectDelay;
        }

        /// <summary>Создаёт привязанный к игровому экземпляру визуальный объект карты.</summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="from">Исходная точка или источник переноса.</param>
        /// <param name="startScale">Исходный масштаб объекта перед анимацией.</param>
        private BattleCardView CreateView(CardInstance card, Transform from, float startScale)
        {
            BattleCardView view = Instantiate(cardPrefab, from.position, from.rotation * Quaternion.Euler(90f, 0f, 0f));
            view.transform.localScale = Vector3.one * startScale;
            view.Bind(card, iconSet != null ? iconSet.For(card.Definition) : null);
            views[card] = view;
            return view;
        }

        /// <summary>
        /// Направление «вперёд» по линиям стороны: от её ряда к ряду противника.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        private Vector3 LaneForward(BattleSide side)
        {
            BattleLaneView own = GetLane(side, 0);
            BattleLaneView other = GetLane(side.Opponent(), 0);
            if (own == null || other == null)
            {
                return side == BattleSide.Player ? Vector3.forward : Vector3.back;
            }

            Vector3 delta = other.CardAnchor.position - own.CardAnchor.position;
            delta.y = 0f;
            return delta.normalized;
        }

        /// <summary>Выводит всплывающий текст над выбранной картой.</summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="message">Текст сообщения.</param>
        /// <param name="color">Цвет оформления.</param>
        private void SpawnOnCard(CardInstance card, string message, Color color)
        {
            if (TryGetView(card, out BattleCardView view))
            {
                Spawn(view.transform.position, message, color, 1f);
            }
        }

        /// <summary>Выводит всплывающий текст в мировой позиции стола.</summary>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="message">Текст сообщения.</param>
        /// <param name="color">Цвет оформления.</param>
        /// <param name="scale">Масштаб объекта или эффекта.</param>
        private void Spawn(Vector3 position, string message, Color color, float scale)
        {
            if (floatingText != null)
            {
                floatingText.Spawn(position + Vector3.up * 0.03f, message, color, scale);
            }
        }

        /// <summary>Возвращает позицию текста урона для указанной стороны.</summary>
        /// <param name="side">Сторона боя.</param>
        private Vector3 HeroPoint(BattleSide side)
        {
            return side == BattleSide.Player ? playerHeroPoint.position : bossHeroPoint.position;
        }
    }
}
