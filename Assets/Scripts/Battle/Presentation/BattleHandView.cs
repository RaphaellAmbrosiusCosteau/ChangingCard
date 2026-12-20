using System.Collections.Generic;
using ChangingCard.Common;
using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Рука игрока в бою: точка руки у камеры, подъём и опускание руки, «держатель» выбранной карты. В бою карты держат
    /// кисти персонажа (модель — дочерний объект точки руки): карты раскрыты компактным веером вокруг
    /// точки хвата, кисти видны только при поднятой руке и не мешают обзору стола.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleHandView : MonoBehaviour
    {
        [Header("Anchors")]
        [Tooltip("Точка руки (дочерний объект камеры); карты раскладываются относительно неё.")]
        [SerializeField] private Transform handAnchor;

        [Tooltip("Точка, где находится выбранная карта во время выбора линии (дочерний объект камеры).")]
        [SerializeField] private Transform heldCardAnchor;

        [Tooltip("Кисти, держащие карты (дочерний объект точки руки, без коллайдеров).")]
        [SerializeField] private GameObject handsModel;

        [Header("Hand pose (local to the anchor's parent)")]
        [SerializeField] private Vector3 raisedLocalPosition = new Vector3(0f, -0.08f, 0.36f);
        [SerializeField] private Vector3 raisedLocalEuler = new Vector3(-8f, 0f, 0f);
        [SerializeField] private Vector3 loweredLocalPosition = new Vector3(0f, -0.42f, 0.30f);
        [SerializeField] private Vector3 loweredLocalEuler = new Vector3(35f, 0f, 0f);
        [SerializeField, Min(0.01f)] private float poseSmoothTime = 0.08f;

        [Header("Fan layout")]
        [Tooltip("Расстояние от центра средней карты до точки хвата веера, метры.")]
        [SerializeField, Min(0.05f)] private float fanRadius = 0.42f;

        [Tooltip("Наклон между соседними картами в небольшой руке, градусы.")]
        [SerializeField, Min(0f)] private float fanAngleStep = 11f;

        [Tooltip("Наибольший разворот веера между крайними картами, градусы.")]
        [SerializeField, Min(0f)] private float maxFanAngle = 60f;

        [Tooltip("Сдвиг по глубине между соседними картами, метры.")]
        [SerializeField] private float depthStep = 0.0022f;

        [Tooltip("Насколько точка руки должна отойти от опущенного положения, чтобы кисти стали видны, метры.")]
        [SerializeField, Min(0f)] private float handsVisibleThreshold = 0.03f;

        private readonly List<BattleCardView> cards = new List<BattleCardView>();
        private Renderer[] handRenderers = new Renderer[0];
        private Vector3 anchorVelocity;
        private bool isRaised;
        private bool handsVisible = true;

        /// <summary>Карты в руке (включая удерживаемую до розыгрыша).</summary>
        public IReadOnlyList<BattleCardView> Cards => cards;

        /// <summary>Поднята ли рука.</summary>
        public bool IsRaised => isRaised;

        /// <summary>Точка удерживаемой карты.</summary>
        public Transform HeldCardAnchor => heldCardAnchor;

        /// <summary>
        /// Назначает точки руки и модель кистей (используется настройкой сцены).
        /// </summary>
        /// <param name="hand">Рука стороны или её представление.</param>
        /// <param name="held">Признак удержания или выбора объекта.</param>
        /// <param name="hands">Модели рук, используемые в сцене.</param>
        public void Configure(Transform hand, Transform held, GameObject hands)
        {
            handAnchor = hand;
            heldCardAnchor = held;
            handsModel = hands;
        }

        /// <summary>
        /// Добавляет карту в руку: она коротким перелётом встаёт на своё место в веере.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public void Add(BattleCardView card)
        {
            cards.Add(card);
            card.SetHoverAxis(Vector3.up);
            Layout(card);
            card.SetInteractable(isRaised);
        }

        /// <summary>
        /// Убирает карту из руки после розыгрыша; остальные перестраиваются.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public void Remove(BattleCardView card)
        {
            if (cards.Remove(card))
            {
                Layout(null);
            }
        }

        /// <summary>
        /// Переносит выбранную карту в держатель, оставляя её частью руки до розыгрыша.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public void Hold(BattleCardView card)
        {
            card.SetInteractable(false);
            card.MoveTo(heldCardAnchor, Vector3.zero, Quaternion.identity, 1f);
        }

        /// <summary>
        /// Возвращает удерживаемую карту на её место в веере.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public void Return(BattleCardView card)
        {
            int index = cards.IndexOf(card);
            if (index < 0)
            {
                return;
            }

            GetPose(index, out Vector3 position, out Quaternion rotation);
            card.MoveTo(handAnchor, position, rotation, 1f);
            card.SetInteractable(isRaised);
        }

        /// <summary>
        /// Поднимает руку и делает карты доступными для выбора.
        /// </summary>
        public void Raise()
        {
            isRaised = true;
            SetInteractable(true);
        }

        /// <summary>
        /// Опускает руку и запрещает выбор карт.
        /// </summary>
        public void Lower()
        {
            isRaised = false;
            SetInteractable(false);
        }

        /// <summary>
        /// Ставит руку в стартовое (опущенное) положение без анимации и собирает рендереры кистей.
        /// </summary>
        private void Start()
        {
            if (handAnchor != null)
            {
                handAnchor.localPosition = loweredLocalPosition;
                handAnchor.localRotation = Quaternion.Euler(loweredLocalEuler);
            }

            if (handsModel != null)
            {
                handRenderers = handsModel.GetComponentsInChildren<Renderer>(true);
            }

            SetHandsVisible(false);
        }

        /// <summary>
        /// Плавно ведёт точку руки к поднятому или опущенному положению; кисти видны, пока рука не опущена.
        /// </summary>
        private void Update()
        {
            if (handAnchor == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            Vector3 targetPosition = isRaised ? raisedLocalPosition : loweredLocalPosition;
            Quaternion targetRotation = Quaternion.Euler(isRaised ? raisedLocalEuler : loweredLocalEuler);
            handAnchor.localPosition = Vector3.SmoothDamp(handAnchor.localPosition, targetPosition, ref anchorVelocity, poseSmoothTime, Mathf.Infinity, deltaTime);
            handAnchor.localRotation = Quaternion.Slerp(handAnchor.localRotation, targetRotation, 1f - Mathf.Exp(-deltaTime / poseSmoothTime));
            SetHandsVisible(isRaised || Vector3.Distance(handAnchor.localPosition, loweredLocalPosition) > handsVisibleThreshold);
        }

        /// <summary>
        /// Перемещает карты руки (кроме удерживаемой) на их места в веере.
        /// </summary>
        /// <param name="drawn">Только что взятая карта — прилетает с небольшим акцентом.</param>
        private void Layout(BattleCardView drawn)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].transform.parent == heldCardAnchor)
                {
                    continue;
                }

                GetPose(i, out Vector3 position, out Quaternion rotation);
                cards[i].MoveTo(handAnchor, position, rotation, 1f, cards[i] == drawn);
            }
        }

        /// <summary>Возвращает положение и поворот карты в раскладке руки.</summary>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="rotation">Поворот размещаемого объекта.</param>
        private void GetPose(int index, out Vector3 position, out Quaternion rotation)
        {
            float step = cards.Count > 1 ? Mathf.Min(fanAngleStep, maxFanAngle / (cards.Count - 1)) : 0f;
            CardFanLayout.GetArcPose(index, cards.Count, fanRadius, step, depthStep, out position, out rotation);
        }

        /// <summary>Включает или выключает взаимодействие с картами руки.</summary>
        /// <param name="interactable">Признак доступности взаимодействия.</param>
        private void SetInteractable(bool interactable)
        {
            foreach (BattleCardView card in cards)
            {
                if (card.transform.parent != heldCardAnchor)
                {
                    card.SetInteractable(interactable);
                }
            }
        }

        /// <summary>Показывает или скрывает модели рук в сцене.</summary>
        /// <param name="visible">Признак видимости объекта.</param>
        private void SetHandsVisible(bool visible)
        {
            if (handsVisible == visible)
            {
                return;
            }

            handsVisible = visible;
            foreach (Renderer handRenderer in handRenderers)
            {
                if (handRenderer != null)
                {
                    handRenderer.enabled = visible;
                }
            }
        }
    }
}
