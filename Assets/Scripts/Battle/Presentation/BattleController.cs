using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>Принимает команды игрока, обновляет стол и выводит результат ударов.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleController : MonoBehaviour
    {
        [SerializeField] private Camera pointerCamera;
        [SerializeField] private BattleBoardView board;
        [SerializeField] private BattleConfig config;
        [SerializeField] private Button endTurn;
        [SerializeField] private Button restart;
        [SerializeField] private Text stats;
        [SerializeField] private Text status;
        [SerializeField] private Text cardDetails;

        private int selectedIndex;
        private int displayedPhase;

        /// <summary>Текущая партия.</summary>
        public BattleEngine Engine { get; private set; }

        /// <summary>Проверяет связи сцены, подключает кнопки и открывает бой.</summary>
        private void Awake()
        {
            if (pointerCamera == null || config == null || config.Boss == null || config.PlayerDeck == null || config.CardCatalog == null
                || board == null || !board.HasValidSetup(config.Rules.LaneCount)
                || endTurn == null || restart == null || stats == null || status == null || cardDetails == null)
            {
                Debug.LogError("BattleController: проверьте настройки боя и ссылки сцены.", this);
                enabled = false;
                return;
            }

            endTurn.onClick.AddListener(RequestEndTurn);
            restart.onClick.AddListener(StartBattle);
            StartBattle();
        }

        /// <summary>Снимает подписки при выгрузке сцены.</summary>
        private void OnDestroy()
        {
            if (endTurn != null)
            {
                endTurn.onClick.RemoveListener(RequestEndTurn);
            }

            if (restart != null)
            {
                restart.onClick.RemoveListener(StartBattle);
            }
        }

        /// <summary>Обрабатывает переключение в руке и выбор свободной линии мышью.</summary>
        private void Update()
        {
            if (pointerCamera.orthographic)
            {
                pointerCamera.orthographicSize = Mathf.Max(3.55f, 4.65f / pointerCamera.aspect);
            }

            if (Engine == null || Engine.IsFinished)
            {
                return;
            }

            if (Keyboard.current?.tabKey.wasPressedThisFrame == true && Engine.Player.Hand.Count > 1)
            {
                selectedIndex = (selectedIndex + 1) % Engine.Player.Hand.Count;
                RefreshHand();
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse?.leftButton.wasPressedThisFrame != true || EventSystem.current?.IsPointerOverGameObject() == true)
            {
                return;
            }

            Ray ray = pointerCamera.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit) && hit.collider.TryGetComponent(out BattleLaneView lane)
                && lane.Side == BattleSide.Player)
            {
                PlayCard(lane.LaneIndex);
            }
        }

        /// <summary>Создаёт новую партию в начальной расстановке.</summary>
        private void StartBattle()
        {
            CardRegistry registry = config.CardCatalog.CreateRegistry();
            CardCollection collection = CardCollection.FromDecks(config.StarterDecks);
            DeckList list = DeckList.FromDefinition(config.PlayerDeck);
            if (!BattleDeck.TryCreate(list, registry, collection, config.DeckRules, out BattleDeck deck, out DeckValidationResult validation))
            {
                status.text = validation.Issues[0].Message;
                endTurn.interactable = false;
                return;
            }

            Engine = new BattleEngine(config, null, System.Environment.TickCount, deck);
            Engine.StartBattle();
            Engine.DrainEvents();
            selectedIndex = 0;
            displayedPhase = Engine.BossPhases.CurrentIndex;
            Refresh("Выберите карту и свободную линию игрока.");
        }

        /// <summary>Выставляет выбранную карту либо объясняет отказ.</summary>
        /// <param name="lane">Индекс линии игрока.</param>
        private void PlayCard(int lane)
        {
            IReadOnlyList<CardInstance> hand = Engine.Player.Hand;
            CardInstance card = hand.Count > 0 ? hand[selectedIndex] : null;
            ActionResult result = Engine.PlayCard(card, lane, Engine.SuggestPlayChoice(card, lane));
            if (!result.Success)
            {
                status.text = result.Reason;
                return;
            }

            Engine.DrainEvents();
            selectedIndex = hand.Count == 0 ? 0 : Mathf.Min(selectedIndex, hand.Count - 1);
            Refresh($"{card.Definition.DisplayName} · Линия {lane + 1}");
        }

        /// <summary>Завершает ход игрока и выводит итог боевой фазы.</summary>
        private void RequestEndTurn()
        {
            ActionResult result = Engine.EndPlayerTurn();
            if (!result.Success)
            {
                status.text = result.Reason;
                return;
            }

            string summary = SummarizeCombat(Engine.DrainEvents());
            if (Engine.IsFinished)
            {
                summary = Engine.Outcome == BattleOutcome.Victory ? $"Победа! {summary}" : $"Поражение. {summary}";
            }

            Refresh(summary);
        }

        /// <summary>Обновляет поле, здоровье сторон и доступность завершения хода.</summary>
        /// <param name="message">Текст о последнем действии или раунде.</param>
        private void Refresh(string message)
        {
            board.Sync(Engine);
            stats.text = $"Раунд {Engine.Round}   Игрок {Engine.Player.Health}/{Engine.Player.MaxHealth}   Фаза {Engine.BossPhases.CurrentIndex + 1}/{Engine.BossPhases.Count}: {Engine.Boss.Health}/{Engine.Boss.MaxHealth}   Энергия {Engine.Player.Energy}/{Engine.Rules.MaxEnergy}";
            if (displayedPhase != Engine.BossPhases.CurrentIndex)
            {
                displayedPhase = Engine.BossPhases.CurrentIndex;
                message = $"{Engine.BossPhases.Current.DisplayName}. {message}";
            }

            status.text = message;
            endTurn.interactable = !Engine.IsFinished;
            RefreshHand();
        }

        /// <summary>Показывает следующую карту из руки и её характеристики.</summary>
        private void RefreshHand()
        {
            IReadOnlyList<CardInstance> hand = Engine.Player.Hand;
            selectedIndex = Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, hand.Count - 1));
            CardInstance card = hand.Count > 0 && !Engine.IsFinished ? hand[selectedIndex] : null;
            board.ShowReserve(card);
            cardDetails.text = card != null
                ? $"{card.Definition.DisplayName} · Атака {card.BaseAttack} · Здоровье {card.Health} · Цена {Engine.GetPlayCost(card)} · Рука {hand.Count} · Колода {Engine.Player.Deck.Count} · Сброс {Engine.Player.Discard.Count}"
                : Engine.IsFinished ? string.Empty : "Рука пуста.";
        }

        /// <summary>Собирает короткий итог раунда по боевым событиям.</summary>
        /// <param name="events">События завершённого хода.</param>
        private static string SummarizeCombat(IReadOnlyList<BattleEvent> events)
        {
            int damageToPlayer = 0;
            int damageToBoss = 0;
            int hits = 0;
            int lostCards = 0;
            foreach (BattleEvent entry in events)
            {
                if (entry.Type == BattleEventType.HeroDamaged)
                {
                    if (entry.Side == BattleSide.Player)
                    {
                        damageToPlayer += entry.Amount;
                    }
                    else
                    {
                        damageToBoss += entry.Amount;
                    }
                }
                else if (entry.Type == BattleEventType.CardDamaged)
                {
                    hits++;
                }
                else if (entry.Type == BattleEventType.CardDestroyed)
                {
                    lostCards++;
                }
            }

            var parts = new List<string>();
            if (damageToPlayer > 0) parts.Add($"Игрок −{damageToPlayer} здоровья");
            if (damageToBoss > 0) parts.Add($"Противник −{damageToBoss} здоровья");
            if (hits > 0) parts.Add($"Удары по картам {hits}");
            if (lostCards > 0) parts.Add($"Погибло карт {lostCards}");
            return parts.Count > 0 ? string.Join(" · ", parts) : "В этом раунде никто не атаковал.";
        }
    }
}
