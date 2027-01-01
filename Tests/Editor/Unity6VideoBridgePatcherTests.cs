using System;
using System.Reflection;
using NUnit.Framework;
using WeChatWASM;

public class Unity6VideoBridgePatcherTests
{
    private const string RealSetErrorHandler =
        "var _JS_Video_SetErrorHandler=function(video,ref,onerror){videoInstances[video].onerror=function(evt){((a1,a2)=>dynCall_vii(onerror,a1,a2))(ref,evt.target.error.code);};};";
    private const string RealSetReadyHandler =
        "var _JS_Video_SetReadyHandler=function(video,ref,onready){videoInstances[video].oncanplay=function(){(a1=>dynCall_vi(onready,a1))(ref);};};";
    private const string RealSetSeekedHandler =
        "var _JS_Video_SetSeekedHandler=function(video,ref,onseeked){videoInstances[video].onseeked=function(){var v=videoInstances[video];v.lastUpdateTextureTime=null;(a1=>dynCall_vi(onseeked,a1))(ref);};};";

    private static string Patch(string code)
    {
        var type = typeof(WXConvertCore).Assembly.GetType("WeChatWASM.Unity6VideoBridgePatcher", true);
        try
        {
            return (string)type.GetMethod("Patch", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { code });
        }
        catch (TargetInvocationException exception)
        {
            throw exception.InnerException;
        }
    }

    [Test]
    public void RoutesAllUnity6VideoHandlerExpressionsToSdk()
    {
        string input = "var _JS_Video_Play=window.WXWASMSDK._JS_Video_Play;" +
            RealSetErrorHandler +
            "var _JS_Video_SetMute=window.WXWASMSDK._JS_Video_SetMute;" +
            RealSetReadyHandler +
            RealSetSeekedHandler +
            "var _JS_Video_SetVolume=window.WXWASMSDK._JS_Video_SetVolume;";

        string result = Patch(input);

        foreach (string name in new[] { "_JS_Video_SetErrorHandler", "_JS_Video_SetReadyHandler", "_JS_Video_SetSeekedHandler" })
        {
            StringAssert.Contains($"var {name} = window.WXWASMSDK.{name} ? window.WXWASMSDK.{name} :", result);
        }
        StringAssert.DoesNotContain("videoInstances[video].onerror", result);
        StringAssert.DoesNotContain("videoInstances[video].oncanplay", result);
        StringAssert.DoesNotContain("videoInstances[video].onseeked", result);
        StringAssert.Contains("var _JS_Video_Play=window.WXWASMSDK._JS_Video_Play;", result);
        StringAssert.Contains("var _JS_Video_SetMute=window.WXWASMSDK._JS_Video_SetMute;", result);
        StringAssert.Contains("var _JS_Video_SetVolume=window.WXWASMSDK._JS_Video_SetVolume;", result);
    }

    [Test]
    public void RepeatedPatchIsIdempotent()
    {
        string once = Patch(RealSetErrorHandler + RealSetReadyHandler + RealSetSeekedHandler);
        Assert.That(Patch(once), Is.EqualTo(once));
    }

    [Test]
    public void UnrelatedCodeIsUnchanged()
    {
        const string input = "var _JS_Video_Create=window.WXWASMSDK._JS_Video_Create;var foo=function(){return 1;};";
        Assert.That(Patch(input), Is.EqualTo(input));
    }

    [Test]
    public void UnsupportedTerminatorFailsExplicitly()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Patch("var _JS_Video_SetErrorHandler=function(a){return a;} , next=1;"));
    }
}
