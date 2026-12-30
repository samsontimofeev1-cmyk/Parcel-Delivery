#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ParcelDelivery.Editor
{
    [InitializeOnLoad]
    public static class ParcelBuild
    {
        const string ScenePath="Assets/Scenes/Main.unity";
        static ParcelBuild(){
            EditorApplication.delayCall+=FirstImport;
        }
        static void FirstImport(){
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(EditorPrefs.GetBool("ParcelUnitySetup_v1_"+Application.dataPath,false))return;
            EditorPrefs.SetBool("ParcelUnitySetup_v1_"+Application.dataPath,true);
            ApplyProjectSettings();
            // The included scene contains the native bootstrap. Preserve existing open work.
            var active=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(string.IsNullOrEmpty(active.path))EditorSceneManager.OpenScene(ScenePath);
        }
        [MenuItem("Parcel Delivery/Open main scene")]
        public static void Open(){
            if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);
        }
        [MenuItem("Parcel Delivery/Configure Android")]
        public static void ApplyProjectSettings(){
            PlayerSettings.companyName="Parcel Delivery";
            PlayerSettings.productName="Развозка посылок";
            PlayerSettings.bundleVersion="0.1.0";
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait=false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
            PlayerSettings.allowedAutorotateToLandscapeLeft=true;
            PlayerSettings.allowedAutorotateToLandscapeRight=true;
            PlayerSettings.runInBackground=false;
            PlayerSettings.colorSpace=ColorSpace.Gamma;
            if(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android)){
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"org.parceldelivery.game");
                PlayerSettings.Android.bundleVersionCode=1;
                PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel24;
                PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevelAuto;
                PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
                PlayerSettings.Android.useCustomKeystore=false;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
                
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.OpenGLES3});
            }
            // Legacy input is used for touchscreen and keyboard, no additional package required.
            var settings=AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if(settings.Length>0){var so=new SerializedObject(settings[0]);var p=so.FindProperty("activeInputHandler");if(p!=null){p.intValue=0;so.ApplyModifiedProperties();}}
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Parcel/AppIcon.png");
            if(icon!=null&&BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android)){int[] sizes=PlayerSettings.GetIconSizes(NamedBuildTarget.Android,IconKind.Application);if(sizes!=null&&sizes.Length>0){var icons=new Texture2D[sizes.Length];for(int i=0;i<icons.Length;i++)icons[i]=icon;PlayerSettings.SetIcons(NamedBuildTarget.Android,icons,IconKind.Application);}}
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            AssetDatabase.SaveAssets();
            Debug.Log("Parcel Delivery: Android configuration ready.");
        }
        [MenuItem("Parcel Delivery/Build Android APK")]
        public static void BuildAndroid(){
            ApplyProjectSettings();
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android)){
                EditorUtility.DisplayDialog("Android Build Support отсутствует","Установи Android Build Support, Android SDK & NDK Tools и OpenJDK через Unity Hub.","OK");
                return;
            }
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android){
                if(!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android,BuildTarget.Android)){Debug.LogError("Android platform switch failed");return;}
            }
            string path=EditorUtility.SaveFilePanel("Сохранить APK",Directory.GetCurrentDirectory(),"Parcel_Delivery_Unity","apk");
            if(string.IsNullOrEmpty(path))return;
            EditorUserBuildSettings.buildAppBundle=false;
            var options=new BuildPlayerOptions {scenes=new[]{ScenePath},locationPathName=path,target=BuildTarget.Android,options=BuildOptions.Development};
            BuildReport report=BuildPipeline.BuildPlayer(options);
            if(report.summary.result==BuildResult.Succeeded)EditorUtility.DisplayDialog("Готово","APK собран: "+path,"OK");
            else Debug.LogError("APK build failed: "+report.summary.result);
        }
        // User can also call this from batch mode with an installed, licensed Unity Editor.
        public static void BuildAndroidBatch(){
            ApplyProjectSettings();
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android,BuildTarget.Android))throw new System.Exception("Android Build Support required");
            EditorUserBuildSettings.buildAppBundle=false;
            Directory.CreateDirectory("Build");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName="Build/Parcel_Delivery.apk",target=BuildTarget.Android,options=BuildOptions.Development});
            if(report.summary.result!=BuildResult.Succeeded)throw new System.Exception("Build failed: "+report.summary.result);
        }
    }
}
#endif
