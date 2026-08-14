namespace CivilSite.Api;

public static class LogoValidation
{
    public const int MaximumBytes = 2 * 1024 * 1024;

    public static string GetContentType(ReadOnlySpan<byte> content)
    {
        if (content.Length >= 8 && content[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }))
            return "image/png";
        if (content.Length >= 3 && content[..3].SequenceEqual(new byte[] { 0xff, 0xd8, 0xff }))
            return "image/jpeg";
        throw new ArgumentException("The company logo must be a PNG or JPEG image.");
    }
}
