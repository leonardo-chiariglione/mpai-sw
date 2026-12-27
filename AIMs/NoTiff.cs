using System.Runtime.CompilerServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Tiff;

// NO TIFF PICTURES ARE READ (2026-12-27, the security analysis; GHSA-v76p-62qx-wwq2): the TIFF reader of ImageSharp 3.1.11 writes out of bounds, the corrected version needs a licence, and
// nothing here uses TIFF. A TIFF is recognised by its content, whatever its name, so its reader is replaced: the PNG reader refuses it.
// Compiled into each AIM that reads pictures (there is no library), so that it holds as soon as any of them is loaded.
internal static class NoTiff
{
#pragma warning disable CA2255
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Init() => Configuration.Default.ImageFormatsManager.SetDecoder(TiffFormat.Instance, PngDecoder.Instance);
}
