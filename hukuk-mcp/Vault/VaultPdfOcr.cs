using System.Buffers.Binary;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.Versioning;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Graphics.Operations;
using UglyToad.PdfPig.Graphics.Operations.SpecialGraphicsState;
using UglyToad.PdfPig.Tokens;

namespace AcikDava.HukukMcp;

internal sealed class VaultPdfOcr(VaultOcrApproval approval)
{
    private const int MaximumPagesPerCall = 8;
    private const int MaximumPixels = 16_000_000;
    private const int MaximumPageText = 20_000;
    private static readonly TimeSpan CallBudget = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan PageBudget = TimeSpan.FromSeconds(6);
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly long started = Stopwatch.GetTimestamp();
    private int pages;

    internal string Read(PdfDocument pdf, Page page, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var remaining = CallBudget - Stopwatch.GetElapsedTime(started);
        if (!OperatingSystem.IsWindows() || pages >= MaximumPagesPerCall || remaining <= TimeSpan.Zero)
            return "";
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(remaining < PageBudget ? remaining : PageBudget);
        try
        {
            var image = FindPageImage(pdf, page);
            if (image.IsEmpty)
                return "";
            pages++;
            // Leptonica's Windows JPEG memory decoder can use a temporary file.
            // A BMP frame uses its direct memory decoder, including when TEMP is absent.
            using var jpeg = new MemoryStream(image.ToArray(), writable: false);
            using var bmp = RenderBmp(jpeg);
            return DocumentText.Clean(Recognize(bmp.GetBuffer().AsMemory(0, (int)bmp.Length), deadline.Token)
                .GetAwaiter().GetResult()).Normalize();
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return "";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException or
            InvalidOperationException or FormatException or ArgumentException or NotSupportedException)
        {
            return "";
        }
    }

