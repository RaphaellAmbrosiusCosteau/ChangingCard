using TMPro;
using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Колода добора игрока на столе (существующая зона DeckZone): стопка рубашек, высота которой
    /// показывает число оставшихся карт, и подпись с названием, остатком колоды и размером сброса.
    /// Только показывает: карты раздаются автоматически, нажатие на колоду ничего не делает.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleDeckView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Карты-рубашки стопки снизу вверх; видимы столько, сколько осталось карт (с ограничением).")]
        [SerializeField] private Renderer[] stackCards = new Renderer[0];

        [Tooltip("Подпись колоды.")]
        [SerializeField] private TMP_Text label;

        [Tooltip("Рендерер зоны, подсвечиваемый, пока в колоде есть карты.")]
        [SerializeField] private Renderer zoneRenderer;

        [Tooltip("Точка, откуда вылетают взятые карты.")]
        [SerializeField] private Transform spawnPoint;

        [Tooltip("Сколько карт колоды приходится на одну видимую рубашку.")]
        [SerializeField, Min(1)] private int cardsPerStackCard = 2;

        private MaterialPropertyBlock block;
        private Color baseColor = Color.white;

        /// <summary>Точка появления взятой карты.</summary>
        public Transform SpawnPoint => spawnPoint != null ? spawnPoint : transform;

        /// <summary>
        /// Назначает параметры колоды (используется настройкой сцены).
        /// </summary>
        /// <param name="stack">Визуальная модель стопки карт.</param>
        /// <param name="newLabel">Новая подпись элемента.</param>
        /// <param name="zone">Игровая зона, которой назначается представление.</param>
        /// <param name="spawn">Точка появления объекта.</param>
        public void Configure(Renderer[] stack, TMP_Text newLabel, Renderer zone, Transform spawn)
        {
            stackCards = stack;
            label = newLabel;
            zoneRenderer = zone;
            spawnPoint = spawn;
        }

        /// <summary>
        /// Обновляет стопку и подпись.
        /// </summary>
        /// <param name="title">Название колоды.</param>
        /// <param name="faction">Фракция (цвет подсветки).</param>
        /// <param name="count">Карт в колоде.</param>
        /// <param name="discardCount">Карт в сбросе.</param>
        public void Show(string title, Faction faction, int count, int discardCount)
        {
            bool hasCards = count > 0;
            int visible = Mathf.Min(stackCards.Length, Mathf.CeilToInt(count / (float)cardsPerStackCard));
            for (int i = 0; i < stackCards.Length; i++)
            {
                if (stackCards[i] != null)
                {
                    stackCards[i].enabled = i < visible;
                }
            }

            if (label != null)
            {
                string remaining = hasCards ? $"{count} в колоде" : "колода пуста";
                label.text = $"{title}\n{remaining} · сброс {discardCount}";
                label.color = hasCards ? BattleVisuals.Parchment : new Color(0.6f, 0.55f, 0.48f, 1f);
            }

            if (zoneRenderer != null)
            {
                Color tint = hasCards ? Color.Lerp(baseColor, BattleVisuals.FactionColor(faction), 0.55f) : baseColor * 0.7f;
                tint.a = 1f;
                zoneRenderer.GetPropertyBlock(block);
                block.SetColor(BaseColorId, tint);
                zoneRenderer.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// Запоминает исходный цвет зоны.
        /// </summary>
        private void Awake()
        {
            block = new MaterialPropertyBlock();
            if (zoneRenderer != null && zoneRenderer.sharedMaterial != null && zoneRenderer.sharedMaterial.HasProperty(BaseColorId))
            {
                baseColor = zoneRenderer.sharedMaterial.GetColor(BaseColorId);
            }
        }
    }
}
