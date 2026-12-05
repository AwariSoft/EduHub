using EduHub.Services.Courses;
using EduHub.Web.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace EduHub.Tests.Unit.Courses;

public class CourseThumbnailTests
{
    [Theory]
    [InlineData("fake.png")]
    [InlineData("fake.jpg")]
    [InlineData("fake.svg")]
    public async Task RejectsNonImageContent(string name)
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.ContentRootPath.Returns(Path.GetTempPath());
        var store = new CourseThumbnailStore(env, new ConfigurationBuilder().Build());
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("<script>not an image</script>"));
        var file = new FormFile(stream, 0, stream.Length, "Thumbnail", name);
        await Assert.ThrowsAsync<System.ComponentModel.DataAnnotations.ValidationException>(() => store.SaveAsync(file, default));
    }

    [Fact]
    public void StorageKeysRejectPathTraversal()
    {
        Assert.True(CourseThumbnailKey.IsValid(CourseThumbnailKey.New()));
        Assert.False(CourseThumbnailKey.IsValid("../secret.png"));
        Assert.False(CourseThumbnailKey.IsValid("C:\\secret.png"));
    }
}
