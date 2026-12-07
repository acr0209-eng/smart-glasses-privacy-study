using System;
using System.IO;
using FieldStudy;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;

public static class StudyBuild {
    public const string Scene = "Assets/Scenes/Exhibition.unity";
    [MenuItem("Exhibition/Build Windows player")]
    public static void Windows() {
        Build(false);
    }
    public static void VerificationPlayer() {
        Build(true);
    }
    [MenuItem("Exhibition/Build Quest Link player")]
    public static void QuestLink() {
        ConfigureOpenXR(BuildTargetGroup.Standalone);
        var graphics=PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64);
        bool useDefault=PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64);
        try {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{GraphicsDeviceType.Direct3D11});
            Build(false,true);
        } finally {
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, graphics);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,useDefault);
        }
    }
    [MenuItem("Exhibition/Build Quest Android APK")]
    public static void QuestAndroid() {
        const BuildTarget target=BuildTarget.Android;
        const BuildTargetGroup group=BuildTargetGroup.Android;
        ConfigureOpenXR(group);
        PlayerSettings.SetApplicationIdentifier(group,"org.fieldstudy.glassesstudy");
        PlayerSettings.SetScriptingBackend(group,ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel34;
        PlayerSettings.Android.useCustomKeystore=false;
        PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
        PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Vulkan});
        EditorUserBuildSettings.buildAppBundle=false;
        Build(false,android:true);
    }
    static void ConfigureOpenXR(BuildTargetGroup target) {
        if(!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,out XRGeneralSettingsPerBuildTarget settings)) {
            if(!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets","XR");
            settings=ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(settings,"Assets/XR/PC VR Settings.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey,settings,true);
        }
        if(!settings.HasManagerSettingsForBuildTarget(target))
            settings.CreateDefaultManagerSettingsForBuildTarget(target);
        var general=XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(target);
        general.InitManagerOnStart=false;
        EditorUtility.SetDirty(general);
        var manager=general.AssignedSettings;
        if(!System.Linq.Enumerable.Any(manager.activeLoaders, l=>l is OpenXRLoader) &&
            !XRPackageMetadataStore.AssignLoader(manager,typeof(OpenXRLoader).FullName,target))
            throw new InvalidOperationException("The OpenXR loader could not be assigned for "+target);
        FeatureHelpers.RefreshFeatures(target);
        var xr=OpenXRSettings.GetSettingsForBuildTargetGroup(target);
        var touch=xr?.GetFeature<OculusTouchControllerProfile>();
        if(touch==null) throw new InvalidOperationException("The Touch controller profile is unavailable.");
        touch.enabled=true;
        EditorUtility.SetDirty(touch);
        if(target==BuildTargetGroup.Android) {
            var plus=xr.GetFeature<MetaQuestTouchPlusControllerProfile>();
            plus.enabled=true;EditorUtility.SetDirty(plus);
            var hand=xr.GetFeature<HandInteractionProfile>();
            hand.enabled=true;EditorUtility.SetDirty(hand);
            var quest=xr.GetFeature<MetaQuestFeature>();
            if(quest==null) throw new InvalidOperationException("The standalone Quest feature is unavailable.");
            quest.enabled=true;
            EditorUtility.SetDirty(quest);
        }
        AssetDatabase.SaveAssets();
    }
    static void Build(bool verification,bool questLink=false,bool android=false) {
        if(!File.Exists(Scene)) {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("Exhibition study").AddComponent<ExhibitionStudy>();
            EditorSceneManager.SaveScene(scene,Scene);
        }
        EditorSceneManager.OpenScene(Scene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};
        PlayerSettings.companyName="FieldStudy";PlayerSettings.productName="GlassesStudy";
        PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=720;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed; PlayerSettings.resizableWindow=true;
        PlayerSettings.runInBackground=true;
        // Keep shader variants referenced by dynamically constructed displays in the player.
        foreach(string shader in new[]{"Standard","Unlit/Texture"}) {
            string asset="Assets/Resources/"+shader.Replace("/","")+".mat";
            if(!File.Exists(asset)) AssetDatabase.CreateAsset(new Material(Shader.Find(shader)),asset);
        }
        AssetDatabase.SaveAssets();
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{Scene},locationPathName=android?"Build/Quest/GlassesStudyQuest.apk":questLink?"Build/WindowsVR/GlassesStudyVR.exe":
                verification?"QA/Player/ReplayCheck.exe":"Build/Windows/GlassesStudy.exe",
            extraScriptingDefines=android||questLink?new[]{"EXHIBITION_XR"}:verification?new[]{"EXHIBITION_REPLAY_QA"}:Array.Empty<string>(),
            target=android?BuildTarget.Android:BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Player build "+report.summary.result);
        Debug.Log(android?"Standalone Quest APK built.":questLink?"Quest Link study player built.":"Windows study player built.");
    }
}
