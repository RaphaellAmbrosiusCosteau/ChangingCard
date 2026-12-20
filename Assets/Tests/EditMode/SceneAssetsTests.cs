using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChangingCard.Battle.Tests
{
    /// <summary>Проверяет целостность сцен и поставляемых ресурсов игры.</summary>
    public sealed class SceneAssetsTests
    {
        private static readonly string[] ScenePaths =
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Scenes/Saloon.unity",
            "Assets/Scenes/Train.unity"
        };

        [Test]
        public void BuildScenes_AreEnabledInOrder()
        {
            string[] enabled = EditorBuildSettings.scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path).ToArray();
            CollectionAssert.AreEqual(ScenePaths, enabled);
        }

        [TestCase("Assets/Scenes/MainMenu.unity", "ChangingCard.Menu.MenuController")]
        [TestCase("Assets/Scenes/Saloon.unity", "ChangingCard.Battle.Presentation.BattleController")]
        [TestCase("Assets/Scenes/Train.unity", "ChangingCard.Environment.TrainSway")]
        public void Scene_HasRequiredControllerCameraAndScripts(string path, string controllerType)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                Assert.That(roots.Length, Is.GreaterThan(0), path);
                foreach (GameObject root in roots)
                {
                    AssertHierarchy(root, path);
                }

                bool hasController = roots.SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                    .Any(component => component != null && component.GetType().FullName == controllerType);
                Assert.That(hasController, Is.True, controllerType);
                Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<Camera>(true))
                    .Any(camera => camera.CompareTag("MainCamera")), Is.True, path);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Prefabs_HaveNoMissingScripts()
        {
            string[] prefabs = Directory.GetFiles("Assets", "*.prefab", SearchOption.AllDirectories);
            Assert.That(prefabs.Length, Is.GreaterThan(0));
            foreach (string file in prefabs)
            {
                string path = file.Replace('\\', '/');
                GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(root, Is.Not.Null, path);
                AssertHierarchy(root, path);
            }
        }

        [Test]
        public void SerializedAssetGuids_Resolve()
        {
            var extensions = new HashSet<string> { ".unity", ".prefab", ".asset", ".mat", ".anim", ".controller", ".meta" };
            var guidPattern = new Regex(@"\bguid:\s*([a-f0-9]{32})");
            var missing = new List<string>();
            foreach (string file in Directory.EnumerateFiles("Assets", "*", SearchOption.AllDirectories))
            {
                if (!extensions.Contains(Path.GetExtension(file)))
                {
                    continue;
                }

                using var reader = new StreamReader(file);
                if (!file.EndsWith(".meta", StringComparison.Ordinal) && reader.ReadLine() != "%YAML 1.1")
                {
                    continue;
                }

                foreach (Match match in guidPattern.Matches(reader.ReadToEnd()))
                {
                    string guid = match.Groups[1].Value;
                    if (!guid.StartsWith("0000000000000000", StringComparison.Ordinal)
                        && string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid)))
                    {
                        missing.Add($"{file}: {guid}");
                    }
                }
            }

            CollectionAssert.IsEmpty(missing);
        }

        private static void AssertHierarchy(GameObject root, string path)
        {
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject),
                    Is.Zero, $"{path}: {item.name}");
            }
        }
    }
}
