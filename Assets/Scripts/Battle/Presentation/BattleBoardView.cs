using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>Синхронизирует физические карты на двух рядах линий с состоянием боя.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleBoardView : MonoBehaviour
    {
        [SerializeField] private BattleCardView cardPrefab;
        [SerializeField] private BattleCardView reserveCard;
        [SerializeField] private BattleLaneView[] playerLanes;
        [SerializeField] private BattleLaneView[] bossLanes;
        [SerializeField, Min(0.1f)] private float tableCardScale = 8f;

        private BattleCardView[] playerCards;
        private BattleCardView[] bossCards;

        /// <summary>Проверяет, что сцена содержит упорядоченные ряды линий и представления карт.</summary>
        /// <param name="laneCount">Число линий одной стороны в правилах.</param>
        public bool HasValidSetup(int laneCount)
        {
            return cardPrefab != null && reserveCard != null
                && CheckLanes(playerLanes, BattleSide.Player, laneCount)
                && CheckLanes(bossLanes, BattleSide.Boss, laneCount);
        }

        /// <summary>Обновляет карты на поле обеих сторон.</summary>
        /// <param name="engine">Текущее состояние боя.</param>
        public void Sync(BattleEngine engine)
        {
            playerCards ??= new BattleCardView[playerLanes.Length];
            bossCards ??= new BattleCardView[bossLanes.Length];
            SyncSide(engine.Player, playerLanes, playerCards);
            SyncSide(engine.Boss, bossLanes, bossCards);
        }

        /// <summary>Показывает выбранную карту в резерве.</summary>
        /// <param name="card">Выбранная карта, null для пустого резерва.</param>
        public void ShowReserve(CardInstance card)
        {
            reserveCard.gameObject.SetActive(card != null);
            if (card != null && reserveCard.Card != card)
            {
                reserveCard.Bind(card);
            }
        }

        /// <summary>Проверяет порядок и принадлежность линий стороны.</summary>
        /// <param name="lanes">Представления линий стороны.</param>
        /// <param name="side">Ожидаемая сторона.</param>
        /// <param name="laneCount">Число линий по правилам.</param>
        private static bool CheckLanes(BattleLaneView[] lanes, BattleSide side, int laneCount)
        {
            if (lanes == null || lanes.Length != laneCount)
            {
                return false;
            }

            for (int i = 0; i < lanes.Length; i++)
            {
                if (lanes[i] == null || lanes[i].Side != side || lanes[i].LaneIndex != i)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Добавляет, обновляет и убирает визуальные карты указанного ряда.</summary>
        /// <param name="side">Состояние стороны боя.</param>
        /// <param name="lanes">Представления её линий.</param>
        /// <param name="views">Представления размещённых карт по линиям.</param>
        private void SyncSide(SideState side, BattleLaneView[] lanes, BattleCardView[] views)
        {
            for (int i = 0; i < lanes.Length; i++)
            {
                CardInstance card = side.GetLane(i);
                BattleCardView view = views[i];
                if (card == null)
                {
                    if (view != null)
                    {
                        view.gameObject.SetActive(false);
                        Destroy(view.gameObject);
                        views[i] = null;
                    }

                    continue;
                }

                if (view == null)
                {
                    view = Instantiate(cardPrefab, lanes[i].CardPosition, Quaternion.Euler(90f, 0f, 0f), transform);
                    view.transform.localScale = Vector3.one * tableCardScale;
                    view.GetComponent<BoxCollider>().enabled = false;
                    views[i] = view;
                }

                if (view.Card != card)
                {
                    view.Bind(card);
                }
                else
                {
                    view.RefreshHealth();
                }
            }
        }
    }
}
