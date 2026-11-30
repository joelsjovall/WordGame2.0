using WordGame.Application.Daily;
using WordGame.Application.Words;
using WordGame.Domain;

namespace WordGame.Application.Tests.Games;

public sealed class DailyChallengeTests
{
    [Fact]
    public async Task SameDayAndCategoryForAllPlayersWithOneTimedAttemptEach()
    {
        var clock = new EngineTestClock();
        var category = new CategoryDefinition(new Category("letters", "Letters", CategoryDifficulty.Easy),
            [new AcceptedAnswer("Alpha"), new AcceptedAnswer("Bravo"), new AcceptedAnswer("Charlie"),
             new AcceptedAnswer("Delta"), new AcceptedAnswer("Echo")]);
        var service = new DailyChallengeService(new TestCategoryProvider(category), new WordValidationService(), clock);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        Assert.Equal((await service.GetAsync(first)).CategoryId, (await service.GetAsync(second)).CategoryId);
        var started = await service.StartAsync(first);
        Assert.Equal(started.Deadline, (await service.StartAsync(first)).Deadline);
        Assert.Equal(0, (await service.GetAsync(second)).Accepted);
        Assert.Equal(1, (await service.SubmitAsync(first, "Alpha"))!.Accepted);
        Assert.Equal(1, (await service.SubmitAsync(first, "alpha"))!.Accepted);
        clock.Advance(TimeSpan.FromSeconds(61));
        Assert.True((await service.SubmitAsync(first, "Bravo"))!.Finished);
        Assert.Equal(1, (await service.GetAsync(first)).Accepted);
    }
}
