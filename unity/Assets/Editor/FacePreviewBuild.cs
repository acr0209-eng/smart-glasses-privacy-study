using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using FieldStudy;
public static class FacePreviewBuild {
    const string Scene="Assets/Scenes/FacePreview.unity";
    [MenuItem("Exhibition/Open face intervention preview")]
    public static void Open(){
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        if(System.IO.File.Exists(Scene)){EditorSceneManager.OpenScene(Scene);return;}
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("Face intervention preview").AddComponent<FacePreview>();
        EditorSceneManager.SaveScene(scene,Scene);
    }
    public static void Build(){
        Open();
        var result=BuildPipeline.BuildPlayer(new[]{Scene},"Build/FacePreview/FacePreview.exe",BuildTarget.StandaloneWindows64,BuildOptions.None);
        if(result.summary.result!=BuildResult.Succeeded)throw new System.Exception("Face preview build failed");
    }
}
