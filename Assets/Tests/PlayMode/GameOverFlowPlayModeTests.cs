using System.Collections;
using System.Reflection;
using Game.Battle;
using Game.Core.Runtime;
using Game.GameFlow;
using Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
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

            GameOverPanelPresenter panel =
                Object.FindFirstObjectByType<GameOverPanelPresenter>(
                    FindObjectsInactive.Include);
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
    }
}
