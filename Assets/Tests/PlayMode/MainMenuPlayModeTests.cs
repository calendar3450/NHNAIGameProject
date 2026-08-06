using System.Collections;
using System.Linq;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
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
        private const string GameScenePath = "Assets/Scenes/Game.unity";
        private bool _hadTutorialFlag;
        private int _savedTutorialFlag;

        [SetUp]
        public void CaptureTutorialFlag()
        {
            _hadTutorialFlag = PlayerPrefs.HasKey(TutorialFlowController.CompletedPrefsKey);
            _savedTutorialFlag = PlayerPrefs.GetInt(TutorialFlowController.CompletedPrefsKey, 0);
        }

        [UnityTearDown]
        public IEnumerator RestoreGlobalTimeScale()
        {
            Time.timeScale = 1f;

            if (_hadTutorialFlag)
            {
                PlayerPrefs.SetInt(TutorialFlowController.CompletedPrefsKey, _savedTutorialFlag);
            }
            else
            {
                PlayerPrefs.DeleteKey(TutorialFlowController.CompletedPrefsKey);
            }

            Scene cleanupScene = SceneManager.CreateScene("MainMenuPlayModeTestCleanup");
            SceneManager.SetActiveScene(cleanupScene);
            Scene[] loadedScenes = Enumerable.Range(0, SceneManager.sceneCount)
                .Select(SceneManager.GetSceneAt)
                .Where(scene => scene != cleanupScene && scene.IsValid() && scene.isLoaded)
                .ToArray();
            foreach (Scene loadedScene in loadedScenes)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(loadedScene);
                if (unload != null)
                {
                    yield return unload;
                }
            }

            RunProgress.ResetRun();
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();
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
        public IEnumerator FirstRun_CompletesTutorialAndGeneratesGameFloor()
        {
            PlayerPrefs.SetInt(TutorialFlowController.CompletedPrefsKey, 0);
            yield return LoadScene("MainMenu");
            MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>(
                FindObjectsInactive.Include);
            Assert.That(menu, Is.Not.Null);
            yield return null;

            GetButton(menu, "_startButton").onClick.Invoke();
            yield return WaitForActiveScene("Tutorial");

            TutorialFlowController tutorial = Object.FindFirstObjectByType<TutorialFlowController>(
                FindObjectsInactive.Include);
            Assert.That(tutorial, Is.Not.Null);
            Room[] rooms = (Room[])GetField(tutorial, "_rooms");
            Assert.That(rooms, Is.Not.Empty);
            rooms[rooms.Length - 1].MarkCleared();
            Assert.That(
                PlayerPrefs.GetInt(TutorialFlowController.CompletedPrefsKey, 0),
                Is.EqualTo(1));

            FloorPortal portal = Object.FindFirstObjectByType<FloorPortal>(FindObjectsInactive.Include);
            Assert.That(portal, Is.Not.Null);
            Assert.That(portal.IsOpen, Is.True);
            ActionBattleController battle = Object.FindAnyObjectByType<ActionBattleController>();
            Collider2D playerCollider = battle.Player.GetComponent<Collider2D>();
            Assert.That(playerCollider, Is.Not.Null);
            Assert.That(playerCollider.GetComponent<CombatantBinder>(), Is.Not.Null);
            CircleCollider2D portalTrigger = portal.GetComponent<CircleCollider2D>();
            Assert.That(portalTrigger, Is.Not.Null);
            Assert.That(portalTrigger.enabled, Is.True);
            Assert.That(portalTrigger.isTrigger, Is.True);
            battle.Player.transform.position = portal.transform.position;
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();

            yield return WaitForActiveScene("Game");
            ProceduralLevelCoordinator coordinator = null;
            for (int frame = 0; frame < 180; frame++)
            {
                coordinator = Object
                    .FindObjectsByType<ProceduralLevelCoordinator>(
                        FindObjectsInactive.Exclude,
                        FindObjectsSortMode.None)
                    .FirstOrDefault(candidate =>
                        candidate.gameObject.scene.path == GameScenePath
                        && candidate.CurrentPlan != null);
                if (coordinator != null)
                {
                    break;
                }

                yield return null;
            }

            Assert.That(coordinator, Is.Not.Null, "Game floor was not generated in 180 frames.");
            Assert.That(coordinator.LastGenerationError, Is.Null.Or.Empty);
            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(2));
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

        private static object GetField(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, target.GetType().Name + "." + fieldName);
            return field.GetValue(target);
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
