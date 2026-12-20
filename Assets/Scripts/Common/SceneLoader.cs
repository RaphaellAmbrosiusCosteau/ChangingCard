using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChangingCard.Common
{
    /// <summary>
    /// Загружает сцену из Build Settings; не допускает повторного запуска загрузки.
    /// Используется меню для перехода в локации и окном паузы для возврата в меню.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneLoader : MonoBehaviour
    {
        private bool isLoading;

        /// <summary>Идёт ли уже загрузка сцены.</summary>
        public bool IsLoading => isLoading;

        /// <summary>
        /// Проверяет, можно ли загрузить сцену с таким именем в текущей сборке.
        /// </summary>
        /// <param name="sceneName">Имя сцены из Build Settings.</param>
        /// <returns>True, если сцена есть в списке сборки.</returns>
        public bool CanLoad(string sceneName)
        {
            return !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);
        }

        /// <summary>
        /// Начинает асинхронную загрузку сцены, если она доступна и загрузка ещё не идёт.
        /// </summary>
        /// <param name="sceneName">Имя сцены из Build Settings.</param>
        /// <returns>True, если загрузка запущена.</returns>
        public bool TryLoad(string sceneName)
        {
            if (isLoading)
            {
                return false;
            }

            if (!CanLoad(sceneName))
            {
                Debug.LogError($"{nameof(SceneLoader)}: scene '{sceneName}' is not in Build Settings.", this);
                return false;
            }

            isLoading = true;
            SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            return true;
        }
    }
}
