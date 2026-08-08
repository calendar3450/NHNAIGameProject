#if UNITY_EDITOR
using System;
using Game.Cards;
using Game.Enemies;
using Game.GameFlow;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class BossWarlordCardPatternContentTests
    {
        private const string PatternPath =
            "Assets/ScriptableObjects/EnemyCardPatterns/EnemyCardPattern_BossWarlord.asset";
        private const string EnemyPath =
            "Assets/ScriptableObjects/Enemies/Enemy_BossWarlord.asset";

        [Test]
        public void BossContent_HasExactFiveStepCardContract()
        {
            EnemyData boss = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyPath);
            EnemyCardPatternData pattern =
                AssetDatabase.LoadAssetAtPath<EnemyCardPatternData>(PatternPath);

            Assert.That(boss, Is.Not.Null);
            Assert.That(pattern, Is.Not.Null);
            Assert.That(boss.Id, Is.EqualTo("boss.warlord"));
            Assert.That(boss.MaxHealth, Is.EqualTo(300));
            Assert.That(boss.CardPattern, Is.SameAs(pattern));
            Assert.That(pattern.Id, Is.EqualTo("card-pattern.boss-warlord"));
            Assert.That(pattern.ResetCursorOnSuccessfulManualExit, Is.True);
            Assert.That(pattern.Steps, Has.Length.EqualTo(5));
            AssertStep(pattern.Steps[0], "boss.warlord.machine-gun", "기관총 연사", EnemyCardActionType.Attack, 1, 9, 0);
            AssertStep(pattern.Steps[1], "boss.warlord.homing-volley", "유도탄 집중사격", EnemyCardActionType.Attack, 5, 2, 0);
            AssertStep(pattern.Steps[2], "boss.warlord.precision-strike", "유도탄 정밀 타격", EnemyCardActionType.Attack, 14, 1, 0);
            AssertStep(pattern.Steps[3], "boss.warlord.mode-seal", "모드 전환 봉인", EnemyCardActionType.ModeSeal, 0, 0, 2);
            AssertStep(pattern.Steps[4], "boss.warlord.strong-barrage", "강한 탄막", EnemyCardActionType.Attack, 4, 5, 0);

            EnemyCardPatternValidationResult validation =
                EnemyCardPatternValidator.Validate(pattern);
            Assert.That(validation.IsValid, Is.True, validation.Error);
            Assert.That(
                Array.ConvertAll(
                    pattern.Steps,
                    step => step.DamagePerHit * step.HitCount),
                Is.EqualTo(new[] { 9, 10, 14, 0, 20 }));

            NormalEnemyEncounterCatalog catalog =
                AssetDatabase.LoadAssetAtPath<NormalEnemyEncounterCatalog>(
                    "Assets/ScriptableObjects/Combat/NormalEnemyEncounterCatalog.asset");
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.BossPrefab, Is.Not.Null);
            Assert.That(catalog.BossPrefab.Data, Is.SameAs(boss));
            Assert.That(catalog.BossPrefab.Data.CardPattern, Is.SameAs(pattern));
        }

        [Test]
        public void CardAuthoring_PreservesActionModeBossContract()
        {
            EnemyData boss = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyPath);
            Assert.That(boss.ActionList, Has.Length.EqualTo(3));
            AssertAction(boss.ActionList[0], "enemy.warlord.machine_gun", 2, 6);
            AssertAction(boss.ActionList[1], "enemy.warlord.homing_volley", 4, 3);
            AssertAction(boss.ActionList[2], "enemy.warlord.seal_barrage", 3, 17);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/Enemies/BossWarlord.prefab");
            BossModeSealCaster caster = prefab.GetComponent<BossModeSealCaster>();
            Assert.That(caster, Is.Not.Null);
            var serialized = new SerializedObject(caster);
            Assert.That(serialized.FindProperty("_cooldownSeconds").floatValue, Is.EqualTo(15f));
            Assert.That(serialized.FindProperty("_sealDurationSeconds").floatValue, Is.EqualTo(9f));
            Assert.That(serialized.FindProperty("_sealCardTurnDuration").intValue, Is.EqualTo(3));
            Assert.That(serialized.FindProperty("_sealedActionIndex").intValue, Is.EqualTo(2));
        }

        [Test]
        public void BossPresentation_UsesExactPortraitAndModeSealIcon()
        {
            EnemyCardViewCatalog enemyViews =
                AssetDatabase.LoadAssetAtPath<EnemyCardViewCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/EnemyCardViewCatalog.asset");
            IntentPresentationCatalog intents =
                AssetDatabase.LoadAssetAtPath<IntentPresentationCatalog>(
                    "Assets/ScriptableObjects/UI/CardMode/IntentPresentationCatalog.asset");

            Assert.That(
                enemyViews.TryResolve("boss.warlord", out Sprite portrait),
                Is.True);
            Assert.That(
                AssetDatabase.GetAssetPath(portrait),
                Is.EqualTo("Assets/Art/Sprites/Enemies/boss_warlord_idle_sheet.png"));
            Assert.That(portrait.name, Is.EqualTo("boss_warlord_idle_0"));

            Assert.That(
                intents.TryResolve(
                    IntentPresentationKey.ModeSeal,
                    out IntentPresentationCategory category,
                    out Sprite icon),
                Is.True);
            Assert.That(category, Is.EqualTo(IntentPresentationCategory.ModeSeal));
            Assert.That(
                AssetDatabase.GetAssetPath(icon),
                Is.EqualTo("Assets/Art/UI/CardMode/Icons/icon_intent_harmful.png"));
        }

        private static void AssertStep(
            EnemyCardPatternStepData step,
            string id,
            string displayName,
            EnemyCardActionType type,
            int damage,
            int hits,
            int sealTurns)
        {
            Assert.That(step.Id, Is.EqualTo(id));
            Assert.That(step.DisplayName, Is.EqualTo(displayName));
            Assert.That(step.ActionType, Is.EqualTo(type));
            Assert.That(step.DamagePerHit, Is.EqualTo(damage));
            Assert.That(step.HitCount, Is.EqualTo(hits));
            Assert.That(step.BlockAmount, Is.Zero);
            Assert.That(step.BlockLifetimeUnits, Is.Zero);
            Assert.That(step.BlockCap, Is.Zero);
            Assert.That(step.StatusEffectId, Is.Null.Or.Empty);
            Assert.That(step.StatusAmount, Is.Zero);
            Assert.That(step.ModeSealCardTurns, Is.EqualTo(sealTurns));
        }

        private static void AssertAction(
            EnemyActionData action,
            string id,
            int damage,
            int hits)
        {
            Assert.That(action, Is.Not.Null);
            Assert.That(action.Id, Is.EqualTo(id));
            Assert.That(action.IntentType, Is.EqualTo(IntentType.Attack));
            Assert.That(action.DamagePerHit, Is.EqualTo(damage));
            Assert.That(action.HitCount, Is.EqualTo(hits));
            Assert.That(action.BulletPattern, Is.Not.Null);
        }
    }
}
#endif
