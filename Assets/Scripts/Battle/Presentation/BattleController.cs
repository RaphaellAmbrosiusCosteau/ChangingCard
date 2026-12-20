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
        [SerializeField] private BattleRules rules = new BattleRules();
        [SerializeField, Min(1)] private int bossHealth = 10;
        [SerializeField] private CardDefinition[] playerCards;
        [SerializeField] private CardDefinition[] startingOpponents;
        [SerializeField] private Button endTurn;
        [SerializeField] private Button restart;
        [SerializeField] private Text stats;
        [SerializeField] private Text status;
        [SerializeField] private Text cardDetails;

        private int selectedIndex;

        /// <summary>Текущая партия.</summary>
        public BattleEngine Engine { get; private set; }

        /// <summary>Проверяет связи сцены, подключает кнопки и открывает бой.</summary>
        private void Awake()
        {
            if (pointerCamera == null || rules == null || board == null || !board.HasValidSetup(rules.LaneCount)
                || endTurn == null || restart == null || stats == null || status == null || cardDetails == null
                || playerCards == null || playerCards.Length == 0 || System.Array.Exists(playerCards, card => card == null)
                || startingOpponents == null || startingOpponents.Length != rules.LaneCount || bossHealth < 1)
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

        /// <summary>Обрабатывает переключение в резерве и выбор свободной линии мышью.</summary>
        private void Update()
        {
            if (pointerCamera.orthographic)
            {
                pointerCamera.orthographicSize = Mathf.Max(3.55f, 4.65f / pointerCamera.aspect);
            }

            if (Engine.IsFinished)
            {
                return;
            }

            if (Keyboard.current?.tabKey.wasPressedThisFrame == true && Engine.Player.Reserve.Count > 1)
            {
                selectedIndex = (selectedIndex + 1) % Engine.Player.Reserve.Count;
                RefreshReserve();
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
            Engine = new BattleEngine(rules, bossHealth, playerCards, startingOpponents);
            Engine.StartBattle();
            Engine.DrainEvents();
            selectedIndex = 0;
            Refresh("Выберите карту и свободную линию игрока.");
        }

        /// <summary>Выставляет выбранную карту либо объясняет отказ.</summary>
        /// <param name="lane">Индекс линии игрока.</param>
        private void PlayCard(int lane)
        {
            IReadOnlyList<CardInstance> reserve = Engine.Player.Reserve;
            CardInstance card = reserve.Count > 0 ? reserve[selectedIndex] : null;
            ActionResult result = Engine.PlayCard(card, lane);
            if (!result.Success)
            {
                status.text = result.Reason;
                return;
            }

            Engine.DrainEvents();
            selectedIndex = reserve.Count == 0 ? 0 : Mathf.Min(selectedIndex, reserve.Count - 1);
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
            stats.text = $"Раунд {Engine.Round}     Игрок {Engine.Player.Health}/{Engine.Player.MaxHealth}     Противник {Engine.Boss.Health}/{Engine.Boss.MaxHealth}";
            status.text = message;
            endTurn.interactable = !Engine.IsFinished;
            RefreshReserve();
        }

        /// <summary>Показывает следующую карту из резерва и её характеристики.</summary>
        private void RefreshReserve()
        {
            IReadOnlyList<CardInstance> reserve = Engine.Player.Reserve;
            CardInstance card = reserve.Count > 0 && !Engine.IsFinished ? reserve[selectedIndex] : null;
            board.ShowReserve(card);
            cardDetails.text = card != null
                ? $"{card.Definition.DisplayName} · Атака {card.BaseAttack} · Здоровье {card.Health} · Резерв {reserve.Count}"
                : Engine.IsFinished ? string.Empty : "Резерв пуст.";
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
