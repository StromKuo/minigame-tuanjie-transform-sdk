#if UNITY_6000_0_OR_NEWER
using System;
using System.Text;
using System.Text.RegularExpressions;

namespace WeChatWASM
{
    // Unity 6 (Emscripten) emits several _JS_Video_* handlers (e.g. SetErrorHandler,
    // SetReadyHandler, SetSeekedHandler) as `var _JS_Video_* = function(...) { ... };`
    // expressions, which ReplaceOrRemoveFunctionsWithPrefix (scanning `function `) misses.
    // Leaving them unpatched makes them index the framework's empty videoInstances map
    // instead of WXWASMSDK's internal map, throwing TypeError on VideoPlayer.Prepare().
    internal static class Unity6VideoBridgePatcher
    {
        private static readonly Regex VideoFunctionExpressionRegex =
            new Regex(@"\bvar\s+(_JS_Video_[A-Za-z0-9_]+)\s*=\s*function\s*\(", RegexOptions.Compiled);

        internal static string Patch(string code)
        {
            if (string.IsNullOrEmpty(code))
                return code;

            MatchCollection matches = VideoFunctionExpressionRegex.Matches(code);
            if (matches.Count == 0)
                return code;

            var output = new StringBuilder(code.Length);
            int lastIndex = 0;

            foreach (Match match in matches)
            {
                if (match.Index < lastIndex)
                    continue;

                string funcName = match.Groups[1].Value;
                int end = WXConvertCore.SeekFunctionEnd(code, match.Index + match.Length - 1);
                if (end >= code.Length || code[end] != ';')
                    throw new InvalidOperationException($"Unsupported Unity 6 video handler shape: {funcName}.");

                output.Append(code, lastIndex, match.Index - lastIndex);
                output.Append(
                    $"var {funcName} = window.WXWASMSDK.{funcName} ? window.WXWASMSDK.{funcName} : () => console.warn(\"unimplemented:{funcName}\", jsStackTrace());");
                lastIndex = end + 1;
            }

            if (lastIndex < code.Length)
                output.Append(code, lastIndex, code.Length - lastIndex);

            return output.ToString();
        }
    }
}
#endif
