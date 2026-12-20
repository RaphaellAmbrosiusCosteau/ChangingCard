using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Трёхмерная часть экрана награды: затемняющий занавес перед камерой, тёплое свечение и веер карт набора
    /// между ними, которые по очереди вылетают снизу. Карты — те же <see cref="BattleCardView"/>, что и в бою.
    /// Занавес — экранное полотно в мире (а не на холсте поверх всего), поэтому карты видны перед ним.
    /// Объекты живут под камерой и уничтожаются в <see cref="Clear"/>.
    /// </summary>
    internal sealed class RewardCardShowcase
    {
        // Размеры карты префаба при масштабе 1, метры (как у BattleBoardView и стола коллекции меню).
        private const float CardLength = 0.105f;
        private const float CardWidth = 0.075f;
        private const float CanvasUnitsPerMeter = 1000f;

        private readonly BattleCardView cardPrefab;
        private readonly BattleIconSet icons;
        private readonly Camera viewCamera;
        private readonly List<BattleCardView> cards = new List<BattleCardView>();
        private readonly List<Vector3> targets = new List<Vector3>();
        private readonly List<Quaternion> rotations = new List<Quaternion>();

        private Transform root;
        private RectTransform curtain;
        private Image glow;
        private Texture2D glowTexture;
        private Sprite glowSprite;
        private Transform fan;
        private float cardScale;
        private float elapsed;
        private int revealed;

        /// <summary>
        /// Создаёт показ (пока пустой).
        /// </summary>
        /// <param name="cardPrefab">Префаб представления карты.</param>
        /// <param name="icons">Набор значков для интерфейса.</param>
        /// <param name="viewCamera">Камера, используемая для отображения.</param>
        public RewardCardShowcase(BattleCardView cardPrefab, BattleIconSet icons, Camera viewCamera)
        {
            this.cardPrefab = cardPrefab;
            this.icons = icons;
            this.viewCamera = viewCamera;
        }

        /// <summary>Все ли карты уже вылетели.</summary>
        public bool IsRevealed => revealed >= cards.Count;

        /// <summary>
        /// Строит занавес и раскладывает карты под экраном; они вылетают в веер по одной в <see cref="Tick"/>.
        /// </summary>
        /// <param name="shown">Карты для показа.</param>
        /// <param name="style">Расположение и цвета.</param>
        public void Show(IReadOnlyList<CardDefinition> shown, RewardShowcaseStyle style)
        {
            Clear();
            root = new GameObject("RewardShowcase").transform;
            root.SetParent(viewCamera.transform, false);
            BuildCurtain(style);

            float visibleHeight = VisibleHeight(style.CardsViewport.z);
            cardScale = style.CardHeight * visibleHeight / CardLength;
            fan = new GameObject("RewardCards").transform;
            fan.SetParent(root, false);
            fan.localPosition = viewCamera.transform.InverseTransformPoint(viewCamera.ViewportToWorldPoint(style.CardsViewport));

            float step = CardWidth * cardScale * style.CardStep;
            Vector3 start = new Vector3(0f, -visibleHeight * 0.75f, 0f);
            for (int i = 0; i < shown.Count; i++)
            {
                float offset = i - (shown.Count - 1) * 0.5f;
                targets.Add(new Vector3(offset * step, -Mathf.Abs(offset) * step * 0.08f, -i * 0.002f));
                rotations.Add(Quaternion.Euler(0f, 0f, -offset * style.FanAngle));

                BattleCardView view = Object.Instantiate(cardPrefab, fan);
                view.BindDefinition(shown[i], icons != null ? icons.For(shown[i]) : null);
                view.SnapTo(fan, start, Quaternion.identity, cardScale * 0.6f);
                view.SetInteractable(false);
                view.SetHighlight(BattleCardView.Highlight.Selected);

                // Карты висят перед камерой: их тени на столе за занавесом не нужны.
                foreach (Renderer part in view.GetComponentsInChildren<Renderer>(true))
                {
                    part.shadowCastingMode = ShadowCastingMode.Off;
                }

                cards.Add(view);
            }

            elapsed = 0f;
            revealed = 0;
        }

        /// <summary>
        /// Выпускает карты по очереди и пульсирует свечением.
        /// </summary>
        /// <param name="deltaTime">Прошедшее игровое время в секундах.</param>
        /// <param name="style">Параметры визуального оформления.</param>
        public void Tick(float deltaTime, RewardShowcaseStyle style)
        {
            if (root == null)
            {
                return;
            }

            elapsed += deltaTime;
            while (revealed < cards.Count && elapsed >= style.FirstCardDelay + revealed * style.RevealInterval)
            {
                cards[revealed].MoveTo(fan, targets[revealed], rotations[revealed], cardScale, true);
                revealed++;
            }

            Color color = style.GlowColor;
            float pulse = 0.85f + 0.15f * Mathf.Sin(elapsed * 2.2f);
            color.a *= Mathf.Clamp01(elapsed / 0.6f) * pulse;
            glow.color = color;
            FitCurtain(style.CurtainDistance);
        }

        /// <summary>
        /// Убирает занавес и карты.
        /// </summary>
        public void Clear()
        {
            cards.Clear();
            targets.Clear();
            rotations.Clear();
            if (root != null)
            {
                Object.Destroy(root.gameObject);
                root = null;
            }

            if (glowSprite != null)
            {
                Object.Destroy(glowSprite);
                glowSprite = null;
            }

            if (glowTexture != null)
            {
                Object.Destroy(glowTexture);
                glowTexture = null;
            }
        }

        /// <summary>Создаёт затемняющий фон показа награды.</summary>
        /// <param name="style">Параметры визуального оформления.</param>
        private void BuildCurtain(RewardShowcaseStyle style)
        {
            var canvasObject = new GameObject("RewardCurtain", typeof(RectTransform), typeof(Canvas));
            curtain = (RectTransform)canvasObject.transform;
            curtain.SetParent(root, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            curtain.localScale = Vector3.one / CanvasUnitsPerMeter;
            FitCurtain(style.CurtainDistance);

            var shade = new GameObject("Shade", typeof(RectTransform)).AddComponent<Image>();
            Stretch(shade.rectTransform);
            shade.color = style.CurtainColor;
            shade.raycastTarget = false;

            glowTexture = RadialTexture(128);
            glow = new GameObject("Glow", typeof(RectTransform)).AddComponent<Image>();
            glow.rectTransform.SetParent(curtain, false);
            glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(style.CardsViewport.x, style.CardsViewport.y);
            glowSprite = Sprite.Create(glowTexture, new Rect(0f, 0f, glowTexture.width, glowTexture.height), new Vector2(0.5f, 0.5f));
            glow.sprite = glowSprite;
            glow.raycastTarget = false;
            glow.color = Color.clear;

            // Свечение — эллипс за веером в плоскости занавеса: по высоте с запасом над картами, по ширине шире ряда.
            float height = style.CardHeight * 1.9f * VisibleHeight(style.CurtainDistance) * CanvasUnitsPerMeter;
            glow.rectTransform.sizeDelta = new Vector2(height * 1.8f, height);
        }

        /// <summary>Растягивает прямоугольник на всю площадь родителя.</summary>
        /// <param name="rect">Прямоугольник интерфейса.</param>
        private void Stretch(RectTransform rect)
        {
            rect.SetParent(curtain, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }

        /// <summary>
        /// Держит занавес во весь кадр при любом соотношении сторон.
        /// </summary>
        /// <param name="distance">Расстояние до точки или объекта.</param>
        private void FitCurtain(float distance)
        {
            float height = VisibleHeight(distance) * 1.2f;
            curtain.localPosition = new Vector3(0f, 0f, distance);
            curtain.localRotation = Quaternion.identity;
            curtain.sizeDelta = new Vector2(height * viewCamera.aspect, height) * CanvasUnitsPerMeter;
        }

        /// <summary>Определяет мировую высоту видимой области камеры на заданной дистанции.</summary>
        /// <param name="distance">Расстояние до точки или объекта.</param>
        private float VisibleHeight(float distance)
        {
            return 2f * distance * Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        /// <summary>Генерирует радиальную текстуру для затемнения показа награды.</summary>
        /// <param name="size">Размер создаваемого объекта.</param>
        private static Texture2D RadialTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "RewardGlow" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float falloff = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * falloff * falloff));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }

    /// <summary>
    /// Расположение и цвета трёхмерной части экрана награды (задаются в Inspector экрана награды).
    /// </summary>
    internal struct RewardShowcaseStyle
    {
        /// <summary>Центр веера: x, y — доля экрана, z — расстояние от камеры, метры.</summary>
        public Vector3 CardsViewport;

        /// <summary>Высота карты — доля высоты кадра.</summary>
        public float CardHeight;

        /// <summary>Шаг веера — доля ширины карты.</summary>
        public float CardStep;

        /// <summary>Наклон соседних карт веера, градусы.</summary>
        public float FanAngle;

        /// <summary>Задержка первой карты, секунды.</summary>
        public float FirstCardDelay;

        /// <summary>Пауза между картами, секунды.</summary>
        public float RevealInterval;

        /// <summary>Расстояние занавеса от камеры, метры (дальше карт).</summary>
        public float CurtainDistance;

        /// <summary>Цвет занавеса.</summary>
        public Color CurtainColor;

        /// <summary>Цвет свечения за картами.</summary>
        public Color GlowColor;
    }
}
