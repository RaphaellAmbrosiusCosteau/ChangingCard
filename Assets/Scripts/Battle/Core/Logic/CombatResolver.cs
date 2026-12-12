using System.Collections.Generic;

namespace ChangingCard.Battle
{
    /// <summary>Сначала рассчитывает все удары по текущему полю, затем применяет их одновременно.</summary>
    internal static class CombatResolver
    {
        /// <summary>Проводит боевую фазу текущего раунда.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        public static void Resolve(BattleEngine engine)
        {
            var hits = new List<(CardInstance Attacker, CardInstance Target, int Damage)>();
            CollectHits(engine, engine.Player, engine.Boss, hits);
            CollectHits(engine, engine.Boss, engine.Player, hits);

            foreach (var hit in hits)
            {
                engine.EmitAttack(hit.Attacker, hit.Target, hit.Damage);
            }

            foreach (var hit in hits)
            {
                engine.ResolveHit(hit.Attacker, hit.Target, hit.Damage);
            }

            engine.RemoveDeadCards();
        }

        /// <summary>Рассчитывает удары по картам напротив или по герою свободной линии.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="side">Атакующая сторона.</param>
        /// <param name="defender">Защищающаяся сторона.</param>
        /// <param name="hits">Накопленные удары обеих сторон.</param>
        private static void CollectHits(BattleEngine engine, SideState side, SideState defender,
                                        List<(CardInstance Attacker, CardInstance Target, int Damage)> hits)
        {
            foreach (CardInstance card in side.BoardCards)
            {
                if (engine.CanAttackThisRound(card))
                {
                    hits.Add((card, defender.GetLane(card.Lane), card.BaseAttack));
                }
            }
        }
    }
}
