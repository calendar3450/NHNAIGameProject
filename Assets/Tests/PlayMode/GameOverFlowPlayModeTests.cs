using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Battle;
using Game.Core.Runtime;
using Game.GameFlow;
using Game.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// 게임 오버 흐름 검증: 플레이어 사망 → 연출 대기 → 월드 정지 → 패널 표시 →
    /// 페이드 완료 후 버튼 활성. 씬 배선(셋업 메뉴 산출물)까지 함께 검증한다.
    /// </summary>
    public sealed class GameOverFlowPlayModeTests
    {
        [UnityTearDown]
        public IEnumerator RestoreGlobalTimeScale()
        {
            // 게임 오버 흐름이 월드를 보존 정지시킨다 — 이후 픽스처가 fixed tick을 받도록 복구.
            Time.timeScale = 1f;
            RunProgress.ResetRun();
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayerDeath_ShowsGameOverPanelWithButtons()
        {
            yield return LoadScene("Dev_ActionEnemy");
            ActionBattleController battle =
                Object.FindFirstObjectByType<ActionBattleController>(
                    FindObjectsInactive.Include);
            yield return WaitForBattleContext(battle);
            Assert.That(
                RunProgress.TryCommitPlayableFloor(
                    RunProgress.CurrentRunGeneration,
                    RunProgress.CurrentFloor),
                Is.True);

            GameOverPanelPresenter panel =
                Object.FindFirstObjectByType<GameOverPanelPresenter>(
                    FindObjectsInactive.Include);
            GameOverFlowController flow =
                Object.FindFirstObjectByType<GameOverFlowController>(
                    FindObjectsInactive.Include);
            Assert.That(flow, Is.Not.Null);
            flow.SetRecordStoreForTests(new MemoryRunRecordStore());
            Assert.That(
                panel,
                Is.Not.Null,
                "Dev_ActionEnemy에 GameOverPanelPresenter가 없다 — 씬 셋업 메뉴 2를 다시 실행하라.");
            Assert.That(
                panel.gameObject.activeSelf,
                Is.False,
                "게임 오버 패널은 사망 전에는 비활성이어야 한다.");

            battle.Context.PlayerState.ApplyDamage(
                battle.Context.PlayerState.CurrentHealth);
            yield return null;
            Assert.That(
                battle.Context.BattleResult,
                Is.EqualTo(BattleResult.Defeat));
            Assert.That(flow.DefeatResult, Is.Not.Null);
            Assert.That(flow.DefeatResult.Snapshot.ReachedFloor, Is.EqualTo(1));
            Assert.That(
                panel.gameObject.activeSelf,
                Is.False,
                "게임 오버 패널은 연출 대기(1.2초)가 끝나기 전에는 보이지 않아야 한다.");

            // 연출 대기 1.2초 + 프레임 여유
            yield return new WaitForSecondsRealtime(1.4f);
            Assert.That(
                panel.gameObject.activeSelf,
                Is.True,
                "사망 연출 대기 후 게임 오버 패널이 떠야 한다.");
            Assert.That(
                Time.timeScale,
                Is.Zero,
                "게임 오버 패널이 뜨면 월드는 보존 정지(timeScale 0)여야 한다.");

            // 페이드 0.8초 완료 + 여유 — unscaled 시간이므로 정지 중에도 진행된다
            yield return new WaitForSecondsRealtime(1.0f);
            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            Assert.That(group, Is.Not.Null);
            Assert.That(
                group.alpha,
                Is.EqualTo(1f).Within(0.01f),
                "페이드 인이 완료되어야 한다.");
            Assert.That(
                group.interactable,
                Is.True,
                "페이드 완료 후 다시하기·메인 메뉴 버튼이 눌릴 수 있어야 한다.");
        }

        private static IEnumerator LoadScene(string sceneName)
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(
                sceneName,
                LoadSceneMode.Single);
            Assert.That(load, Is.Not.Null);
            while (!load.isDone)
            {
                yield return null;
            }

            yield return null;
            Assert.That(
                SceneManager.GetActiveScene().name,
                Is.EqualTo(sceneName),
                sceneName + " did not become active.");
        }

        // MainMenuPlayModeTests도 같은 방식으로 전투를 시작시킨다 — internal로 공유
        internal static IEnumerator WaitForBattleContext(
            ActionBattleController battle)
        {
            Assert.That(
                battle,
                Is.Not.Null,
                SceneManager.GetActiveScene().name
                + " has no ActionBattleController.");
            for (int frame = 0; frame < 5 && battle.Context == null; frame++)
            {
                yield return null;
            }

            if (battle.Context == null)
            {
                Room room = FindRoom2();
                Assert.That(
                    room,
                    Is.Not.Null,
                    SceneManager.GetActiveScene().name
                    + " has no battle room.");
                MethodInfo enterRoom = typeof(ActionBattleController).GetMethod(
                    "HandleRoomEntered",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(
                    enterRoom,
                    Is.Not.Null,
                    "ActionBattleController.HandleRoomEntered was not found.");
                enterRoom.Invoke(battle, new object[] { room });
            }

            for (int frame = 0; frame < 120 && battle.Context == null; frame++)
            {
                yield return null;
            }

            Assert.That(
                battle.Context,
                Is.Not.Null,
                "The development room did not start a battle within 120 frames.");
        }

        private static Room FindRoom2()
        {
            Room[] rooms = Object.FindObjectsByType<Room>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int index = 0; index < rooms.Length; index++)
            {
                if (rooms[index].name == "Room2")
                {
                    return rooms[index];
                }
            }

            return null;
        }

        [UnityTest]
        public IEnumerator GameScene_ResultPanelRendersCurrentBestAndCompletedFloors()
        {
            yield return LoadScene("Game");
            GameOverPanelPresenter panel = Object.FindFirstObjectByType<GameOverPanelPresenter>(
                FindObjectsInactive.Include);
            Assert.That(panel, Is.Not.Null);
            PauseMenuController pause = Object.FindFirstObjectByType<PauseMenuController>(
                FindObjectsInactive.Include);
            Assert.That(pause, Is.Not.Null);
            MethodInfo markDefeated = typeof(PauseMenuController).GetMethod(
                "HandleDefeated",
                BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo abandon = typeof(PauseMenuController).GetMethod(
                "HandleMainMenu",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(markDefeated, Is.Not.Null);
            Assert.That(abandon, Is.Not.Null);
            long runGeneration = RunProgress.CurrentRunGeneration;
            markDefeated.Invoke(pause, null);
            abandon.Invoke(pause, null);
            Assert.That(
                RunProgress.CurrentRunGeneration,
                Is.EqualTo(runGeneration),
                "Authoritative death must reject a late pause-menu abandon callback.");

            var calculator = new RunScoreCalculator(EndlessRunBalance.CreateDefault());
            var floors = new List<FloorRunRecord>
            {
                calculator.CalculateCompletedFloorScore(1, 90d, new RunKillStatistics(1, 0, 0)),
                calculator.CalculateCompletedFloorScore(2, 310d, new RunKillStatistics(2, 1, 0))
            };
            var kills = new RunKillStatistics(3, 2, 1);
            FloorRunRecord incomplete = calculator.CalculateIncompleteFloorScore(
                3,
                19d,
                new RunKillStatistics(0, 1, 1));
            var snapshot = new RunResultSnapshot(1L, 3, 400d, kills, floors, incomplete);
            RunScoreBreakdown score = snapshot.Score;
            RunRecordComparison comparison = RunRecordComparison.Create(
                RunBestRecord.Empty,
                score.FinalScore,
                snapshot.ReachedFloor);
            var result = new RunDefeatResult(snapshot, comparison, comparison.MergedRecord, true);

            Assert.That(panel.Show(result, () => { }, () => { }), Is.True);
            yield return null;

            TMP_Text summary = panel.transform.Find("GameOverSubtitle").GetComponent<TMP_Text>();
            Transform content = panel.transform.Find(
                "EndlessRunResults/CompletedFloorScroll/Viewport/Content");
            TMP_Text best = panel.transform.Find("EndlessRunResults/BestRecord").GetComponent<TMP_Text>();
            TMP_Text breakdown = panel.transform.Find("EndlessRunResults/ScoreBreakdown").GetComponent<TMP_Text>();
            TMP_Text saveFailure = panel.transform.Find("EndlessRunResults/SaveFailure").GetComponent<TMP_Text>();
            TMP_Text empty = panel.transform.Find(
                "EndlessRunResults/CompletedFloorScroll/Viewport/EmptyFloors").GetComponent<TMP_Text>();
            Assert.That(summary.text, Does.Contain("도달 3층"));
            Assert.That(summary.text, Does.Contain($"점수 {score.FinalScore:N0}"));
            Assert.That(best.text, Does.Contain("NEW"));
            Assert.That(breakdown.text, Does.Contain($"{score.CompletedFloorScore:N0}"));
            Assert.That(breakdown.text, Does.Contain($"{score.IncompleteFloorScore:N0}"));
            Assert.That(breakdown.text, Does.Contain($"{score.FinalScore:N0}"));
            Assert.That(empty.gameObject.activeSelf, Is.False);
            Assert.That(content.childCount, Is.EqualTo(4), "template plus completed and incomplete floor rows");
            Assert.That(content.Find("FloorResult_1"), Is.Not.Null);
            Assert.That(content.Find("FloorResult_2"), Is.Not.Null);
            Assert.That(content.Find("FloorResult_3"), Is.Not.Null);
            TMP_Text incompleteGrade = content.Find("FloorResult_3/Grade").GetComponent<TMP_Text>();
            TMP_Text incompleteScore = content.Find("FloorResult_3/Score").GetComponent<TMP_Text>();
            Assert.That(incompleteGrade.text, Is.EqualTo("미완료"));
            Assert.That(incompleteScore.text, Does.Contain("×1.10"));
            Assert.That(incompleteScore.text, Does.Contain($"= {incomplete.FinalScore:N0}"));

            int restartCount = 0;
            int mainMenuCount = 0;
            Assert.That(panel.Show(result, () => restartCount++, () => mainMenuCount++), Is.True);
            Button restart = panel.transform.Find("다시하기Button").GetComponent<Button>();
            Button mainMenu = panel.transform.Find("메인메뉴Button").GetComponent<Button>();
            restart.onClick.Invoke();
            restart.onClick.Invoke();
            mainMenu.onClick.Invoke();
            Assert.That(restartCount, Is.EqualTo(1));
            Assert.That(mainMenuCount, Is.Zero);

            FloorRunRecord emptyIncomplete = calculator.CalculateIncompleteFloorScore(
                1,
                12d,
                new RunKillStatistics(0, 0, 0));
            var emptySnapshot = new RunResultSnapshot(
                1L,
                1,
                12d,
                new RunKillStatistics(0, 0, 0),
                new List<FloorRunRecord>(),
                emptyIncomplete);
            RunRecordComparison failedComparison = RunRecordComparison.Create(
                RunBestRecord.Empty,
                emptySnapshot.Score.FinalScore,
                emptySnapshot.ReachedFloor);
            var failedResult = new RunDefeatResult(
                emptySnapshot,
                failedComparison,
                RunBestRecord.Empty,
                recordSaveSucceeded: false);

            Assert.That(panel.Show(failedResult, () => { }, () => { }), Is.True);
            yield return null;

            Assert.That(saveFailure.gameObject.activeSelf, Is.True);
            Assert.That(saveFailure.text, Does.Contain("저장 실패"));
            Assert.That(best.text, Does.Not.Contain("NEW"));
            Assert.That(empty.gameObject.activeSelf, Is.False);
            Assert.That(content.childCount, Is.EqualTo(2), "template plus the incomplete first-floor row");
            Assert.That(content.Find("FloorResult_1"), Is.Not.Null);
            Assert.That(content.Find("FloorResult_2"), Is.Null);

            // Shut the mode controller down while its scene references are still alive;
            // Unity's cross-test scene unload order otherwise destroys the arrow first.
            BattleModeController mode = Object.FindFirstObjectByType<BattleModeController>(
                FindObjectsInactive.Include);
            if (mode != null)
            {
                Object.DestroyImmediate(mode);
            }
        }

        [UnityTest]
        public IEnumerator StaleDefeatAfterRunReset_DoesNotSealFreshRun()
        {
            yield return LoadScene("Dev_ActionEnemy");
            ActionBattleController battle = Object.FindFirstObjectByType<ActionBattleController>(
                FindObjectsInactive.Include);
            yield return WaitForBattleContext(battle);
            GameOverFlowController flow = Object.FindFirstObjectByType<GameOverFlowController>(
                FindObjectsInactive.Include);
            GameOverPanelPresenter panel = Object.FindFirstObjectByType<GameOverPanelPresenter>(
                FindObjectsInactive.Include);
            Assert.That(flow, Is.Not.Null);
            Assert.That(panel, Is.Not.Null);
            flow.SetRecordStoreForTests(new MemoryRunRecordStore());
            long defeatedRunGeneration = RunProgress.CurrentRunGeneration;

            RunProgress.ResetRun();
            battle.Context.PlayerState.ApplyDamage(battle.Context.PlayerState.CurrentHealth);
            yield return null;

            Assert.That(RunProgress.CurrentRunGeneration, Is.Not.EqualTo(defeatedRunGeneration));
            Assert.That(flow.DefeatResult, Is.Null);
            Assert.That(panel.gameObject.activeSelf, Is.False);
        }

        private sealed class MemoryRunRecordStore : IRunRecordStore
        {
            private RunBestRecord _record = RunBestRecord.Empty;

            public RunBestRecord Read() => _record;

            public bool TryWrite(RunBestRecord record, out RunBestRecord confirmedRecord)
            {
                _record = record;
                confirmedRecord = record;
                return true;
            }
        }
    }
}
