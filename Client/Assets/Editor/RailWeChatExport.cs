#if TUANJIE_1_11_OR_NEWER && MINIGAME_SUBPLATFORM_WEIXIN
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using WeChatWASM;

public static class RailWeChatExport
{
    public static void Build()
    {
        string output=Environment.GetEnvironmentVariable("LEIDIAN_WX_OUTPUT");
        if(string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Missing LEIDIAN_WX_OUTPUT");
        var config=WXConvertCore.config;
        config.ProjectConf.DST=Path.GetFullPath(output);
        config.ProjectConf.relativeDST=Path.GetRelativePath(Path.GetFullPath("."),config.ProjectConf.DST);
        config.ProjectConf.Appid=Environment.GetEnvironmentVariable("LEIDIAN_WX_APPID") ?? "touristappid";
        config.ProjectConf.Orientation=(WXScreenOritation)1;
        config.ProjectConf.assetLoadType=1;
        config.ProjectConf.compressDataPackage=true;
        PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait=false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
        PlayerSettings.WebGL.exceptionSupport=WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        var result=WXConvertCore.DoExport();
        if(result!=WXConvertCore.WXExportError.SUCCEED) throw new Exception("WeChat exporter returned "+result);
    }
}
#endif
