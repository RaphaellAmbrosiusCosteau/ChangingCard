using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Боевая фаза: сначала срабатывают способности «перед ударом» атакующих карт (например, уход в открытую линию),
    /// затем все карты, имеющие право атаковать, бьют одновременно.
    /// Сначала рассчитываются все удары по состоянию поля до урона, затем урон применяется,
    /// и только после этого погибшие карты убираются, поэтому карта, погибшая от ответного удара,
    /// всё равно наносит свой удар. Уклонение спасает от одного удара и не мешает самой карте ударить.
    /// Урон, уклонение и гибель выполняет <see cref="BattleEngine"/>.
    /// </summary>
    internal static class CombatResolver
    {
        /// <summary>
        /// Один рассчитанный удар.
        /// </summary>
        private readonly struct Hit
        {
            /// <summary>Фиксирует атакующего, цель и рассчитанный урон для последующего применения удара.</summary>
            /// <param name="attacker">Карта, наносящая удар.</param>
            /// <param name="target">Объект, на который направлено действие.</param>
            /// <param name="damage">Величина наносимого урона.</param>
            public Hit(CardInstance attacker, CardInstance target, int damage)
            {
                Attacker = attacker;
                Target = target;
                Damage = damage;
            }

            public CardInstance Attacker { get; }

            public CardInstance Target { get; }

            public int Damage { get; }
        }

        /// <summary>
        /// Проводит боевую фазу текущего раунда.
        /// </summary>
        /// <param name="engine">Бой.</param>
        public static void Resolve(BattleEngine engine)
        {
            engine.Abilities.TriggerBeforeCombat();
            engine.RemoveDeadCards();

            var hits = new List<Hit>();
            CollectHits(engine, engine.Player, engine.Boss, hits);
            CollectHits(engine, engine.Boss, engine.Player, hits);
            if (hits.Count == 0)
            {
                engine.EmitInfo(BattleSide.Player, "В этом раунде никто не атакует");
                return;
            }

            foreach (Hit hit in hits)
            {
                engine.EmitAttack(hit.Attacker, hit.Target, hit.Damage);
            }

            foreach (Hit hit in hits)
            {
                engine.ResolveHit(hit.Attacker, hit.Target, hit.Damage);
            }

            engine.RemoveDeadCards();
        }

        /// <summary>
        /// Рассчитывает удары всех атакующих карт стороны.
        /// </summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="side">Сторона боя.</param>
        /// <param name="defender">Карта, защищающаяся от удара.</param>
        /// <param name="hits">Результаты рассчитанных ударов.</param>
        private static void CollectHits(BattleEngine engine, SideState side, SideState defender, List<Hit> hits)
        {
            foreach (CardInstance card in side.BoardCards)
            {
                if (!engine.CanAttackThisRound(card))
                {
                    continue;
                }

                CardInstance target = card.Has(CardAbility.Outflank) ? null : defender.GetLane(card.Lane);
                int attack = engine.GetAttack(card);
                int damage = attack;
                if (target == null && card.Has(CardAbility.OpenLaneStrike))
                {
                    damage += card.AbilityValue;
                }

                if (target != null && card.Has(CardAbility.GiantSlayer) && engine.GetAttack(target) + target.Health > attack + card.Health)
                {
                    damage += card.AbilityValue;
                }

                hits.Add(new Hit(card, target, damage));
            }
        }
    }
}
