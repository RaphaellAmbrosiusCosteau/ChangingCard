using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace ChangingCard.Battle.Tests
{
    /// <summary>
    /// Проверки настоящих ассетов боя: стартовая колода игрока — смешанная из двух стартовых фракций, идентификаторы босса
    /// и предметов, по которым сохраняется прогресс, не изменились; у карт уникальные постоянные Id, реестр полон,
    /// колоды ссылаются только на карты реестра, начальная коллекция — все карты лесных существ и воинов,
    /// а карты прежних фракций выведены из актуального контента и перечислены в таблице замен реестра.
    /// </summary>
    public sealed class BattleDataAssetsTests
    {
        private const string DataRoot = "Assets/Battle/Data";

        /// <summary>Назначенные идентификаторы карт. Они хранятся в сохранениях и не должны меняться.</summary>
        private static readonly Dictionary<string, string> ExpectedCardIds = new Dictionary<string, string>
        {
            { "FR_Drowned", "fr_drowned" }, { "FR_BogDweller", "fr_bog_dweller" }, { "FR_Rusalka", "fr_rusalka" }, { "FR_Kikimora", "fr_kikimora" },
            { "FR_Witch", "fr_witch" }, { "FR_Leshy", "fr_leshy" }, { "FR_Herbalist", "fr_herbalist" }, { "FR_Navka", "fr_navka" },
            { "FR_Werewolf", "fr_werewolf" }, { "FR_Vodyanoy", "fr_vodyanoy" },
            { "WR_Recruit", "wr_recruit" }, { "WR_Mercenary", "wr_mercenary" }, { "WR_Spearman", "wr_spearman" }, { "WR_Archer", "wr_archer" },
            { "WR_Swordsman", "wr_swordsman" }, { "WR_Shieldbearer", "wr_shieldbearer" }, { "WR_Robber", "wr_robber" },
            { "WR_StandardBearer", "wr_standard_bearer" }, { "WR_ManAtArms", "wr_man_at_arms" }, { "WR_FallenKnight", "wr_fallen_knight" },
            { "SL_Drunkard", "sl_drunkard" }, { "SL_Barmaid", "sl_barmaid" }, { "SL_Cardsharp", "sl_cardsharp" },
            { "SL_Bouncer", "sl_bouncer" }, { "SL_Gunslinger", "sl_gunslinger" }, { "SL_Brute", "sl_brute" }
        };

        /// <summary>Id карт прежних фракций: в сохранениях игроков они есть, в актуальном контенте их быть не должно.</summary>
        private static readonly string[] RetiredCardIds =
        {
            "it_intern", "it_developer", "it_tester", "it_sysadmin", "it_engineer", "it_teamlead",
            "bg_ilya_muromets", "bg_dobrynya_nikitich", "bg_alyosha_popovich", "bg_ratibor", "bg_svetozar", "bg_mikula_selyaninovich",
            "tt_aidar", "tt_bulat", "tt_rustam", "tt_kamil", "tt_zarina", "tt_tagir"
        };

        [Test]
        public void Config_StarterPlayerDeck_MixesBothStarterFactions()
        {
            var config = LoadConfig();
            Assert.IsNotNull(config);
            Assert.IsNotNull(config.PlayerDeck, "Колода игрока назначена");
            Assert.AreEqual($"{DataRoot}/Decks/Deck_Starter.asset", AssetDatabase.GetAssetPath(config.PlayerDeck));
            List<CardDefinition> cards = config.PlayerDeck.ExpandCards().ToList();
            Assert.AreEqual(18, cards.Count);
            Assert.IsTrue(cards.Any(card => card.Faction == Faction.ForestCreatures), "В стартовой колоде есть лесные существа");
            Assert.IsTrue(cards.Any(card => card.Faction == Faction.Warriors), "…и воины");
            Assert.AreEqual(12, config.Boss.Deck.ExpandCards().Count);
            Assert.AreEqual(5, config.ConsumablePool.Count(item => item != null));
        }

        [Test]
        public void SaveIdentifiers_OfBossAndItems_AreUnchanged()
        {
            var config = LoadConfig();
            Assert.AreEqual("saloon_owner", config.Boss.Id);
            Assert.AreEqual("saloon_cover", config.Boss.RewardItem.Id);
            Assert.AreEqual("whetstone", config.DefaultActiveItem.Id);
            CollectionAssert.AreEquivalent(new[] { "whetstone", "saloon_cover" }, config.ActiveItems.Select(item => item.Id).ToArray());
            Assert.AreEqual(config.Boss.RewardItem, config.FindActiveItem("saloon_cover"));
        }

        [Test]
        public void FactionDecks_HoldEveryCardOfTheirFaction_RetiredDecksAreGone()
        {
            foreach ((string deck, Faction faction) in new[] { ("Deck_ForestCreatures", Faction.ForestCreatures), ("Deck_Warriors", Faction.Warriors) })
            {
                var asset = AssetDatabase.LoadAssetAtPath<DeckDefinition>($"{DataRoot}/Decks/{deck}.asset");
                Assert.IsNotNull(asset, deck);
                Assert.AreEqual(20, asset.ExpandCards().Count, deck);
                Assert.AreEqual(asset.Faction, faction);
                CollectionAssert.AreEquivalent(AllAssets<CardDefinition>().Where(card => card.Faction == faction), asset.Entries.Select(entry => entry.Card), deck);
            }

            Assert.AreEqual(12, AssetDatabase.LoadAssetAtPath<DeckDefinition>($"{DataRoot}/Decks/Deck_Saloon.asset").ExpandCards().Count);
            foreach (string deck in new[] { "Deck_ItSpecialists", "Deck_Bogatyrs", "Deck_Tatars" })
            {
                Assert.IsNull(AssetDatabase.LoadAssetAtPath<DeckDefinition>($"{DataRoot}/Decks/{deck}.asset"), $"{deck} выведена из игры");
            }
        }

        [Test]
        public void StarterFactions_AreDistinct_WithSimpleAndAbilityCards_AndVariedStats()
        {
            List<CardDefinition> cards = AllAssets<CardDefinition>();
            foreach (Faction faction in new[] { Faction.ForestCreatures, Faction.Warriors })
            {
                List<CardDefinition> own = cards.Where(card => card.Faction == faction).ToList();
                Assert.That(own.Count, Is.InRange(8, 10), $"{faction}: 8–10 карт");
                Assert.GreaterOrEqual(own.Count(card => !card.HasAbilities), 2, $"{faction}: есть простые существа без способностей");
                Assert.GreaterOrEqual(own.Select(card => card.Cost).Distinct().Count(), 4, $"{faction}: разная стоимость");
                Assert.GreaterOrEqual(own.Select(card => (card.Attack, card.Health)).Distinct().Count(), own.Count - 2, $"{faction}: разные характеристики");
                foreach (CardDefinition card in own)
                {
                    Assert.IsNotEmpty(card.DisplayName, card.name);
                    Assert.IsNotEmpty(card.Role, card.name);
                    Assert.IsNotNull(card.Portrait, $"{card.name}: есть изображение");
                }
            }

            // Фракции различаются механиками, а не только названиями.
            List<CardDefinition> forest = cards.Where(card => card.Faction == Faction.ForestCreatures).ToList();
            List<CardDefinition> warriors = cards.Where(card => card.Faction == Faction.Warriors).ToList();
            Assert.IsTrue(forest.Any(card => card.ExtraAbilities.Any(spec => spec.Effect == AbilityEffectType.SetLaneTrap)), "Лес: ловушки");
            Assert.IsTrue(forest.Any(card => card.ExtraAbilities.Any(spec => spec.Effect == AbilityEffectType.ReturnFromDiscard)), "Лес: возврат из сброса");
            Assert.IsTrue(forest.Any(card => card.ExtraAbilities.Any(spec => spec.Trigger == AbilityTrigger.RoundEnd && spec.Effect == AbilityEffectType.DamageCard)), "Лес: урон со временем");
            Assert.IsTrue(warriors.Any(card => card.Ability == CardAbility.GuardNeighbors), "Воины: защита соседей");
            Assert.IsTrue(warriors.Any(card => card.Ability == CardAbility.AllyAttackAura), "Воины: усиление соседей");
            Assert.IsTrue(warriors.Any(card => card.ExtraAbilities.Any(spec => spec.Trigger == AbilityTrigger.OnDamaged && spec.Target == AbilityTarget.Source)), "Воины: контратака");
            Assert.IsFalse(forest.Any(card => card.Ability == CardAbility.Armor || card.Ability == CardAbility.GuardNeighbors), "У леса нет брони и защиты соседей");
            Assert.IsFalse(warriors.Any(card => card.Ability == CardAbility.Regeneration || card.ExtraAbilities.Any(spec => spec.Effect == AbilityEffectType.Heal)),
                           "У воинов нет лечения");
        }

        [Test]
        public void DefensiveAbilities_AreRare_SoNoCombinationMakesThePlayerUntouchable()
        {
            List<CardDefinition> cards = AllAssets<CardDefinition>().Where(card => card.Faction == Faction.ForestCreatures || card.Faction == Faction.Warriors).ToList();
            Assert.AreEqual(1, cards.Count(card => card.Ability == CardAbility.GuardNeighbors), "Одна карта защиты соседей");
            Assert.AreEqual(1, cards.Count(card => card.Ability == CardAbility.Armor), "Одна карта с бронёй");
            Assert.AreEqual(0, cards.Count(card => card.Ability == CardAbility.Regeneration), "Без регенерации себя");
            foreach (CardDefinition card in cards)
            {
                int reduction = card.Ability == CardAbility.Armor || card.Ability == CardAbility.GuardNeighbors ? card.AbilityValue : 0;
                Assert.LessOrEqual(reduction, 1, $"{card.name}: снижение урона не больше 1");
                foreach (CardAbilitySpec spec in card.ExtraAbilities)
                {
                    Assert.AreNotEqual(AbilityEffectType.Shield, spec.Effect, $"{card.name}: без постоянных щитов");
                    Assert.AreNotEqual(AbilityEffectType.Evade, spec.Effect, $"{card.name}: без уклонений");
                    if (spec.Effect == AbilityEffectType.Heal)
                    {
                        Assert.LessOrEqual(spec.Amount, 1, $"{card.name}: лечение не больше 1 за раунд");
                    }
                }
            }
        }

        [Test]
        public void RetiredCards_AreNotInCurrentContent_AndMapToCurrentCards()
        {
            BattleConfig config = LoadConfig();
            CardRegistry registry = config.CardCatalog.CreateRegistry();
            IReadOnlyList<RetiredCardId> retired = config.CardCatalog.RetiredCards;
            CollectionAssert.AreEquivalent(RetiredCardIds, retired.Select(entry => entry.OldId), "Все прежние Id перечислены в таблице замен");
            Assert.AreEqual(retired.Count, retired.Select(entry => entry.ReplacementId).Distinct().Count(), "У каждой прежней карты своя замена — колода не теряет размер");

            foreach (RetiredCardId entry in retired)
            {
                Assert.IsFalse(registry.Contains(entry.OldId), $"{entry.OldId} нет в реестре");
                Assert.IsTrue(registry.Contains(entry.ReplacementId), $"{entry.OldId} → {entry.ReplacementId}: замена существует");
            }

            foreach (CardDefinition card in AllAssets<CardDefinition>())
            {
                CollectionAssert.DoesNotContain(RetiredCardIds, card.Id, $"{card.name}: прежний Id не переиспользован");
                Assert.IsFalse(card.Faction == Faction.ItSpecialists || card.Faction == Faction.Bogatyrs || card.Faction == Faction.Tatars, $"{card.name}: карта прежней фракции");
            }

            foreach (DeckDefinition deck in AllAssets<DeckDefinition>())
            {
                foreach (DeckDefinition.Entry entry in deck.Entries)
                {
                    CollectionAssert.DoesNotContain(RetiredCardIds, entry.Card.Id, $"{deck.name}: ссылка на выведенную карту");
                }
            }

            foreach (CardSetDefinition set in config.CardSets)
            {
                foreach (CardDefinition card in set.Cards)
                {
                    CollectionAssert.DoesNotContain(RetiredCardIds, card.Id, $"{set.name}: ссылка на выведенную карту");
                }
            }

            Assert.IsFalse(AssetDatabase.IsValidFolder($"{DataRoot}/Cards/ItSpecialists") || AssetDatabase.IsValidFolder($"{DataRoot}/Cards/Bogatyrs")
                           || AssetDatabase.IsValidFolder($"{DataRoot}/Cards/Tatars"), "Папки карт прежних фракций удалены");
        }

        [Test]
        public void AllCardAssets_AbilitiesAreExecutableAndDescribed()
        {
            foreach (CardDefinition card in AllAssets<CardDefinition>())
            {
                Assert.AreEqual(card.Ability != CardAbility.None || card.ExtraAbilities.Count > 0, card.HasAbilities, card.name);
                if (card.HasAbilities)
                {
                    Assert.IsNotEmpty(card.AbilityText, $"{card.name}: у способности есть описание");
                    Assert.IsNotEmpty(card.ShortAbilityText, card.name);
                }

                int playChoices = 0;
                foreach (CardAbilitySpec spec in card.Abilities)
                {
                    Assert.IsNotNull(AbilityEffects.Get(spec.Effect), $"{card.name}: эффект {spec.Effect} выполняется");
                    if (spec.Trigger == AbilityTrigger.OnPlay && spec.ChoiceKind != AbilityChoiceKind.None)
                    {
                        playChoices++;
                    }

                    if (spec.Effect == AbilityEffectType.SetLaneTrap)
                    {
                        Assert.IsNotNull(AbilityEffects.GetCardEffect(spec.TrapEffect), $"{card.name}: ловушка применяет эффект к карте");
                    }
                }

                Assert.LessOrEqual(playChoices, 1, $"{card.name}: при розыгрыше игрок выбирает не больше одной цели");
            }
        }

        [Test]
        public void AllCardAssets_HaveUniqueStableIds()
        {
            List<CardDefinition> cards = AllAssets<CardDefinition>();
            CardIdReport report = CardIdReport.Inspect(cards);

            Assert.IsTrue(report.IsValid, report.Describe(AssetDatabase.GetAssetPath));
            Assert.AreEqual(ExpectedCardIds.Count, cards.Count);
            foreach (CardDefinition card in cards)
            {
                Assert.IsTrue(ExpectedCardIds.TryGetValue(card.name, out string expected), $"Новая карта {card.name}: добавьте её Id в этот тест");
                Assert.AreEqual(expected, card.Id, card.name);
            }
        }

        [Test]
        public void Catalog_ContainsEveryCardAsset_AndResolvesEveryId()
        {
            CardCatalog catalog = LoadConfig().CardCatalog;
            Assert.IsNotNull(catalog, "Настройка ссылается на реестр карт");
            Assert.AreEqual($"{DataRoot}/CardCatalog.asset", AssetDatabase.GetAssetPath(catalog));
            Assert.AreEqual(0, catalog.Cards.Count(card => card == null), "В реестре нет пустых ссылок");

            CardRegistry registry = catalog.CreateRegistry();
            Assert.IsTrue(registry.Report.IsValid, registry.Report.Describe(AssetDatabase.GetAssetPath));
            foreach (CardDefinition card in AllAssets<CardDefinition>())
            {
                Assert.AreSame(card, registry.Find(card.Id), AssetDatabase.GetAssetPath(card));
            }
        }

        [Test]
        public void AllDecks_ReferenceOnlyCardsFromCatalog()
        {
            BattleConfig config = LoadConfig();
            CardRegistry registry = config.CardCatalog.CreateRegistry();
            List<DeckDefinition> decks = AllAssets<DeckDefinition>();
            Assert.AreEqual(4, decks.Count, "Две колоды фракций, стартовая колода игрока и колода босса");
            CollectionAssert.Contains(decks, config.Boss.Deck);
            foreach (DeckDefinition deck in decks)
            {
                foreach (DeckDefinition.Entry entry in deck.Entries)
                {
                    Assert.IsNotNull(entry?.Card, $"{deck.name}: пустая строка");
                    Assert.AreSame(entry.Card, registry.Find(entry.Card.Id), $"{deck.name}: {entry.Card.name}");
                }

                CollectionAssert.AreEqual(deck.ExpandCards(), DeckList.FromDefinition(deck).ExpandCards(registry), deck.name);
            }
        }

        [Test]
        public void StarterCollection_IsEveryCardOfBothStarterFactions_WithoutBossCards()
        {
            BattleConfig config = LoadConfig();
            CollectionAssert.AreEqual(new[] { "Deck_ForestCreatures", "Deck_Warriors" }, config.StarterDecks.Select(deck => deck.name));

            CardCollection collection = CardCollection.FromDecks(config.StarterDecks);

            Assert.AreEqual(20, collection.Count);
            CollectionAssert.AreEquivalent(AllAssets<CardDefinition>().Where(card => card.Faction == Faction.ForestCreatures || card.Faction == Faction.Warriors).Select(card => card.Id),
                                           collection.Ids, "Все стартовые карты обеих фракций открыты сразу");
            foreach (DeckDefinition.Entry entry in config.Boss.Deck.Entries)
            {
                Assert.IsFalse(collection.Contains(entry.Card.Id), $"Карта босса {entry.Card.Id} не выдаётся сразу");
            }

            foreach (DeckDefinition.Entry entry in config.PlayerDeck.Entries)
            {
                Assert.IsTrue(collection.Contains(entry.Card.Id), entry.Card.Id);
            }
        }

        [Test]
        public void StarterDecks_AreValidPersonalDecks_UnderConfiguredRules()
        {
            BattleConfig config = LoadConfig();
            var validator = new DeckValidator(config.DeckRules, config.CardCatalog.CreateRegistry());
            CardCollection collection = CardCollection.FromDecks(config.StarterDecks);
            foreach (DeckDefinition deck in config.StarterDecks)
            {
                DeckValidationResult result = validator.Validate(DeckList.FromDefinition(deck), collection);
                Assert.IsTrue(result.IsValid, $"{deck.name}: {string.Join("; ", result.Issues.Select(issue => issue.Message))}");
            }

            ProgressDefaults defaults = ProgressDefaults.FromConfig(config);
            Assert.IsTrue(defaults.IsUsable);
            Assert.AreEqual(18, defaults.Deck.TotalCards);
            Assert.IsTrue(validator.Validate(defaults.Deck, collection).IsValid, "Стартовая колода игрока проходит проверку");
            Assert.AreEqual(2, defaults.Deck.CountOf("fr_drowned"));
            Assert.AreEqual(2, defaults.Deck.CountOf("wr_recruit"));
            Assert.AreEqual(18, defaults.RetiredCards.Count, "Таблица замен попадает в перенос сохранений");
        }

        [Test]
        public void DeckRules_AreTwelveToTwentyCards_TwoCopies()
        {
            DeckRules rules = LoadConfig().DeckRules;
            Assert.AreEqual(12, rules.MinDeckSize);
            Assert.AreEqual(20, rules.MaxDeckSize);
            Assert.AreEqual(2, rules.MaxCopiesPerCard);
        }

        [Test]
        public void Bosses_ListIncludesDefaultBoss_WithMenuDataAndBattleSceneInBuild()
        {
            BattleConfig config = LoadConfig();
            CollectionAssert.Contains(config.Bosses, config.Boss);
            Assert.AreEqual(config.Bosses.Count, config.Bosses.Select(boss => boss.Id).Distinct().Count(), "Id боссов уникальны");
            foreach (BossDefinition boss in config.Bosses)
            {
                Assert.IsNotEmpty(boss.Description, boss.name);
                Assert.IsNotNull(boss.Portrait, boss.name);
                Assert.IsTrue(EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path.EndsWith($"/{boss.SceneName}.unity")),
                              $"{boss.name}: сцена боя «{boss.SceneName}» есть в Build Settings");
                Assert.AreSame(boss, config.FindBoss(boss.Id));
            }

            Assert.IsEmpty(config.Boss.RequiredBosses, "Босс по умолчанию открыт сразу");
        }

        [Test]
        public void Bosses_HaveThreePhases_WithHealthNamesAndVisuals()
        {
            BattleConfig config = LoadConfig();
            foreach (BossDefinition boss in config.Bosses)
            {
                Assert.IsTrue(boss.HasConfiguredPhases, $"{boss.name}: фазы заданы в данных");
                IReadOnlyList<BossPhaseDefinition> phases = boss.Phases;
                Assert.AreEqual(3, phases.Count, $"{boss.name}: три фазы");
                for (int i = 0; i < phases.Count; i++)
                {
                    BossPhaseDefinition phase = phases[i];
                    string where = $"{boss.name}, фаза {i + 1}";
                    Assert.Greater(phase.MaxHealth, 0, where);
                    Assert.IsNotEmpty(phase.DisplayName, where);
                    Assert.IsNotEmpty(phase.Description, where);
                    Assert.IsNotEmpty(phase.Visuals.StateLabel, where);
                    Assert.IsNotNull(phase.Visuals.ResolvePortrait(boss.Portrait), $"{where}: есть портрет (свой или основной)");
                    if (i > 0)
                    {
                        Assert.IsNotEmpty(phase.Visuals.TransitionLine, $"{where}: реплика при переходе");
                    }
                }

                Assert.AreEqual(3, phases.Select(phase => phase.Visuals.BarColor).Distinct().Count(), $"{boss.name}: полоски фаз различаются цветом");
            }

            BossDefinition saloon = config.FindBoss("saloon_owner");
            Assert.AreEqual(new[] { 15, 15, 15 }, saloon.Phases.Select(phase => phase.MaxHealth).ToArray(), "Временное здоровье — 15 на фазу");
        }

        [Test]
        public void Bosses_EachPhaseHasItsOwnQteAttack_NotJustDifferentHealth()
        {
            BattleConfig config = LoadConfig();
            BossDefinition saloon = config.FindBoss("saloon_owner");
            var attacks = new List<QteAttackRule>();
            for (int i = 0; i < saloon.Phases.Count; i++)
            {
                QteAttackRule[] rules = saloon.Phases[i].Rules.OfType<QteAttackRule>().ToArray();
                Assert.AreEqual(1, rules.Length, $"Фаза {i + 1}: одна особая атака с QTE");
                attacks.Add(rules[0]);
                Assert.IsNotEmpty(rules[0].AttackName);
                Assert.IsNotEmpty(rules[0].Challenge.Title);
                Assert.IsNotEmpty(rules[0].Description);
                Assert.IsNotEmpty(rules[0].Challenge.OnFailure, $"Фаза {i + 1}: провал чем-то грозит");
                Assert.That(rules[0].Schedule.IntervalMin, Is.InRange(2, 3), $"Фаза {i + 1}: не каждый раунд");
            }

            Assert.AreEqual(3, attacks.Distinct().Count(), "У каждой фазы свой ассет атаки");
            Assert.Greater(attacks[0].Challenge.ReactionSeconds, attacks[1].Challenge.ReactionSeconds, "Вторая фаза — меньше времени");
            Assert.Greater(attacks[1].Challenge.ReactionSeconds, attacks[2].Challenge.ReactionSeconds, "Третья — ещё меньше");
            Assert.AreEqual(new[] { QteKey.Space }, attacks[0].Challenge.Keys.ToArray(), "Первая фаза — одна известная клавиша");
            Assert.Greater(attacks[1].Challenge.Keys.Count, 1, "Вторая — случайная клавиша");
            Assert.IsTrue(attacks[1].Challenge.WrongKeyFails);
            Assert.IsTrue(attacks[2].Challenge.OnFailure.Any(outcome => outcome.Type == QteOutcomeType.DamagePlayerCards), "Третья бьёт и по картам");
        }

        [Test]
        public void Bosses_PhaseBehaviour_LimitsPlays_AndLeavesPlayerOpenLanes()
        {
            BattleConfig config = LoadConfig();
            foreach (BossDefinition boss in config.Bosses)
            {
                for (int i = 0; i < boss.Phases.Count; i++)
                {
                    BossBehaviour behaviour = boss.Phases[i].Behaviour;
                    string where = $"{boss.name}, фаза {i + 1}";
                    Assert.That(behaviour.MaxPlaysPerRound, Is.InRange(1, config.Rules.MaxPlaysPerRound - 1), $"{where}: лимит розыгрышей за раунд задан");
                    Assert.That(behaviour.MaxCardsOnBoard, Is.InRange(1, config.Rules.LaneCount - 1), $"{where}: хотя бы одна линия остаётся открытой");
                    Assert.Greater(behaviour.Aggression, 0f, where);
                    Assert.Greater(behaviour.Caution, 0f, where);
                }
            }

            BossDefinition saloon = config.FindBoss("saloon_owner");
            Assert.AreEqual(new[] { 2, 2, 3 }, saloon.Phases.Select(phase => phase.Behaviour.MaxPlaysPerRound).ToArray());
            Assert.AreEqual(new[] { 3, 3, 3 }, saloon.Phases.Select(phase => phase.Behaviour.MaxCardsOnBoard).ToArray());
            Assert.Less(saloon.Phases[0].Behaviour.Aggression, saloon.Phases[2].Behaviour.Aggression, "К последней фазе хозяйка агрессивнее");
        }

        [Test]
        public void BossRewards_HaveIds_ThemedSetOfExistingCards_AndListedUniqueItem()
        {
            BattleConfig config = LoadConfig();
            CardRegistry registry = config.CardCatalog.CreateRegistry();
            CardCollection starter = CardCollection.FromDecks(config.StarterDecks);
            BossDefinition saloon = config.FindBoss("saloon_owner");
            Assert.AreEqual("saloon_owner_reward", saloon.RewardId, "Id награды хранится в сохранениях и не должен меняться");
            Assert.AreEqual("saloon_regulars", saloon.RewardCardSet.Id);
            Assert.AreEqual("saloon_cover", saloon.RewardItem.Id);
            CollectionAssert.AreEquivalent(saloon.Deck.ExpandCards().Distinct().ToList(), saloon.RewardCardSet.Cards.ToList(),
                                           "Набор салуна — те же определения карт, что и колода босса");

            var rewardIds = new HashSet<string>();
            foreach (BossDefinition boss in config.Bosses.Where(boss => boss.HasReward))
            {
                Assert.IsTrue(rewardIds.Add(boss.RewardId), $"{boss.name}: Id награды уникален");
                Assert.IsNotEmpty(boss.RewardDescription, boss.name);
                if (boss.RewardItem != null)
                {
                    CollectionAssert.Contains(config.ActiveItems, boss.RewardItem, $"{boss.name}: предмет-награда есть в выборе предметов");
                    Assert.AreNotSame(config.DefaultActiveItem, boss.RewardItem, $"{boss.name}: награда — не стартовый предмет");
                }
            }

            var setIds = new HashSet<string>();
            foreach (CardSetDefinition set in config.CardSets)
            {
                Assert.IsNotEmpty(set.Id, set.name);
                Assert.IsTrue(setIds.Add(set.Id), $"{set.name}: Id набора уникален");
                Assert.IsNotEmpty(set.DisplayName, set.name);
                Assert.IsNotEmpty(set.Description, set.name);
                Assert.IsNotNull(config.FindRewardGiver(set), $"{set.name}: набор выдаётся за победу над боссом");
                Assert.IsNotEmpty(set.Cards, set.name);
                foreach (CardDefinition card in set.Cards)
                {
                    Assert.AreSame(card, registry.Find(card.Id), $"{set.name}: карта {card.name} — из реестра, а не копия");
                    Assert.IsFalse(starter.Contains(card.Id), $"{set.name}: карта {card.name} не открыта с самого начала");
                }
            }
        }

        private static BattleConfig LoadConfig()
        {
            return AssetDatabase.LoadAssetAtPath<BattleConfig>($"{DataRoot}/BattleConfig.asset");
        }

        private static List<T> AllAssets<T>() where T : UnityEngine.Object
        {
            return AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { DataRoot })
                                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                                .OrderBy(path => path, System.StringComparer.Ordinal)
                                .Select(path => AssetDatabase.LoadAssetAtPath<T>(path))
                                .Where(asset => asset != null)
                                .ToList();
        }
    }
}
