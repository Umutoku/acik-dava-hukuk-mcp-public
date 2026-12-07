namespace AcikDava.HukukMcp;

internal static class BoundedResponseBody
{
    internal static async Task<byte[]> Read(HttpResponseMessage response, int maxBytes, CancellationToken token)
    {
        if (response.Content.Headers.ContentLength > maxBytes)
        {
            throw TooLarge();
        }

        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var result = new MemoryStream();
        var buffer = new byte[16384];
        int count;
        while ((count = await stream.ReadAsync(buffer, token)) > 0)
        {
            if (result.Length + count > maxBytes)
            {
                throw TooLarge();
            }

            result.Write(buffer, 0, count);
        }

        return result.ToArray();
    }

    private static ResearchFailure TooLarge() => new("too-large", ResearchMessages.Get(ResearchMessages.ResponseTooLarge));
}
