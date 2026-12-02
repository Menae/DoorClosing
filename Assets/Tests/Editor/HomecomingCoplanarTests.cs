using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;

namespace GraduationProject.Tests.Editor
{
    public class HomecomingCoplanarTests
    {
        [TestCase("First")]
        [TestCase("Eighth")]
        [TestCase("OtherHome")]
        [TestCase("ShowcaseHome")]
        public void RenderersHaveNoCoplanarOverlapOverFiftySquareCentimetres(string floor)
        {
            // The editor tests use a separate assembly from the project's editor menu code.
            var editorAssembly = AppDomain.CurrentDomain.GetAssemblies()
                .Single(assembly => assembly.GetName().Name == "Assembly-CSharp-Editor");
            var scanner = editorAssembly.GetType("GraduationProject.EditorTools.HomecomingCoplanarScan", true);
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Homecoming.unity");
            try
            {
                var failures = (string[])scanner.GetMethod("FindRegressions").Invoke(null, new object[] { scene, floor });
                Assert.That(failures, Is.Empty, string.Join(Environment.NewLine, failures));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
