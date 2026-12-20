using UnityEngine;

namespace ChangingCard.Menu.States
{
    /// <summary>
    /// Раздел главного меню (стол, выбор противника, колода, предмет, сброс, загрузка боя). Каждый раздел сам решает,
    /// что означает нажатие на объект стола и возврат, поэтому одно нажатие никогда не запускает несовместимые действия.
    /// </summary>
    public interface IMenuState
    {
        /// <summary>Подсказка внизу экрана.</summary>
        string Hint { get; }

        /// <summary>
        /// Вызывается при входе в раздел.
        /// </summary>
        void Enter();

        /// <summary>
        /// Вызывается при выходе из раздела.
        /// </summary>
        void Exit();

        /// <summary>
        /// Покадровое обновление раздела.
        /// </summary>
        /// <param name="deltaTime">Время кадра в секундах.</param>
        void Tick(float deltaTime);

        /// <summary>
        /// Нажатие на объект стола (null — на пустое место).
        /// </summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        void OnClicked(GameObject target);

        /// <summary>
        /// Возврат (правый клик или Esc).
        /// </summary>
        void OnBack();
    }
}
