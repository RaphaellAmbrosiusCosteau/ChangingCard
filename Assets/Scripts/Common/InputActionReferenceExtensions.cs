using UnityEngine.InputSystem;

namespace ChangingCard.Common
{
    /// <summary>
    /// Безопасные операции над необязательными ссылками на действия ввода,
    /// общие для компонентов, которые читают ввод через InputActionReference.
    /// </summary>
    public static class InputActionReferenceExtensions
    {
        /// <summary>
        /// Включает действие, если оно назначено и ещё не включено другой системой.
        /// </summary>
        /// <param name="reference">Ссылка на действие ввода (может быть null).</param>
        /// <returns>True, если действие включил именно этот вызов.</returns>
        public static bool EnableIfNeeded(this InputActionReference reference)
        {
            InputAction action = reference != null ? reference.action : null;
            if (action == null || action.enabled)
            {
                return false;
            }

            action.Enable();
            return true;
        }

        /// <summary>
        /// Выключает действие, только если его ранее включил вызывающий компонент.
        /// </summary>
        /// <param name="reference">Ссылка на действие ввода (может быть null).</param>
        /// <param name="ownedByCaller">Было ли действие включено вызывающим компонентом.</param>
        public static void DisableIfOwned(this InputActionReference reference, bool ownedByCaller)
        {
            if (ownedByCaller && reference != null && reference.action != null)
            {
                reference.action.Disable();
            }
        }

        /// <summary>
        /// Проверяет, было ли действие нажато в текущем кадре.
        /// </summary>
        /// <param name="reference">Ссылка на действие ввода (может быть null).</param>
        /// <returns>True, если нажатие произошло в этом кадре.</returns>
        public static bool WasPressedThisFrame(this InputActionReference reference)
        {
            return reference != null && reference.action != null && reference.action.WasPressedThisFrame();
        }
    }
}
