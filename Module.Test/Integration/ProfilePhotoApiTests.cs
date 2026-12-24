using Module.Application.Contracts.Auth;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Profile;
using Module.Application.Contracts.Uploads;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Module.Test.Integration;

[Trait("Category", "integration")]
public class ProfilePhotoApiTests : ModuleApiTestBase
{
    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "critical-path")]
    public async Task User_uploads_an_image_and_sets_it_as_profile_photo_by_id()
    {
        var registration = await RegisterAndAuthenticateAsync();
        var first = await UploadImageAsync();
        var second = await UploadImageAsync();

        var withFirst = await UpdateProfileAsync(registration, "Con foto", first.Id);
        var withSecond = await UpdateProfileAsync(registration, "Otra foto", second.Id);
        var unchanged = await UpdateProfileAsync(registration, "Sin cambiar foto", photoId: null);
        var profile = await Client.GetFromJsonAsync<ProfileResponse>("/api/auth/profile");

        Assert.Equal(first.Id, withFirst.Photo?.Id);
        Assert.Equal(second.Id, withSecond.Photo?.Id);
        Assert.Equal(second.Id, unchanged.Photo?.Id);
        Assert.Equal("Sin cambiar foto", unchanged.Name);
        Assert.Equal(second.Id, profile!.Photo?.Id);
        Assert.Empty(Factory.MediaStorage.DeletedPublicIds);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task User_cannot_use_an_image_uploaded_by_someone_else()
    {
        await LoginAsSuperAdminAsync();
        var adminUpload = await UploadImageAsync();
        var registration = await RegisterAndAuthenticateAsync();

        var response = await Client.PatchAsJsonAsync("/api/auth/profile", new UpdateProfileRequest(
            registration.Username, registration.Name, registration.Surname, registration.Email,
            new IdRequest(adminUpload.Id)));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Profile_photo_must_be_an_image()
    {
        var registration = await RegisterAndAuthenticateAsync();
        var pdf = new ByteArrayContent("%PDF-1.4"u8.ToArray());
        pdf.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        using var form = new MultipartFormDataContent { { pdf, "file", "doc.pdf" } };
        var uploadResponse = await Client.PostAsync("/api/uploads", form);
        var upload = await uploadResponse.Content.ReadFromJsonAsync<UploadResponse>();

        var response = await Client.PatchAsJsonAsync("/api/auth/profile", new UpdateProfileRequest(
            registration.Username, registration.Name, registration.Surname, registration.Email,
            new IdRequest(upload!.Id)));

        Assert.Equal(HttpStatusCode.Created, uploadResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "critical-path")]
    public async Task Photo_endpoints_set_and_remove_the_photo_keeping_the_file_in_the_library()
    {
        await RegisterAndAuthenticateAsync();
        var photo = await UploadImageAsync();

        var setResponse = await Client.PutAsJsonAsync("/api/auth/profile/photo", new IdRequest(photo.Id));
        var withPhoto = await setResponse.Content.ReadFromJsonAsync<ProfileResponse>();
        var removeResponse = await Client.DeleteAsync("/api/auth/profile/photo");
        var withoutPhoto = await removeResponse.Content.ReadFromJsonAsync<ProfileResponse>();
        var stored = await Client.GetAsync($"/api/uploads/{photo.Id}");

        Assert.Equal(HttpStatusCode.OK, setResponse.StatusCode);
        Assert.Equal(photo.Id, withPhoto!.Photo?.Id);
        Assert.Equal(HttpStatusCode.OK, removeResponse.StatusCode);
        Assert.Null(withoutPhoto!.Photo);
        Assert.Empty(Factory.MediaStorage.DeletedPublicIds);
        Assert.NotEqual(HttpStatusCode.NotFound, stored.StatusCode);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Photo_endpoint_rejects_an_image_uploaded_by_someone_else()
    {
        await LoginAsSuperAdminAsync();
        var adminUpload = await UploadImageAsync();
        await RegisterAndAuthenticateAsync();

        var response = await Client.PutAsJsonAsync("/api/auth/profile/photo", new IdRequest(adminUpload.Id));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<RegisterRequest> RegisterAndAuthenticateAsync()
    {
        var registration = CreateRegistration();
        var auth = await RegisterAsync(registration);
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return registration;
    }

    private async Task<ProfileResponse> UpdateProfileAsync(RegisterRequest registration, string name, long? photoId)
    {
        var response = await Client.PatchAsJsonAsync("/api/auth/profile", new UpdateProfileRequest(
            registration.Username, name, registration.Surname, registration.Email,
            photoId is null ? null : new IdRequest(photoId.Value)));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProfileResponse>())!;
    }

    private async Task<UploadResponse> UploadImageAsync()
    {
        var image = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { image, "file", "me.png" } };
        var response = await Client.PostAsync("/api/uploads", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<UploadResponse>())!;
    }
}
