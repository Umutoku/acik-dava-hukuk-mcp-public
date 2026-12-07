using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal static class FinlexAkn
{
    internal const string FinnishVersion = "fin@";
    internal const int MaximumBytes = 1024 * 1024;
    private const string ApiPrefix = "/finlex/avoindata/v1";
    private const string MediaType = "application/xml";
    internal static readonly XNamespace Namespace = "http://docs.oasis-open.org/legaldocml/ns/akn/3.0";

    internal static Uri Address(string workPath) =>
        new($"https://{OfficialBudgetHosts.FinlexOpenData}{ApiPrefix}{workPath}/{Uri.EscapeDataString(FinnishVersion)}");

    internal static async Task<byte[]> Fetch(OfficialTransport transport, string workPath, Action authorize, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Address(workPath));
        request.Headers.Accept.ParseAdd(MediaType);
        request.Headers.AcceptEncoding.ParseAdd("gzip");
        return await transport.Fetch(request, MaximumBytes, MediaType, cancellation, authorize);
    }

    internal static (XElement Document, byte[] Xml) Read(byte[] bytes, string documentType, Func<ResearchFailure> changed)
    {
        try
        {
            var xml = Decode(bytes);
            using var stream = new MemoryStream(xml, writable: false);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaximumBytes
            });
            var root = XDocument.Load(reader).Root;
            if (root?.Name != Namespace + "akomaNtoso")
                throw changed();
            return (One(root, documentType, changed), xml);
        }
        catch (Exception error) when (error is XmlException or InvalidDataException)
        {
            throw changed();
        }
    }

    internal static XElement One(XElement parent, string name, Func<ResearchFailure> changed) =>
        parent.Elements(Namespace + name).Take(2).ToArray() is [var value] ? value : throw changed();

    internal static string? Value(XElement parent, string name, Func<ResearchFailure> changed) =>
        (string?)One(parent, name, changed).Attribute("value");

    internal static (XElement Work, XElement Expression) Identity(XElement document, string path, string number,
        string subtype, Func<ResearchFailure> changed)
    {
        var identification = One(One(document, "meta", changed), "identification", changed);
        var work = One(identification, "FRBRWork", changed);
        var expression = One(identification, "FRBRExpression", changed);
        if (Value(work, "FRBRuri", changed) != path ||
            Value(work, "FRBRcountry", changed) != "fi" ||
            Value(work, "FRBRsubtype", changed) != subtype ||
            Value(work, "FRBRnumber", changed) != number ||
            Value(expression, "FRBRuri", changed) != $"{path}/{FinnishVersion}" ||
            (string?)One(expression, "FRBRlanguage", changed).Attribute("language") != "fin")
            throw changed();
        return (work, expression);
    }

    internal static string? Date(XElement parent, string name, Func<ResearchFailure> changed)
    {
        var values = parent.Elements(Namespace + "FRBRdate").Where(element => (string?)element.Attribute("name") == name)
            .Take(2).ToArray();
        return values.Length switch
        {
            0 => null,
            1 => (string?)values[0].Attribute("date") ?? throw changed(),
            _ => throw changed()
        };
    }

    private static byte[] Decode(byte[] bytes)
    {
        if (bytes.Length > MaximumBytes)
            throw new ResearchFailure("too-large", ResearchMessages.Get(ResearchMessages.ResponseTooLarge));
        if (bytes is not [0x1f, 0x8b, ..])
            return bytes;

        using var input = new MemoryStream(bytes, writable: false);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int count;
        while ((count = gzip.Read(buffer)) > 0)
        {
            if (output.Length + count > MaximumBytes)
                throw new ResearchFailure("too-large", ResearchMessages.Get(ResearchMessages.ResponseTooLarge));
            output.Write(buffer, 0, count);
        }
        return output.ToArray();
    }
}
