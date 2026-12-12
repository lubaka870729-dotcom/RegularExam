using System.Net;
using System.Text.Json;
using RestSharp;
using RestSharp.Authenticators;

namespace StorySpoil;

[TestFixture]
[NonParallelizable]
public class StorySpoilTests
{
    private static RestClient client = null!;
    private static string storyId = null!;

    private static readonly string NewTitle = "Tale" + Guid.NewGuid().ToString("N")[..6];
    private static readonly string EditedTitle = NewTitle + " edited";
    private const string Description = "A short spoiler for the exam.";
    private const string MissingStoryId = "missing-story-id";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [OneTimeSetUp]
    public void Authenticate()
    {
        var baseUrl = Environment.GetEnvironmentVariable("BASE_URL");
        var userName = Environment.GetEnvironmentVariable("USER_NAME");
        var password = Environment.GetEnvironmentVariable("USER_PASSWORD");

        Assert.That(baseUrl, Is.Not.Null.And.Not.Empty);
        Assert.That(userName, Is.Not.Null.And.Not.Empty);
        Assert.That(password, Is.Not.Null.And.Not.Empty);

        using var loginClient = new RestClient(baseUrl!);
        var login = new RestRequest("User/Authentication", Method.Post);
        login.AddJsonBody(new { userName, password });

        var logged = loginClient.Execute(login);
        Assert.That(logged.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(logged.Content, Is.Not.Null.And.Not.Empty);

        var auth = JsonSerializer.Deserialize<AuthenticationDTO>(logged.Content, Json);
        Assert.That(auth, Is.Not.Null);
        Assert.That(auth!.AccessToken, Is.Not.Null.And.Not.Empty);

        client = new RestClient(new RestClientOptions(baseUrl!)
        {
            Authenticator = new JwtAuthenticator(auth.AccessToken!)
        });
    }

    [OneTimeTearDown]
    public void Close()
    {
        client?.Dispose();
    }

    [Test, Order(1)]
    public void CreateStorySpoiler_WithRequiredFields_ReturnsCreated()
    {
        var request = new RestRequest("Story/Create", Method.Post);
        request.AddJsonBody(new StoryDTO
        {
            Title = NewTitle,
            Description = Description
        });

        var response = client.Execute(request);
        var body = ReadBody<ApiResponseDTO>(response);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(body.StoryId, Is.Not.Null.And.Not.Empty);
        storyId = body.StoryId!;
    }

    [Test, Order(2)]
    public void EditCreatedStorySpoiler_ReturnsOk()
    {
        var request = new RestRequest($"Story/Edit/{storyId}", Method.Put);
        request.AddJsonBody(new StoryDTO
        {
            Title = EditedTitle,
            Description = Description
        });

        var response = client.Execute(request);
        var body = ReadBody<ApiResponseDTO>(response);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body.Msg, Is.EqualTo("Successfully edited"));
    }

    [Test, Order(3)]
    public void GetAllStorySpoilers_ReturnsNonEmptyArray()
    {
        var response = client.Execute(new RestRequest("Story/All", Method.Get));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content, Is.Not.Null.And.Not.Empty);

        using var document = JsonDocument.Parse(response.Content!);
        Assert.That(document.RootElement.ValueKind, Is.EqualTo(JsonValueKind.Array));
        Assert.That(document.RootElement.GetArrayLength(), Is.GreaterThan(0));
    }

    [Test, Order(4)]
    public void DeleteStorySpoiler_ReturnsOk()
    {
        var request = new RestRequest($"Story/Delete/{storyId}", Method.Delete);
        var response = client.Execute(request);
        var body = ReadBody<ApiResponseDTO>(response);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(body.Msg, Is.EqualTo("Deleted successfully!"));
    }

    [Test, Order(5)]
    public void CreateStorySpoiler_WithoutRequiredFields_ReturnsBadRequest()
    {
        var request = new RestRequest("Story/Create", Method.Post);
        request.AddJsonBody(new { url = "" });

        var response = client.Execute(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test, Order(6)]
    public void EditNonExistingStorySpoiler_ReturnsNotFound()
    {
        var request = new RestRequest($"Story/Edit/{MissingStoryId}", Method.Put);
        request.AddJsonBody(new StoryDTO
        {
            Title = "Nobody",
            Description = Description
        });

        var response = client.Execute(request);
        var body = ReadBody<ApiResponseDTO>(response);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(body.Msg, Is.EqualTo("No spoilers..."));
    }

    [Test, Order(7)]
    public void DeleteNonExistingStorySpoiler_ReturnsBadRequest()
    {
        var request = new RestRequest($"Story/Delete/{MissingStoryId}", Method.Delete);
        var response = client.Execute(request);
        var body = ReadBody<ApiResponseDTO>(response);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(body.Msg, Is.EqualTo("Unable to delete this story spoiler!"));
    }

    private static T ReadBody<T>(RestResponse response)
    {
        Assert.That(response.Content, Is.Not.Null.And.Not.Empty);
        var body = JsonSerializer.Deserialize<T>(response.Content, Json);
        Assert.That(body, Is.Not.Null);
        return body!;
    }
}
