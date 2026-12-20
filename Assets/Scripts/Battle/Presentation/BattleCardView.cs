using System.Globalization;
using TMPro;
using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>Показывает портрет и характеристики игрового экземпляра на физической карте.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleCardView : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int TextureId = Shader.PropertyToID("_BaseMap");
        private static readonly Color Ink = new Color(0.20f, 0.12f, 0.07f);
        private static readonly Color Parchment = new Color(0.95f, 0.88f, 0.70f);

        [SerializeField] private Renderer portraitRenderer;
        [SerializeField] private Renderer bandRenderer;
        [SerializeField] private Renderer costBadge;
        [SerializeField] private Renderer attackBadge;
        [SerializeField] private Renderer healthBadge;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private TMP_Text attackText;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Color costColor = new Color(0.20f, 0.28f, 0.45f);
        [SerializeField] private Color attackColor = new Color(0.55f, 0.16f, 0.12f);
        [SerializeField] private Color healthColor = new Color(0.20f, 0.40f, 0.18f);

        private MaterialPropertyBlock block;

        /// <summary>Экземпляр, показанный на карте.</summary>
        public CardInstance Card { get; private set; }

        /// <summary>Обновляет портрет и подписи по данным экземпляра.</summary>
        /// <param name="card">Экземпляр, который нужно показать.</param>
        public void Bind(CardInstance card)
        {
            Card = card;
            CardDefinition definition = card.Definition;
            block ??= new MaterialPropertyBlock();

            nameText.text = definition.DisplayName;
            statusText.text = definition.Role;
            costText.text = definition.Cost.ToString(CultureInfo.InvariantCulture);
            attackText.text = card.BaseAttack.ToString(CultureInfo.InvariantCulture);
            RefreshHealth();
            nameText.color = costText.color = attackText.color = healthText.color = Parchment;
            statusText.color = Ink;

            portraitRenderer.GetPropertyBlock(block);
            block.SetTexture(TextureId, definition.Portrait != null ? definition.Portrait : Texture2D.whiteTexture);
            portraitRenderer.SetPropertyBlock(block);

            ApplyTint(bandRenderer, new Color(0.34f, 0.35f, 0.38f));
            ApplyTint(costBadge, costColor);
            ApplyTint(attackBadge, attackColor);
            ApplyTint(healthBadge, healthColor);
        }

        /// <summary>Обновляет текущее здоровье карты после ударов.</summary>
        public void RefreshHealth()
        {
            healthText.text = Card.Health.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Задаёт оттенок отдельному элементу карты через свойства его рендерера.</summary>
        /// <param name="target">Рендерер плашки.</param>
        /// <param name="color">Оттенок плашки.</param>
        private void ApplyTint(Renderer target, Color color)
        {
            target.GetPropertyBlock(block);
            block.SetColor(ColorId, color);
            target.SetPropertyBlock(block);
        }
    }
}
