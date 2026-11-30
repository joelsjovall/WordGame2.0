using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WordGame.Api.Contracts.V1;
using WordGame.Api.Tests.Fixtures;

namespace WordGame.Api.Tests;

public sealed class DailyChallengeContractTests
{
    [Fact]
    public async Task GuestCanStartAndSubmitWhileUnknownAnswersStayRejected()
    {
        using var factory = new WordGameApiFactory();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/daily")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/guests", new CreateGuestRequest())).StatusCode);
        var preview = await client.GetFromJsonAsync<DailyChallengeResponse>("/api/v1/daily");
        Assert.NotNull(preview);
        Assert.Null(preview.Deadline);
        using var startedResponse = await client.PostAsJsonAsync("/api/v1/daily/start", new { });
        Assert.Equal(HttpStatusCode.OK, startedResponse.StatusCode);
        var started = await startedResponse.Content.ReadFromJsonAsync<DailyChallengeResponse>();
        Assert.Equal(preview.CategoryId, started!.CategoryId);
        Assert.NotNull(started.Deadline);
        using var submittedResponse = await client.PostAsJsonAsync("/api/v1/daily/words", new DailyWordRequest("definitely-not-an-answer"));
        Assert.Equal(HttpStatusCode.OK, submittedResponse.StatusCode);
        using var submitted = JsonDocument.Parse(await submittedResponse.Content.ReadAsStringAsync());
        Assert.Equal(0, submitted.RootElement.GetProperty("accepted").GetInt32());
        Assert.Single(submitted.RootElement.GetProperty("words").EnumerateArray());
    }
}
