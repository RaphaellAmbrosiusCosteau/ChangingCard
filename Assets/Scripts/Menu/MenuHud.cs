using ChangingCard.Battle.Presentation;
using ChangingCard.Menu.Deck;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChangingCard.Menu
{
    /// <summary>
    /// Надписи поверх стола главного меню в стиле интерфейса боя (<see cref="HudKit"/>): короткая подсказка снизу,
    /// временные сообщения, разделы выбора (<see cref="ChoicePanel"/>) и экран колоды (<see cref="DeckBuilderPanel"/>).
    /// Пункт «О проекте» открывает модальное окно. Интерфейс строится при запуске; цвета настраиваются в Inspector.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuHud : MonoBehaviour
    {
        [Header("Style")]
        [SerializeField] private Font font;
        [SerializeField] private Color borderColor = new Color(0.66f, 0.48f, 0.22f, 1f);
        [SerializeField] private Color textColor = new Color(0.93f, 0.84f, 0.64f, 1f);
        [SerializeField] private Color mutedTextColor = new Color(0.70f, 0.62f, 0.50f, 1f);
        [SerializeField] private Color hoverTextColor = new Color(1f, 0.95f, 0.80f, 1f);
        [SerializeField] private Color errorColor = new Color(1f, 0.55f, 0.45f, 1f);
        [SerializeField] private Color textShadowColor = new Color(0f, 0f, 0f, 0.75f);
        [Tooltip("Опорное разрешение: чем больше, тем компактнее надписи относительно стола.")]
        [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [SerializeField, Min(0.1f)] private float toastDuration = 2.8f;

        private HudKit kit;
        private Text hintText;
        private Button aboutButton;
        private ProjectInfoWindow projectInfo;
        private Text toastText;
        private float toastRemaining;

        /// <summary>Находится ли указатель над кнопкой или надписью, ловящей нажатия.</summary>
        public bool IsPointerOverUi => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// <summary>Разделы выбора (противник, предмет, сброс).</summary>
        internal ChoicePanel Choice { get; private set; }

        /// <summary>Экран колоды.</summary>
        internal DeckBuilderPanel Deck { get; private set; }

        /// <summary>Текст последнего сообщения (для проверки).</summary>
        public string LastToast { get; private set; } = string.Empty;

        /// <summary>
        /// Короткая подсказка внизу экрана.
        /// </summary>
        /// <param name="hint">Краткая подсказка для пользователя.</param>
        public void SetHint(string hint)
        {
            hintText.text = hint;
        }

        /// <summary>
        /// Временное сообщение над подсказкой; ошибка выделена цветом.
        /// </summary>
        /// <param name="message">Текст сообщения.</param>
        /// <param name="isError">Признак сообщения об ошибке.</param>
        public void ShowToast(string message, bool isError)
        {
            LastToast = message;
            toastText.text = message;
            toastText.color = isError ? errorColor : textColor;
            toastRemaining = toastDuration;
        }

        /// <summary>Сообщает контроллеру о запросе открыть сведения о проекте.</summary>
        internal event System.Action AboutRequested;

        /// <summary>Показывает пункт меню на главном столе.</summary>
        /// <param name="visible">Видимость пункта меню.</param>
        internal void ShowAboutButton(bool visible)
        {
            aboutButton.gameObject.SetActive(visible);
        }

        /// <summary>Открывает окно сведений поверх стола.</summary>
        /// <param name="close">Действие возврата к главному столу.</param>
        internal void OpenProjectInfo(System.Action close)
        {
            projectInfo.Show(close);
        }

        /// <summary>Закрывает окно сведений.</summary>
        internal void CloseProjectInfo()
        {
            projectInfo.Hide();
        }

        /// <summary>Создаёт холст, разделы меню и служебные надписи.</summary>
        private void Awake()
        {
            kit = new HudKit(font, borderColor, textColor, mutedTextColor, hoverTextColor, errorColor, textShadowColor);
            HudKit.SetupCanvas(gameObject, referenceResolution, 10);
            var root = (RectTransform)transform;

            Choice = new ChoicePanel(kit, root);
            Deck = new DeckBuilderPanel(kit, root);

            Vector2 bottom = new Vector2(0.5f, 0f);
            hintText = kit.Label(root, "Hint", 18, TextAnchor.MiddleCenter, FontStyle.Italic, new Vector2(0f, 26f), new Vector2(900f, 30f), bottom, bottom);
            hintText.color = mutedTextColor;
            toastText = kit.Label(root, "Toast", 22, TextAnchor.MiddleCenter, FontStyle.Normal, new Vector2(0f, 112f), new Vector2(1000f, 60f), bottom, bottom);
            toastText.text = string.Empty;

            Vector2 topRight = Vector2.one;
            HudButton entry = kit.TextButton(root, "AboutProject", topRight, topRight,
                                            new Vector2(-32f, -24f), new Vector2(184f, 48f),
                                            22, TextAnchor.MiddleCenter, true, () => AboutRequested?.Invoke());
            entry.Label.text = "О проекте";
            aboutButton = entry.Button;
            ShowAboutButton(false);
            projectInfo = new ProjectInfoWindow(kit, root);
        }

        /// <summary>Снижает непрозрачность временного сообщения по мере завершения показа.</summary>
        private void Update()
        {
            if (toastRemaining <= 0f)
            {
                return;
            }

            toastRemaining -= Time.deltaTime;
            Color color = toastText.color;
            color.a = Mathf.Clamp01(toastRemaining / 0.4f);
            toastText.color = color;
        }
    }
}
