using System.Text;

namespace BlazorHtmlEditor.Internal;

internal static class ValueTransport
{
    public const int LargeValueBytes = 16 * 1024;

    public static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    public static bool IsLarge(string value) => value.Length > LargeValueBytes || Utf8.GetByteCount(value) > LargeValueBytes;

    public static byte[] Encode(string value) => Utf8.GetBytes(value);

    public static string Decode(byte[] bytes, int count) => Utf8.GetString(bytes, 0, count);
}
