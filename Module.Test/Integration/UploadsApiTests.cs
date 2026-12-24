using Microsoft.Extensions.DependencyInjection;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Roles;
using Module.Application.Contracts.Uploads;
using Module.Application.Contracts.Users;
using Module.Application.Services;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Module.Test.Integration;

[Trait("Category", "integration")]
public class UploadsApiTests : ModuleApiTestBase
{
    private const string RealPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAIAAABLbSncAAAACXBIWXMAAAPoAAAD6AG1e1JrAAAAEUlEQVQImWPQqDiBFTEMLQkAAtVaAdp8aMgAAAAASUVORK5CYII=";

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "critical-path")]
    public async Task Uploaded_image_can_be_used_as_profile_photo_and_replaced_without_deleting_the_old_one()
    {
        await LoginAsSuperAdminAsync();
        var adminRole = (await Client.GetFromJsonAsync<PagedResult<RoleDetail>>("/api/roles"))!
            .Data.Single(role => role.Name == "ADMIN");
        var firstPhoto = await UploadImageAsync("first.png");
        var secondPhoto = await UploadImageAsync("second.png");

        var createResponse = await Client.PostAsJsonAsync("/api/users", new CreateUserRequest(
            $"photo-{Guid.NewGuid():N}"[..16], $"{Guid.NewGuid():N}@example.com", "StrongPassword123",
            "Photo", "User", new IdRequest(adminRole.Id), new IdRequest(firstPhoto.Id)));
        var created = await createResponse.Content.ReadFromJsonAsync<UserDetail>();

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.Equal(firstPhoto.Id, created!.Photo?.Id);

        var updateResponse = await Client.PutAsJsonAsync($"/api/users/{created.Id}", new UpdateUserRequest(
            created.Username, created.Name, created.Surname, false, created.Email, new IdRequest(adminRole.Id),
            new IdRequest(secondPhoto.Id)));
        var updated = await updateResponse.Content.ReadFromJsonAsync<UserDetail>();
        var oldPhotoResponse = await Client.GetAsync($"/api/uploads/{firstPhoto.Id}");

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        Assert.Equal(secondPhoto.Id, updated!.Photo?.Id);
        Assert.Equal(HttpStatusCode.OK, oldPhotoResponse.StatusCode);
        Assert.Empty(Factory.MediaStorage.DeletedPublicIds);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Upload_many_list_and_delete()
    {
        await LoginAsSuperAdminAsync();
        using var form = new MultipartFormDataContent();
        form.Add(ImageContent(), "files", "a.png");
        form.Add(ImageContent(), "files", "b.png");
        form.Add(new StringContent("galeria,eventos"), "tags");

        var uploadResponse = await Client.PostAsync("/api/uploads/many", form);
        var uploaded = await uploadResponse.Content.ReadFromJsonAsync<List<UploadResponse>>();
        var page = await Client.GetFromJsonAsync<PagedResult<UploadResponse>>("/api/uploads");
        var deleteResponse = await Client.DeleteAsync($"/api/uploads/{uploaded![0].Id}");

        Assert.Equal(HttpStatusCode.Created, uploadResponse.StatusCode);
        Assert.Equal(2, uploaded.Count);
        Assert.Equal(new[] { "galeria", "eventos" }, uploaded[0].Tags);
        Assert.Equal(2, page!.Pagination.Total);
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Images_include_blurhash_and_placeholder_url_for_progressive_loading()
    {
        // Arrange
        await LoginAsSuperAdminAsync();
        var png = new ByteArrayContent(Convert.FromBase64String(RealPngBase64));
        png.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { png, "file", "real.png" } };

        // Act
        var response = await Client.PostAsync("/api/uploads", form);
        var upload = await response.Content.ReadFromJsonAsync<UploadResponse>();

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.False(string.IsNullOrEmpty(upload!.Blurhash));
        Assert.Contains("/image/upload/w_40,e_blur:1000,q_auto:low,f_auto/", upload.PlaceholderUrl);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Upload_rejects_missing_file_and_disallowed_types()
    {
        await LoginAsSuperAdminAsync();
        using var empty = new MultipartFormDataContent { { new StringContent("x"), "tags" } };
        using var html = new MultipartFormDataContent();
        var htmlContent = new ByteArrayContent("<html></html>"u8.ToArray());
        htmlContent.Headers.ContentType = new MediaTypeHeaderValue("text/html");
        html.Add(htmlContent, "file", "page.html");

        var emptyResponse = await Client.PostAsync("/api/uploads", empty);
        var htmlResponse = await Client.PostAsync("/api/uploads", html);

        Assert.Equal(HttpStatusCode.BadRequest, emptyResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, htmlResponse.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Uploads_require_permission()
    {
        var auth = await RegisterAsync(CreateRegistration());
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var response = await Client.GetAsync("/api/uploads");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Circuit_breaker_status_requires_authentication_and_lists_cloudinary_breakers()
    {
        var anonymous = await Client.GetAsync("/api/health/circuit-breakers");
        await LoginAsSuperAdminAsync();
        var response = await Client.GetAsync("/api/health/circuit-breakers");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("cloudinary.upload", body);
        Assert.Contains("cloudinary.destroy", body);
        Assert.Contains("closed", body);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task The_same_upload_can_be_used_by_several_entities_and_cannot_be_deleted_while_in_use()
    {
        await LoginAsSuperAdminAsync();
        var adminRole = (await Client.GetFromJsonAsync<PagedResult<RoleDetail>>("/api/roles"))!
            .Data.Single(role => role.Name == "ADMIN");
        var photo = await UploadImageAsync("shared.png");

        var first = await Client.PostAsJsonAsync("/api/users", NewUser(adminRole.Id, photo.Id));
        var second = await Client.PostAsJsonAsync("/api/users", NewUser(adminRole.Id, photo.Id));
        var delete = await Client.DeleteAsync($"/api/uploads/{photo.Id}");

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(photo.Id, (await second.Content.ReadFromJsonAsync<UserDetail>())!.Photo?.Id);
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Empty(Factory.MediaStorage.DeletedPublicIds);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Only_uploads_no_entity_references_are_orphans()
    {
        await LoginAsSuperAdminAsync();
        var adminRole = (await Client.GetFromJsonAsync<PagedResult<RoleDetail>>("/api/roles"))!
            .Data.Single(role => role.Name == "ADMIN");
        var attached = await UploadImageAsync("attached.png");
        var temporary = await UploadImageAsync("temporary.png");
        await Client.PostAsJsonAsync("/api/users", NewUser(adminRole.Id, attached.Id));

        using var scope = Factory.Services.CreateScope();
        var orphanIds = await scope.ServiceProvider.GetRequiredService<IUploadService>()
            .FindOrphanIdsAsync(DateTime.UtcNow.AddMinutes(1), CancellationToken.None);

        Assert.Equal(new[] { temporary.Id }, orphanIds);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Upload_rejects_a_file_that_claims_to_be_a_pdf_but_is_not()
    {
        await LoginAsSuperAdminAsync();
        var fake = new ByteArrayContent("<html><script>alert(1)</script></html>"u8.ToArray());
        fake.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        using var form = new MultipartFormDataContent { { fake, "file", "factura.pdf" } };

        var response = await Client.PostAsync("/api/uploads", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(Factory.MediaStorage.DeletedPublicIds);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Uploads_are_rate_limited_per_user()
    {
        await LoginAsSuperAdminAsync();
        var statuses = new List<HttpStatusCode>();

        for (var i = 0; i < 21; i++)
        {
            using var form = new MultipartFormDataContent { { ImageContent(), "file", $"{i}.png" } };
            using var response = await Client.PostAsync("/api/uploads", form);
            statuses.Add(response.StatusCode);
        }

        Assert.All(statuses.Take(20), status => Assert.Equal(HttpStatusCode.Created, status));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[20]);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Deleting_an_upload_removes_the_row_and_the_stored_file()
    {
        await LoginAsSuperAdminAsync();
        var upload = await UploadImageAsync("delete-me.png");

        var delete = await Client.DeleteAsync($"/api/uploads/{upload.Id}");
        var get = await Client.GetAsync($"/api/uploads/{upload.Id}");

        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Single(Factory.MediaStorage.DeletedPublicIds);
    }

    private static CreateUserRequest NewUser(long roleId, long photoId) => new(
        $"u-{Guid.NewGuid():N}"[..14], $"{Guid.NewGuid():N}@example.com", "StrongPassword123",
        "Test", "User", new IdRequest(roleId), new IdRequest(photoId));

    private async Task<UploadResponse> UploadImageAsync(string fileName)
    {
        using var form = new MultipartFormDataContent { { ImageContent(), "file", fileName } };
        var response = await Client.PostAsync("/api/uploads", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<UploadResponse>())!;
    }

    private static ByteArrayContent ImageContent()
    {
        var content = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return content;
    }
}
