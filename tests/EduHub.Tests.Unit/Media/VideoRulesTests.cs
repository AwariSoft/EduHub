using EduHub.Services.Media;

namespace EduHub.Tests.Unit.Media;

public class VideoRulesTests
{
    private static readonly byte[] Mp4Head = [0x00, 0x00, 0x00, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'i', (byte)'s', (byte)'o', (byte)'m'];
    private static readonly byte[] WebMHead = [0x1A, 0x45, 0xDF, 0xA3, 0x01, 0x00, 0x00, 0x00];

    [Theory]
    [InlineData("video/mp4", ".mp4")]
    [InlineData("video/webm", ".webm")]
    public void Allowed_types_map_to_a_server_extension(string contentType, string extension)
    {
        Assert.Equal(extension, VideoRules.ExtensionFor(contentType));
    }

    [Theory]
    [InlineData("video/avi")]
    [InlineData("application/x-msdownload")]
    [InlineData("image/jpeg")]
    [InlineData("")]
    [InlineData(null)]
    public void Other_types_are_rejected(string? contentType)
    {
        Assert.Null(VideoRules.ExtensionFor(contentType));
    }

    [Fact]
    public void Mp4_content_is_accepted_when_ftyp_is_at_offset_four()
    {
        Assert.True(VideoRules.MatchesContent(VideoRules.Mp4, Mp4Head));
    }

    [Fact]
    public void Mp4_declared_but_webm_content_is_rejected()
    {
        Assert.False(VideoRules.MatchesContent(VideoRules.Mp4, WebMHead));
    }

    [Fact]
    public void Mp4_check_rejects_short_or_renamed_content()
    {
        Assert.False(VideoRules.MatchesContent(VideoRules.Mp4, new byte[] { 0x00, 0x00, 0x00 }));
        Assert.False(VideoRules.MatchesContent(VideoRules.Mp4, "MZ\0\0this is an executable"u8.ToArray()));
    }

    [Fact]
    public void Webm_content_is_accepted_when_ebml_header_is_present()
    {
        Assert.True(VideoRules.MatchesContent(VideoRules.WebM, WebMHead));
    }

    [Fact]
    public void Webm_check_rejects_mp4_and_text_content()
    {
        Assert.False(VideoRules.MatchesContent(VideoRules.WebM, Mp4Head));
        Assert.False(VideoRules.MatchesContent(VideoRules.WebM, "<html>"u8.ToArray()));
    }

    [Fact]
    public void Unknown_declared_type_never_matches()
    {
        Assert.False(VideoRules.MatchesContent("video/avi", Mp4Head));
    }

    [Fact]
    public void Generated_blob_names_are_unique_and_use_only_the_given_extension()
    {
        var first = VideoRules.NewBlobName(".mp4");
        var second = VideoRules.NewBlobName(".mp4");

        Assert.NotEqual(first, second);
        Assert.Matches("^[0-9a-f]{32}\\.mp4$", first);
    }

    [Fact]
    public void Playback_window_is_stable_within_a_bucket_and_moves_at_the_boundary()
    {
        var early = new DateTimeOffset(2026, 11, 27, 10, 5, 0, TimeSpan.Zero);
        var late = new DateTimeOffset(2026, 11, 27, 11, 59, 59, TimeSpan.Zero);
        var next = new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

        var a = PlaybackWindow.For(early, 120);
        var b = PlaybackWindow.For(late, 120);
        var c = PlaybackWindow.For(next, 120);

        Assert.Equal(new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero), a.StartsAtUtc);
        Assert.Equal(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero), a.ExpiresAtUtc);
        Assert.Equal(a, b);
        Assert.Equal(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero), c.StartsAtUtc);
    }

    [Fact]
    public void Issued_url_is_valid_at_the_moment_it_is_issued()
    {
        var now = new DateTimeOffset(2026, 11, 27, 11, 59, 0, TimeSpan.Zero);

        var window = PlaybackWindow.For(now, 120);

        Assert.True(window.StartsAtUtc <= now && now < window.ExpiresAtUtc);
    }

    [Fact]
    public void Zero_bucket_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PlaybackWindow.For(DateTimeOffset.UtcNow, 0));
    }
}
