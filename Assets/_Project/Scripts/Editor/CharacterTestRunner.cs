using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;

namespace CultivationGame.Editor
{
    [InitializeOnLoad]
    public static class CharacterTestRunner
    {
        private static TestRunnerApi api;
        static CharacterTestRunner()
        {
            api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Results());
        }
        [MenuItem("Tools/Cultivation/Playtest/Run EditMode Tests")]
        public static void RunEditMode() => Run(false);

        [MenuItem("Tools/Cultivation/Playtest/Run PlayMode Tests")]
        public static void RunPlayMode() => Run(true);

        public static void Run(bool playMode)
        {
            string path = Path.GetFullPath("ArtSource/Playtests/Tests-" + (playMode ? "PlayMode" : "EditMode") + ".xml");
            if (File.Exists(path)) File.Delete(path);
            api.Execute(new ExecutionSettings(new Filter {
                testMode = playMode ? TestMode.PlayMode : TestMode.EditMode,
                assemblyNames = new[] { playMode ? "Game.Tests.PlayMode" : "Game.Tests.EditMode" }
            }));
        }
        private class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                Directory.CreateDirectory("ArtSource/Playtests");
                TestRunnerApi.SaveResultToFile(result, Path.GetFullPath("ArtSource/Playtests/Tests-" + result.Test.TestMode + ".xml"));
                Debug.Log($"Character validation tests: {result.PassCount} passed, {result.FailCount} failed.");
            }
        }
    }
}
