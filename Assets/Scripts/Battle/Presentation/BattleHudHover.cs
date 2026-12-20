using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Сообщает о наведении указателя на элемент интерфейса боя: по нему <see cref="BattleHud"/>
    /// подсвечивает кнопку и временно показывает короткое пояснение. Сам ничего не рисует.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleHudHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>Указатель вошёл на элемент (true) или покинул его (false).</summary>
        public event Action<bool> HoverChanged;

        /// <summary>Находится ли указатель над элементом.</summary>
        public bool IsHovered { get; private set; }

        /// <inheritdoc />
        public void OnPointerEnter(PointerEventData eventData)
        {
            SetHovered(true);
        }

        /// <inheritdoc />
        public void OnPointerExit(PointerEventData eventData)
        {
            SetHovered(false);
        }

        /// <summary>
        /// Скрытый элемент не может оставаться «под указателем».
        /// </summary>
        private void OnDisable()
        {
            SetHovered(false);
        }

        /// <summary>Применяет состояние наведения к указанному объекту.</summary>
        /// <param name="hovered">Признак наведения указателя.</param>
        private void SetHovered(bool hovered)
        {
            if (IsHovered == hovered)
            {
                return;
            }

            IsHovered = hovered;
            HoverChanged?.Invoke(hovered);
        }
    }
}