    [SupportedOSPlatform("windows")]
    private static MemoryStream RenderBmp(MemoryStream source)
    {
        using var decoded = Image.FromStream(source, useEmbeddedColorManagement: false, validateImageData: true);
        var output = new MemoryStream();
        try
        {
            decoded.Save(output, ImageFormat.Bmp);
            return output;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    private static ReadOnlyMemory<byte> FindPageImage(PdfDocument pdf, Page page)
    {
        if (page.Rotation.Value != 0 || page.Letters.Count != 0 || page.Paths.Count != 0 ||
            page.Dictionary.TryGet(NameToken.Create("Annots"), out _) || !HasVisibleImageOnly(pdf, page))
            return ReadOnlyMemory<byte>.Empty;
        var images = page.GetImages().Take(2).ToArray();
        if (images.Length != 1)
            return ReadOnlyMemory<byte>.Empty;

        var image = images[0];
        var bounds = image.BoundingBox;
        var crop = page.CropBox.Bounds;
        if (image.IsImageMask || image.MaskImage is not null || Math.Abs(bounds.Rotation) > 1 ||
            bounds.BottomLeft.X > bounds.BottomRight.X || bounds.BottomLeft.Y > bounds.TopLeft.Y ||
            bounds.Left < crop.Left - 0.01 || bounds.Bottom < crop.Bottom - 0.01 ||
            bounds.Right > crop.Right + 0.01 || bounds.Top > crop.Top + 0.01 ||
            bounds.Width < page.Width * 0.85 || bounds.Height < page.Height * 0.85 ||
            bounds.Width > page.Width * 1.1 || bounds.Height > page.Height * 1.1 ||
            (long)image.WidthInSamples * image.HeightInSamples > MaximumPixels ||
            !JpegMatchesSamples(image.RawBytes, image.WidthInSamples, image.HeightInSamples))
            return ReadOnlyMemory<byte>.Empty;
        return image.RawMemory;
    }

    private static bool HasVisibleImageOnly(PdfDocument pdf, Page page)
    {
        InvokeNamedXObject? draw = null;
        foreach (var operation in page.Operations)
        {
            if (operation is InvokeNamedXObject invocation && draw is null)
                draw = invocation;
            else if (operation is not (Push or Pop or ModifyCurrentTransformationMatrix))
                return false;
        }
        return draw is not null && page.Dictionary.TryGet(NameToken.Create("Resources"), out var resource) &&
            Resolve(resource) is DictionaryToken resources && resources.TryGet(NameToken.Create("XObject"), out var xobject) &&
            Resolve(xobject) is DictionaryToken namedObjects && namedObjects.TryGet(draw.Name, out var named) &&
            Resolve(named) is StreamToken stream &&
            stream.StreamDictionary.TryGet<NameToken>(NameToken.Create("Subtype"), out var subtype) &&
            subtype.Equals(NameToken.Create("Image")) &&
            !stream.StreamDictionary.TryGet(NameToken.Create("OC"), out _);

        IToken Resolve(IToken token) => token is IndirectReferenceToken reference ? pdf.Structure.GetObject(reference.Data).Data : token;
    }

    private static bool JpegMatchesSamples(ReadOnlySpan<byte> bytes, int width, int height)
    {
        if (width is < 32 or > 6000 || height is < 32 or > 6000 ||
            bytes.Length < 12 || bytes[0] != 0xff || bytes[1] != 0xd8 ||
            bytes[^2] != 0xff || bytes[^1] != 0xd9)
            return false;
        // Check dimensions from the decoder's own frame header before passing the image on.
        for (int offset = 2; offset + 4 <= bytes.Length;)
        {
            if (bytes[offset++] != 0xff)
                return false;
            while (offset < bytes.Length && bytes[offset] == 0xff)
                offset++;
            if (offset + 3 > bytes.Length)
                return false;
            var marker = bytes[offset++];
            var segmentSize = BinaryPrimitives.ReadUInt16BigEndian(bytes[offset..]);
            if (segmentSize < 2 || segmentSize > bytes.Length - offset || marker is 0xda or 0xd9)
                return false;
            if (marker is 0xc0 or 0xc1 or 0xc2)
                return segmentSize >= 8 && bytes[offset + 2] == 8 &&
                    BinaryPrimitives.ReadUInt16BigEndian(bytes[(offset + 3)..]) == height &&
                    BinaryPrimitives.ReadUInt16BigEndian(bytes[(offset + 5)..]) == width;
            offset += segmentSize;
        }
        return false;
    }

    private async Task<string> Recognize(ReadOnlyMemory<byte> image, CancellationToken cancellation)
    {
        using var engine = VaultOcrApproval.OpenVerified(approval.EnginePath, approval.EngineSha256, cancellation);
        using var model = VaultOcrApproval.OpenVerified(approval.TurkishModelPath, approval.TurkishModelSha256, cancellation);
        var start = new ProcessStartInfo
        {
            FileName = approval.EnginePath,
            WorkingDirectory = Path.GetDirectoryName(approval.EnginePath)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Utf8
        };
        foreach (var argument in new[] { "stdin", "stdout", "--tessdata-dir", Path.GetDirectoryName(approval.TurkishModelPath)!,
            "-l", "tur", "--oem", "1", "--psm", "3" })
            start.ArgumentList.Add(argument);
        start.Environment.Clear();
        if (OperatingSystem.IsWindows())
            start.Environment["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        start.Environment["OMP_THREAD_LIMIT"] = "1";

        using var process = Process.Start(start) ?? throw new IOException();
        try
        {
            var output = ReadOutput(process.StandardOutput, cancellation);
            var diagnostics = process.StandardError.BaseStream.CopyToAsync(Stream.Null, cancellation);
            await using (var input = process.StandardInput.BaseStream)
                await input.WriteAsync(image, cancellation);
            await Task.WhenAll(output, diagnostics, process.WaitForExitAsync(cancellation));
            return process.ExitCode == 0 ? await output : "";
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
    }

    private static async Task<string> ReadOutput(StreamReader reader, CancellationToken cancellation)
    {
        var text = new StringBuilder();
        var buffer = new char[1024];
        var overflow = false;
        while (await reader.ReadAsync(buffer.AsMemory(), cancellation) is var length && length > 0)
        {
            overflow |= text.Length + length > MaximumPageText;
            if (!overflow)
                text.Append(buffer, 0, length);
        }
        return overflow ? "" : text.ToString();
    }
}
