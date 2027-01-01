#if UNITY_WEBGL

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BuildHelper.Workflows;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.WebGL;

public class BuildWebGlPlatForm : BaseBuildPlatForm
{
    public override async Task SetUpAndBuild(IBuildInformation baseData)
    {
        await base.SetUpAndBuild(baseData);
        var data = (BuildWebGlInformation)baseData;
        this.SetOrientation(data.IsLandScape);

        if (data.data.stripCode)
        {
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.FromBuildTargetGroup(BuildTargetGroup.WebGL), ManagedStrippingLevel.High);
        }
        else
        {
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.FromBuildTargetGroup(BuildTargetGroup.WebGL), ManagedStrippingLevel.Minimal);
        }

        this.SetupOptional(data.data.scriptDefinition);
        //auto profile
        EditorUserBuildSettings.connectProfiler = data.IsDevelopment();
        this.SetScriptDefineSymbols(NamedBuildTarget.WebGL, data.data.scriptDefinition.Split(";"));
        var il2CppCodeGeneration = data.data.OptimizeSizeBuild() ? Il2CppCodeGeneration.OptimizeSize : Il2CppCodeGeneration.OptimizeSpeed;
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, il2CppCodeGeneration);

        var buildPlayerOptions = new BuildPlayerOptions
        {
            scenes           = this.LoadSceneOnPath(),
            target           = BuildTarget.WebGL,
            options          = BuildOptions.None,
            locationPathName = $"{CommonServicesHelper.GetBuildPath(data.data.outputFileName, "webgl")}",
            targetGroup      = BuildTargetGroup.WebGL
        };

        this.PreprocessBuild(data);
        FirebaseWebGlSetup.GenerateJsPre(data.data.scriptDefinition);
        var buildResult = BuildPipeline.BuildPlayer(buildPlayerOptions);

        if (buildResult.summary.result != BuildResult.Succeeded)
        {
            throw new Exception("Build Android Failed");
        }

        await this.AfterBuild(data);
        BuildCmd.WriteReport(buildResult);
        CommonServicesHelper.LogMessage(buildResult.summary.result != BuildResult.Succeeded ? "Build failed" : "Build succeeded");
        CommonServicesHelper.LogMessage("Build Webgl Done");
    }

    protected override void SetAllGroupsToLZMA() { }

    // Thêm vào scriptDefinition của Jenkins để bật. Đọc lúc chạy chứ không dùng #if,
    // vì file này đã biên dịch xong trước khi symbol từ Jenkins được set
    private const string BrotliSymbol     = "WEBGL_BROTLI";      // file nhỏ hơn Gzip, build lâu hơn
    private const string LtoSymbol        = "WEBGL_LTO";         // code nhỏ hơn, build lâu hơn nhiều
    private const string NoFallbackSymbol = "WEBGL_NO_FALLBACK"; // vào game nhanh hơn, nhưng host phải trả đúng header Content-Encoding

    private void SetupOptional(string scriptDefinition)
    {
        var symbols       = scriptDefinition.Split(';').Select(x => x.Trim()).ToArray();
        var useBrotli     = symbols.Contains(BrotliSymbol);
        var useLto        = symbols.Contains(LtoSymbol);
        var useNoFallback = symbols.Contains(NoFallbackSymbol);

        PlayerSettings.WebGL.compressionFormat     = useBrotli ? WebGLCompressionFormat.Brotli : WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = !useNoFallback;
        PlayerSettings.runInBackground             = true;
        PlayerSettings.WebGL.powerPreference       = WebGLPowerPreference.HighPerformance;
        PlayerSettings.WebGL.dataCaching           = true;
        PlayerSettings.WebGL.exceptionSupport      = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        UserBuildSettings.codeOptimization         = useLto ? WasmCodeOptimization.DiskSizeLTO : WasmCodeOptimization.DiskSize;
#if UNITY_6000_0_OR_NEWER
        // PlayerSettings.WebGL.webAssemblyTable  = true;
        // PlayerSettings.WebGL.webAssemblyBigInt = true;
#endif

#if DISABLE_COMPRESS
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; // Disable compression for FBInstant game
        PlayerSettings.WebGL.decompressionFallback = false; // Disable compression for FBInstant game
        PlayerSettings.runInBackground = false; 
        //UserBuildSettings.codeOptimization = WasmCodeOptimization.DiskSize;
#endif
#if UNITY_2022_1_OR_NEWER
        PlayerSettings.WebGL.initialMemorySize = 64;
#endif
#if WEBGL_PRODCTION
    PlayerSettings.WebGL.showDiagnostics = false;
    PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
#endif

        CommonServicesHelper.LogMessage(
            $"WebGL: {PlayerSettings.WebGL.compressionFormat}, {UserBuildSettings.codeOptimization}, decompressionFallback={PlayerSettings.WebGL.decompressionFallback}");
    }
}

#endif