using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChangingCard.Battle.Tests
{
    /// <summary>Проверяет загрузку окружения поезда, камеру и анимацию вагона.</summary>
    public sealed class BattleSceneTests
    {
        [UnityTest]
        public IEnumerator TrainSceneLoadsCameraAndEnvironment()
        {
            yield return SceneManager.LoadSceneAsync("Train", LoadSceneMode.Single);
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Train"));
            Assert.That(Camera.main, Is.Not.Null);
            Assert.That(GameObject.Find("Train"), Is.Not.Null);
            Assert.That(GameObject.Find("TrainAmbience"), Is.Not.Null);
            var sway = Object.FindObjectsByType<MonoBehaviour>()
                .FirstOrDefault(component => component != null && component.GetType().FullName == "ChangingCard.Environment.TrainSway");
            Assert.That(sway, Is.Not.Null);
            Assert.That(sway.enabled, Is.True);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
