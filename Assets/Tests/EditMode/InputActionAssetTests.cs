using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// GameControls.inputactions는 JSON으로 직접 작성되므로,
    /// 임포트 결과에 필요한 맵·액션이 존재하는지 회귀 검증한다.
    /// </summary>
    public sealed class InputActionAssetTests
    {
        private const string AssetPath = "Assets/Settings/Input/GameControls.inputactions";

        private static InputActionAsset LoadAsset()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            Assert.That(asset, Is.Not.Null, $"{AssetPath} 임포트 실패 — JSON 형식을 확인하세요.");
            return asset;
        }

        [Test]
        public void Asset_HasGameplayActionMap()
        {
            InputActionAsset asset = LoadAsset();

            Assert.That(asset.FindActionMap("GameplayAction"), Is.Not.Null);
        }

        [Test]
        public void Asset_HasGameplayCardMap()
        {
            InputActionAsset asset = LoadAsset();

            Assert.That(asset.FindActionMap("GameplayCard"), Is.Not.Null);
        }

        [TestCase("GameplayAction", "Move", InputActionType.Value, "Vector2")]
        [TestCase("GameplayAction", "Aim", InputActionType.Value, "Vector2")]
        [TestCase("GameplayAction", "Fire", InputActionType.Button, "Button")]
        [TestCase("GameplayAction", "Dash", InputActionType.Button, "Button")]
        [TestCase("GameplayAction", "Reload", InputActionType.Button, "Button")]
        [TestCase("GameplayAction", "RequestCardMode", InputActionType.Button, "Button")]
        [TestCase("GameplayCard", "ConfirmTarget", InputActionType.Button, "Button")]
        [TestCase("GameplayCard", "Cancel", InputActionType.Button, "Button")]
        [TestCase("GameplayCard", "RequestActionMode", InputActionType.Button, "Button")]
        [TestCase("GameplayCard", "Point", InputActionType.Value, "Vector2")]
        public void Asset_HasAction_WithExpectedType(string mapName, string actionName, InputActionType expectedType, string expectedControlType)
        {
            InputActionAsset asset = LoadAsset();
            InputActionMap map = asset.FindActionMap(mapName);

            InputAction action = map.FindAction(actionName);

            Assert.That(action, Is.Not.Null, $"{mapName}/{actionName} 액션 누락");
            Assert.That(action.type, Is.EqualTo(expectedType));
            Assert.That(action.expectedControlType, Is.EqualTo(expectedControlType));
            Assert.That(action.bindings.Count, Is.GreaterThan(0), $"{actionName} 바인딩 누락");
        }
    }
}
