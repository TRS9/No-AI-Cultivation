using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
public static class TestRunInspect
{
    public static string Read()
    {
        var type=AppDomain.CurrentDomain.GetAssemblies().SelectMany(a=>a.GetTypes())
            .FirstOrDefault(t=>t.Name=="UnityTestExecutionContext");
        var context=type?.GetProperty("CurrentContext",BindingFlags.Static|BindingFlags.Public)?.GetValue(null);
        var test=type?.GetProperty("CurrentTest")?.GetValue(context);
        return "CurrentTest="+test?.GetType().GetProperty("FullName")?.GetValue(test)+
            " timeScale="+Time.timeScale+" time="+Time.time+" paused="+EditorApplication.isPaused+
            " appPlaying="+Application.isPlaying+" editorPlaying="+EditorApplication.isPlaying+" changing="+EditorApplication.isPlayingOrWillChangePlaymode+
            " scene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
    }
}
