#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;

namespace GraduationProject.Tests
{
    public static class TestShots
    {
        public static string Folder => TestArtifactPaths.ForCurrentTest("test-shots");

        public static string Prepare()
        {
            string folder = TestArtifactPaths.Reset("test-shots");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    internal static class TestArtifactPaths
    {
        internal static string ForCurrentTest(string category)
        {
            var test = TestContext.CurrentContext.Test;
            string className = test.ClassName.Substring(test.ClassName.LastIndexOf('.') + 1);
            // Parameterized cases can include quotes or path separators in their NUnit display names.
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), "artifacts", category,
                Uri.EscapeDataString(className), Uri.EscapeDataString(test.Name));
        }

        internal static string Reset(string category)
        {
            string folder = ForCurrentTest(category);
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            return folder;
        }

        internal static void RemoveTempOnSuccess(string folder)
        {
            if (TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Passed && Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }
}
#endif
