using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Kickback
{
    public static class Make
    {
        public static void Prepare()
        {
            foreach(string name in new[]{"Works","Horizon","Strata","Vista"})
            {
                var t=(TextureImporter)AssetImporter.GetAtPath("Assets/Resources/"+name+".png");
                var wrap=name=="Works"||name=="Vista"?TextureWrapMode.Clamp:TextureWrapMode.Mirror;
                if(t.npotScale==TextureImporterNPOTScale.None && t.textureCompression==TextureImporterCompression.Uncompressed &&
                    t.alphaIsTransparency==(name=="Works") && t.wrapMode==wrap && t.mipmapEnabled)continue;
                t.npotScale=TextureImporterNPOTScale.None;
                t.textureCompression=TextureImporterCompression.Uncompressed;
                t.alphaIsTransparency=name=="Works";
                t.wrapMode=wrap;
                t.mipmapEnabled=true;
                t.SaveAndReimport();
            }
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Canyon URP.asset");
            if(!pipeline)
            {
                var data=ScriptableObject.CreateInstance<Renderer2DData>();
                AssetDatabase.CreateAsset(data,"Assets/Canyon 2D.asset");
                pipeline=UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(pipeline,"Assets/Canyon URP.asset");
            }
            pipeline.msaaSampleCount=4;
            pipeline.supportsHDR=false;
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline=pipeline;
            QualitySettings.renderPipeline=pipeline;
            QualitySettings.antiAliasing=4;
            QualitySettings.vSyncCount=0;
            PlayerSettings.companyName="Kickback";
            PlayerSettings.productName="KICKBACK";
            PlayerSettings.defaultScreenWidth=1600;
            PlayerSettings.defaultScreenHeight=900;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution=false;
            PlayerSettings.resizableWindow=true;
            PlayerSettings.runInBackground=false;
            PlayerSettings.SplashScreen.show=false;
            PlayerSettings.visibleInBackground=true;
            PlayerSettings.colorSpace=ColorSpace.Gamma;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{GraphicsDeviceType.Direct3D11});
            AssetDatabase.SaveAssets();
            PhysicsTests.Run();
            WeaponTests.Run();
        }
        [MenuItem("Kickback/Build Windows")]
        public static void Build()
        {
            Prepare();
            const string path="Assets/Redline.unity";
            if(!File.Exists(path))
            {
                var s=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var root=new GameObject("Redline Refinery");
                root.AddComponent(Type.GetType("Kickback.Playground, Assembly-CSharp",true));
                root.AddComponent<Arsenal>();
                root.AddComponent<Hostiles>();
                root.AddComponent<Pilot>();
                EditorSceneManager.SaveScene(s,path);
            }
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(path,true)};
            string dest=Environment.GetEnvironmentVariable("KICKBACK_BUILD")??"Build/KICKBACK.exe";
            var report=BuildPipeline.BuildPlayer(new[]{path},dest,BuildTarget.StandaloneWindows64,BuildOptions.None);
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception("KICKBACK build failed.");
        }
    }
}
