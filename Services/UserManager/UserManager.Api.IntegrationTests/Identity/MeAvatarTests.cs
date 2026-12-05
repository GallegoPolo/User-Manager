using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using SkiaSharp;
using UserManager.Api.IntegrationTests.Fixtures;

namespace UserManager.Api.IntegrationTests.Identity;

[Collection(ApiCollection.Name)]
public sealed class MeAvatarTests
{
    private readonly UserManagerApiFactory _api;

    public MeAvatarTests(UserManagerApiFactory api)
    {
        _api = api;
    }

    [Fact]
    public async Task PutAvatar_ValidPng_Returns204AndMeHasAvatarVersion()
    {
        // Arrange
        var client = await NewPersonAsync();

        // Act
        var response = await client.PutAsync("/api/me/avatar", Form(Png(), "foto.png", "image/png"));

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var me = await GetMeAsync(client);
        Assert.Equal(JsonValueKind.String, me.GetProperty("avatarVersion").ValueKind);
    }

    [Fact]
    public async Task GetAvatar_WithCurrentVersion_ReturnsImmutableWebpWithNosniff()
    {
        // Arrange
        var client = await NewPersonAsync();
        await client.PutAsync("/api/me/avatar", Form(Png(), "foto.png", "image/png"));
        var version = (await GetMeAsync(client)).GetProperty("avatarVersion").GetGuid();

        // Act
        var response = await client.GetAsync($"/api/me/avatar?v={version}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        var cache = response.Headers.CacheControl!;
        Assert.True(cache.Private);
        Assert.Equal(TimeSpan.FromDays(365), cache.MaxAge);
        Assert.Contains(cache.Extensions, extension => extension.Name == "immutable");
        using var codec = SKCodec.Create(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?v=00000000-0000-0000-0000-000000000001")]
    public async Task GetAvatar_WithoutCurrentVersion_IsPrivateButNotCacheable(string query)
    {
        // Arrange
        var client = await NewPersonAsync();
        await client.PutAsync("/api/me/avatar", Form(Png(), "foto.png", "image/png"));

        // Act
        var response = await client.GetAsync($"/api/me/avatar{query}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cache = response.Headers.CacheControl!;
        Assert.True(cache.Private);
        Assert.True(cache.NoCache);
        Assert.DoesNotContain(cache.Extensions, extension => extension.Name == "immutable");
    }

    [Fact]
    public async Task GetAvatar_StorageDown_Returns500()
    {
        // Arrange
        var client = await NewPersonAsync();
        await client.PutAsync("/api/me/avatar", Form(Png(), "foto.png", "image/png"));
        Storage.IsDown = true;

        try
        {
            // Act
            var response = await client.GetAsync("/api/me/avatar");

            // Assert
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }
        finally
        {
            Storage.IsDown = false;
        }
    }

    [Fact]
    public async Task PutAvatar_AboveRequestLimit_Returns400()
    {
        // Arrange
        var client = await NewPersonAsync();

        // Act
        var response = await client.PutAsync("/api/me/avatar", Form(new byte[3 * 1024 * 1024 + 1], "foto.png", "image/png"));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetAvatar_WithoutAvatar_Returns404()
    {
        // Arrange
        var client = await NewPersonAsync();

        // Act
        var response = await client.GetAsync("/api/me/avatar");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PutAvatar_SvgDisguisedAsPng_Returns400WithFileError()
    {
        // Arrange
        var client = await NewPersonAsync();
        var svg = Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>");

        // Act
        var response = await client.PutAsync("/api/me/avatar", Form(svg, "foto.png", "image/png"));

        // Assert
        await AssertFileErrorAsync(response, "Envie uma imagem PNG, JPEG ou WebP.");
    }

    [Fact]
    public async Task PutAvatar_FormWithoutFileField_Returns400WithFileError()
    {
        // Arrange
        var client = await NewPersonAsync();

        // Act
        var response = await client.PutAsync("/api/me/avatar", new MultipartFormDataContent { { new StringContent("x"), "outro" } });

        // Assert
        await AssertFileErrorAsync(response, "Escolha uma imagem.");
    }

    [Fact]
    public async Task PutAvatar_AboveTwoMegabytes_Returns400WithFileError()
    {
        // Arrange
        var client = await NewPersonAsync();

        // Act
        var response = await client.PutAsync("/api/me/avatar", Form(new byte[2 * 1024 * 1024 + 1], "foto.png", "image/png"));

        // Assert
        await AssertFileErrorAsync(response, "A imagem deve ter no máximo 2 MB.");
    }

    [Fact]
    public async Task PutAvatar_SecondUpload_ReplacesVersionAndDeletesPreviousBlob()
    {
        // Arrange
        var client = await NewPersonAsync();
        await client.PutAsync("/api/me/avatar", Form(Png(), "foto.png", "image/png"));
        var me = await GetMeAsync(client);
        var (userId, firstVersion) = (me.GetProperty("id").GetGuid(), me.GetProperty("avatarVersion").GetGuid());

        // Act
        await client.PutAsync("/api/me/avatar", Form(Png(), "foto.png", "image/png"));

        // Assert
        var secondVersion = (await GetMeAsync(client)).GetProperty("avatarVersion").GetGuid();
        Assert.NotEqual(firstVersion, secondVersion);
        Assert.False(Storage.Contains(userId, firstVersion));
        Assert.True(Storage.Contains(userId, secondVersion));
    }

    [Fact]
    public async Task DeleteAvatar_Returns204AndMeHasNoAvatarVersion()
    {
        // Arrange
        var client = await NewPersonAsync();
        await client.PutAsync("/api/me/avatar", Form(Png(), "foto.png", "image/png"));

        // Act
        var response = await client.DeleteAsync("/api/me/avatar");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await GetMeAsync(client)).GetProperty("avatarVersion").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/me/avatar")).StatusCode);
    }

    [Fact]
    public async Task PutAvatar_Anonymous_Returns401()
    {
        // Act
        var response = await _api.CreateClient().PutAsync("/api/me/avatar", Form(Png(), "foto.png", "image/png"));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetMe_StorageDown_StillReturns200()
    {
        // Arrange
        var client = await NewPersonAsync();
        await client.PutAsync("/api/me/avatar", Form(Png(), "foto.png", "image/png"));
        Storage.IsDown = true;

        try
        {
            // Act
            var response = await client.GetAsync("/api/me");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            Storage.IsDown = false;
        }
    }

    private InMemoryAvatarStorage Storage => _api.AvatarStorage;

    private async Task<HttpClient> NewPersonAsync()
    {
        var client = _api.ClientFor(TestPerson.New("Ana"));
        await client.GetAsync("/api/me");
        return client;
    }

    private static async Task<JsonElement> GetMeAsync(HttpClient client) =>
        await (await client.GetAsync("/api/me")).Content.ReadFromJsonAsync<JsonElement>();

    private static async Task AssertFileErrorAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.Content.ReadFromJsonAsync<JsonElement>();
        var error = Assert.Single(errors.EnumerateArray());
        Assert.Equal("file", error.GetProperty("property").GetString());
        Assert.Equal(message, error.GetProperty("message").GetString());
    }

    private static MultipartFormDataContent Form(byte[] bytes, string fileName, string contentType)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private static byte[] Png()
    {
        using var bitmap = new SKBitmap(40, 40);
        bitmap.Erase(new SKColor(10, 120, 200));
        using var pixmap = bitmap.PeekPixels();
        using var data = pixmap.Encode(SKEncodedImageFormat.Png, 100);
        return data!.ToArray();
    }
}
