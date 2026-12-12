using ChangingCard.Battle;
using ChangingCard.Battle.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChangingCard.Prototype
{
    /// <summary>Выбирает карту для показа и перемещает её между резервом и клетками игрового поля.</summary>
    [DisallowMultipleComponent]
    public sealed class BoardInteraction : MonoBehaviour
    {
        public const int BoardSize = 5;

        [SerializeField] private Camera boardCamera;
        [SerializeField] private BoxCollider[] cells;
        [SerializeField] private BattleCardView card;
        [SerializeField] private CardDefinition[] cardChoices;
        [SerializeField] private Transform reserve;
        [SerializeField] private Text status;
        [SerializeField] private Text cardDetails;

        private CardInstance[] cards;
        private int selectedIndex;

        /// <summary>Столбец и ряд занятой клетки или null, если карта в резерве.</summary>
        public Vector2Int? OccupiedCell { get; private set; }

        /// <summary>Проверяет ссылки сцены и показывает начальную карту.</summary>
        private void Awake()
        {
            if (boardCamera == null || card == null || reserve == null || status == null || cardDetails == null
                || cells == null || cells.Length != BoardSize * BoardSize || System.Array.Exists(cells, cell => cell == null)
                || cardChoices == null || cardChoices.Length == 0 || System.Array.Exists(cardChoices, choice => choice == null))
            {
                Debug.LogError("BoardInteraction: не настроены камера, варианты карт, интерфейс или 25 клеток.", this);
                enabled = false;
                return;
            }

            cards = new CardInstance[cardChoices.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i] = new CardInstance(i + 1, cardChoices[i], BattleSide.Player);
            }

            SelectCard(0);
        }

        /// <summary>Обрабатывает выбор карты, указатель и возврат в резерв.</summary>
        private void Update()
        {
            boardCamera.orthographicSize = Mathf.Max(3.55f, 4.65f / boardCamera.aspect);
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;

            if (keyboard?.tabKey.wasPressedThisFrame == true)
            {
                SelectCard((selectedIndex + 1) % cards.Length);
                return;
            }

            if (keyboard?.escapeKey.wasPressedThisFrame == true || mouse?.rightButton.wasPressedThisFrame == true)
            {
                ReturnCard();
                return;
            }

            if (mouse?.leftButton.wasPressedThisFrame == true)
            {
                Ray ray = boardCamera.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out RaycastHit hit))
                {
                    int index = System.Array.IndexOf(cells, hit.collider);
                    if (index >= 0)
                    {
                        PlaceCard(index);
                    }
                }
            }
        }

        /// <summary>Показывает выбранный вариант и возвращает его в резерв.</summary>
        /// <param name="index">Индекс определения в списке вариантов сцены.</param>
        private void SelectCard(int index)
        {
            selectedIndex = index;
            CardInstance instance = cards[index];
            CardDefinition definition = instance.Definition;
            card.Bind(instance);
            cardDetails.text = $"{definition.DisplayName} · Стоимость {definition.Cost} · Атака {instance.BaseAttack} · Здоровье {instance.Health}";
            ReturnCard();
        }

        /// <summary>Кладёт карту поверх клетки и показывает её координаты.</summary>
        /// <param name="index">Индекс клетки от ближнего ряда к дальнему, слева направо.</param>
        private void PlaceCard(int index)
        {
            var coordinates = new Vector2Int(index % BoardSize, index / BoardSize);
            OccupiedCell = coordinates;
            BoxCollider cell = cells[index];
            card.transform.position = cell.bounds.center + Vector3.up * (cell.bounds.extents.y + 0.045f);
            status.text = $"Карта на поле · столбец {coordinates.x + 1}, ряд {coordinates.y + 1}";
        }

        /// <summary>Возвращает карту в исходную точку и освобождает занятую клетку.</summary>
        private void ReturnCard()
        {
            OccupiedCell = null;
            card.transform.position = reserve.position;
            status.text = "Карта в резерве";
        }
    }
}
