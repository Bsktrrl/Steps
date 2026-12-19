using System;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class SceneCameraLogger
{
    static SceneCameraLogger()
    {
        SceneView.duringSceneGui += HandleSceneInput;
    }

    private static void HandleSceneInput(SceneView view)
    {
        var input = Event.current;
        if (input.type != EventType.KeyDown || input.keyCode != KeyCode.P ||
            input.alt || input.control || input.command || input.shift ||
            EditorGUIUtility.editingTextField || EditorWindow.focusedWindow != view || !view.camera)
            return;

        var camera = view.camera.transform;
        var position = camera.position;
        var rotation = camera.eulerAngles;
        Debug.Log(FormattableString.Invariant($"Camera Position: {position.x:F3}, {position.y:F3}, {position.z:F3}\nCamera Rotation: {rotation.x:F3}, {rotation.y:F3}, {rotation.z:F3}"));
        input.Use();
    }
}
