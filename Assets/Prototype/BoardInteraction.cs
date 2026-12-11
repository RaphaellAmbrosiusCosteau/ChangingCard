using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChangingCard.Prototype
{
    /// <summary>Перемещает демонстрационную карту между резервом и клетками игрового поля.</summary>
    [DisallowMultipleComponent]
    public sealed class BoardInteraction : MonoBehaviour
    {
        public const int BoardSize = 5;

        [SerializeField] private Camera boardCamera;
        [SerializeField] private BoxCollider[] cells;
        [SerializeField] private Transform card;
        [SerializeField] private Transform reserve;
        [SerializeField] private Text status;

        /// <summary>Столбец и ряд занятой клетки или null, если карта в резерве.</summary>
        public Vector2Int? OccupiedCell { get; private set; }

        /// <summary>Проверяет ссылки сцены и показывает начальную раскладку.</summary>
        private void Awake()
        {
            if (boardCamera == null || card == null || reserve == null || status == null
                || cells == null || cells.Length != BoardSize * BoardSize || System.Array.Exists(cells, cell => cell == null))
            {
                Debug.LogError("BoardInteraction: не настроены камера, карта, интерфейс или 25 клеток.", this);
                enabled = false;
                return;
            }

            ReturnCard();
        }

        /// <summary>Обрабатывает указатель и возврат карты, если устройства ввода подключены.</summary>
        private void Update()
        {
            boardCamera.orthographicSize = Mathf.Max(3.55f, 4.65f / boardCamera.aspect);
            Mouse mouse = Mouse.current;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true || mouse?.rightButton.wasPressedThisFrame == true)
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

        /// <summary>Кладёт карту поверх клетки и показывает её координаты.</summary>
        /// <param name="index">Индекс клетки от ближнего ряда к дальнему, слева направо.</param>
        private void PlaceCard(int index)
        {
            var coordinates = new Vector2Int(index % BoardSize, index / BoardSize);
            OccupiedCell = coordinates;
            BoxCollider cell = cells[index];
            card.position = cell.bounds.center + Vector3.up * (cell.bounds.extents.y + 0.045f);
            status.text = $"Карта на поле · столбец {coordinates.x + 1}, ряд {coordinates.y + 1}";
        }

        /// <summary>Возвращает карту в исходную точку и освобождает занятую клетку.</summary>
        private void ReturnCard()
        {
            OccupiedCell = null;
            card.position = reserve.position;
            status.text = "Карта в резерве";
        }
    }
}
