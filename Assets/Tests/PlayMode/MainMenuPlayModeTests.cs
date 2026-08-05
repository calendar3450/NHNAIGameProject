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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// 메인 메뉴 흐름 검증: 게임 시작 버튼 → 새 런으로 게임 씬 로드,
    /// 게임 오버의 메인 메뉴 버튼 → 메인 메뉴 씬 복귀. 로그라이크 루프
    /// (시작 → 사망 → 메인 메뉴 → 재시작)의 씬 전환 양끝을 함께 잡는다.
    /// </summary>
    public sealed class MainMenuPlayModeTests
    {
        [UnityTearDown]
        public IEnumerator RestoreGlobalTimeScale()
        {
            Time.timeScale = 1f;
            RunProgress.ResetRun();
            yield return null;
        }

        [UnityTest]
        public IEnumerator StartButton_LoadsTutorialSceneWithFreshRun()
        {
            int savedTutorialFlag = PlayerPrefs.GetInt(
                TutorialFlowController.CompletedPrefsKey, 0);
            PlayerPrefs.SetInt(TutorialFlowController.CompletedPrefsKey, 0);
            try
            {
                yield return LoadScene("MainMenu");
                MainMenuController menu =
                    Object.FindFirstObjectByType<MainMenuController>(
                        FindObjectsInactive.Include);
                Assert.That(
                    menu,
                    Is.Not.Null,
                    "MainMenu에 MainMenuController가 없다 — 씬 셋업 메뉴 4를 다시 실행하라.");
                yield return null;   // Start()에서 버튼 리스너 등록 완료 대기

                // 이전 런의 잔재가 있어도 게임 시작은 1층 새 런이어야 한다
                RunProgress.AdvanceFloor(deckCards: null);
                Assert.That(RunProgress.CurrentFloor, Is.GreaterThan(1));

                Button startButton = GetButton(menu, "_startButton");
                startButton.onClick.Invoke();
                yield return WaitForActiveScene("Tutorial");

                Assert.That(
                    RunProgress.CurrentFloor,
                    Is.EqualTo(1),
                    "게임 시작은 런 상태를 초기화해 1층부터 시작해야 한다.");
            }
            finally
            {
                PlayerPrefs.SetInt(
                    TutorialFlowController.CompletedPrefsKey, savedTutorialFlag);
            }
        }

        [UnityTest]
        public IEnumerator StartButton_SkipsTutorialWhenAlreadyCompleted()
        {
            int savedTutorialFlag = PlayerPrefs.GetInt(
                TutorialFlowController.CompletedPrefsKey, 0);
            PlayerPrefs.SetInt(TutorialFlowController.CompletedPrefsKey, 1);
            try
            {
                yield return LoadScene("MainMenu");
                MainMenuController menu =
                    Object.FindFirstObjectByType<MainMenuController>(
                        FindObjectsInactive.Include);
                Assert.That(menu, Is.Not.Null);
                yield return null;

                Button startButton = GetButton(menu, "_startButton");
                startButton.onClick.Invoke();
                yield return WaitForActiveScene("Game");

                Assert.That(
                    RunProgress.CurrentFloor,
                    Is.EqualTo(1),
                    "튜토리얼 스킵 시작도 1층 새 런이어야 한다.");
            }
            finally
            {
                PlayerPrefs.SetInt(
                    TutorialFlowController.CompletedPrefsKey, savedTutorialFlag);
            }
        }

        [UnityTest]
        public IEnumerator GameOverMainMenuButton_ReturnsToMainMenu()
        {
            yield return LoadScene("Dev_ActionEnemy");
            ActionBattleController battle =
                Object.FindFirstObjectByType<ActionBattleController>(
                    FindObjectsInactive.Include);
            yield return GameOverFlowPlayModeTests.WaitForBattleContext(battle);

            battle.Context.PlayerState.ApplyDamage(
                battle.Context.PlayerState.CurrentHealth);

            // 연출 대기(1.2초) + 페이드(0.8초) 완료까지 실시간 대기
            yield return new WaitForSecondsRealtime(2.4f);
            GameOverPanelPresenter panel =
                Object.FindFirstObjectByType<GameOverPanelPresenter>(
                    FindObjectsInactive.Include);
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.gameObject.activeSelf, Is.True, "게임 오버 패널이 떠 있어야 한다.");

            Button mainMenuButton = GetButton(panel, "_mainMenuButton");
            mainMenuButton.onClick.Invoke();
            yield return WaitForActiveScene("MainMenu");

            Assert.That(
                Time.timeScale,
                Is.EqualTo(1f),
                "메인 메뉴 복귀 시 월드 정지가 풀려야 한다.");
            Assert.That(
                RunProgress.CurrentFloor,
                Is.EqualTo(1),
                "메인 메뉴 복귀는 런 상태를 초기화해야 한다.");
        }

        private static Button GetButton(Component owner, string fieldName)
        {
            FieldInfo field = owner.GetType().GetField(
                fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, owner.GetType().Name + "." + fieldName + " 필드가 없다.");
            var button = field.GetValue(owner) as Button;
            Assert.That(button, Is.Not.Null, owner.GetType().Name + "." + fieldName + " 배선이 비어 있다.");
            return button;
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

        private static IEnumerator WaitForActiveScene(string sceneName)
        {
            for (int frame = 0; frame < 30; frame++)
            {
                if (SceneManager.GetActiveScene().name == sceneName
                    && SceneManager.GetActiveScene().isLoaded)
                {
                    yield break;
                }

                yield return null;
            }

            Assert.Fail("'" + sceneName + "' 씬이 30프레임 안에 활성화되지 않았다.");
        }
    }
}
