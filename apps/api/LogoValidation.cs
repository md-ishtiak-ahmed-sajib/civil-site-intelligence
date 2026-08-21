namespace CivilSite.Api;

public static class LogoValidation
{
    public const int MaximumBytes = 2 * 1024 * 1024;
    public const int MaximumDimension = 4096;
    public const int MaximumPixels = 16_000_000;

    public static string Validate(ReadOnlySpan<byte> content)
    {
        var contentType = GetContentType(content);
        var dimensions = contentType == "image/png" ? PngDimensions(content) : JpegDimensions(content);
        if (dimensions.Width <= 0 || dimensions.Height <= 0
            || dimensions.Width > MaximumDimension || dimensions.Height > MaximumDimension
            || (long)dimensions.Width * dimensions.Height > MaximumPixels)
            throw new ArgumentException($"The company logo must be no larger than {MaximumDimension}×{MaximumDimension} pixels.");
        return contentType;
    }

    public static string GetContentType(ReadOnlySpan<byte> content)
    {
        if (content.Length >= 8 && content[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }))
            return "image/png";
        if (content.Length >= 3 && content[..3].SequenceEqual(new byte[] { 0xff, 0xd8, 0xff }))
            return "image/jpeg";
        throw new ArgumentException("The company logo must be a PNG or JPEG image.");
    }

    private static (int Width, int Height) PngDimensions(ReadOnlySpan<byte> content)
    {
        if (content.Length < 24 || !content.Slice(12, 4).SequenceEqual("IHDR"u8))
            throw new ArgumentException("The PNG logo header is invalid.");
        return (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(content.Slice(16, 4)),
            System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(content.Slice(20, 4)));
    }

    private static (int Width, int Height) JpegDimensions(ReadOnlySpan<byte> content)
    {
        var offset = 2;
        while (offset + 4 <= content.Length)
        {
            if (content[offset++] != 0xff) continue;
            var marker = content[offset++];
            while (marker == 0xff && offset < content.Length) marker = content[offset++];
            if (marker is 0xd8 or 0xd9) continue;
            if (offset + 2 > content.Length) break;
            var length = System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(content.Slice(offset, 2));
            if (length < 2 || offset + length > content.Length) break;
            if (marker is 0xc0 or 0xc1 or 0xc2 or 0xc3 or 0xc5 or 0xc6 or 0xc7 or 0xc9 or 0xca or 0xcb or 0xcd or 0xce or 0xcf)
            {
                if (length < 7) break;
                return (
                    System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(content.Slice(offset + 5, 2)),
                    System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(content.Slice(offset + 3, 2)));
            }
            offset += length;
        }
        throw new ArgumentException("The JPEG logo header is invalid.");
    }
}
