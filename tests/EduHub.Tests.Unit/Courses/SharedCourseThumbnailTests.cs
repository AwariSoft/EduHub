using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using EduHub.Services.Courses;
using EduHub.Web.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SkiaSharp;

namespace EduHub.Tests.Unit.Courses;

public class SharedCourseThumbnailTests
{
    [Fact]
    public async Task LocalRoundTripAndDiscardPreserveDefaultBehavior()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var env = Substitute.For<IWebHostEnvironment>();
            env.ContentRootPath.Returns(root);
            var store = new CourseThumbnailStore(env, new ConfigurationBuilder().Build());
            using var input = MakePng();
            var key = await store.SaveAsync(new FormFile(input, 0, input.Length, "Thumbnail", "cover.png"), default);
            Assert.True(CourseThumbnailKey.IsValid(key));
            await using (var read = await store.OpenReadAsync(key, default))
            {
                Assert.NotNull(read);
                Assert.True(read!.Length > 0);
            }
            await store.DiscardUncommittedAsync(key);
            Assert.Null(await store.OpenReadAsync(key, default));
            Assert.Null(await store.OpenReadAsync("../secret.png", default));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public async Task AzureUploadUsesPrivateContainerAndConditionalNewPng()
    {
        var service = Substitute.For<BlobServiceClient>();
        var container = Substitute.For<BlobContainerClient>();
        var blob = Substitute.For<BlobClient>();
        service.GetBlobContainerClient("thumbnails").Returns(container);
        container.GetBlobClient(Arg.Any<string>()).Returns(blob);
        blob.UploadAsync(Arg.Any<Stream>(), Arg.Any<BlobUploadOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Response<BlobContentInfo>>(null!));
        using var services = new ServiceCollection().AddSingleton(service).BuildServiceProvider();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["CourseThumbnails:Provider"] = "AzureBlob", ["CourseThumbnails:Container"] = "thumbnails"
        }).Build();
        var store = new CourseThumbnailStore(Substitute.For<IWebHostEnvironment>(), config, services);
        using var input = MakePng();
        var key = await store.SaveAsync(new FormFile(input, 0, input.Length, "Thumbnail", "cover.png"), default);
        Assert.True(CourseThumbnailKey.IsValid(key));
        container.Received(1).GetBlobClient(key);
        await blob.Received(1).UploadAsync(Arg.Any<Stream>(), Arg.Is<BlobUploadOptions>(o =>
            o.HttpHeaders.ContentType == "image/png" && o.Conditions.IfNoneMatch == ETag.All), Arg.Any<CancellationToken>());
        Assert.Null(await store.OpenReadAsync("../secret.png", default));
    }

    private static MemoryStream MakePng()
    {
        using var bitmap = new SKBitmap(16, 16);
        bitmap.Erase(SKColors.Blue);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return new MemoryStream(data.ToArray());
    }
}
