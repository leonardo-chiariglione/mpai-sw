using Mpai.Mmm.Client;

namespace Mpai.Aif.Tests;

// WHICH EVENT (2026-12-25): a question about a show is told from an order.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class MmmEventsTests
{
    [Theory]
    [InlineData("what is at the Theatre?")]
    [InlineData("CAV, what is on at the theatre?")]
    [InlineData("which events are there?")]
    [InlineData("is there a show?")]
    public void AQuestionAboutEvents(string words) => Assert.Equal("Theatre", Spatial.EventsQuestion(words));

    [Theory]
    [InlineData("take me to the Theatre")]
    [InlineData("start the show")]
    [InlineData("what is the route to the Theatre?")]
    [InlineData("go to the theatre and sit there")]
    [InlineData("what time is it?")]
    public void NotOne(string words) => Assert.Null(Spatial.EventsQuestion(words));
}

// Domain Access passes the question to the Theatre Management Service and its answer comes back to who asked.
[Collection("MmmMeeting")]
public class MmmEventsRedirectTests
{
    [Fact]
    public async Task TheAnswerComesBackThroughDomainAccess()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        var world = World.Setup(m, Repository.Root);
        m.AddUser("Asker", "human-asker");
        m.AddUser("Pete-Asker", "human-asker");        // an A-User of the same human
        var app = Mpai.Mmm.Server.MmmServer.Build(m, "http://127.0.0.1:0");
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        var running = false;
        var services = new SpatialServices(http, m, world, () => running);
        using var stop = new CancellationTokenSource();
        var pump = Task.Run(async () => { while (!stop.IsCancellationRequested) { await services.PumpAsync(); await Task.Delay(100); } });
        try
        {
            var idle = await SpatialServices.AskAsync(http, m, "Asker", "events Theatre");
            Assert.Contains("start the show", idle);
            Assert.Contains("start the show", await SpatialServices.AskAsync(http, m, "Pete-Asker", "events Theatre"));
            running = true;
            Assert.Contains("is running", await SpatialServices.AskAsync(http, m, "Asker", "events Theatre"));
            Assert.Contains("no events", await SpatialServices.AskAsync(http, m, "Asker", "events Cafe"));
        }
        finally { stop.Cancel(); await pump; await app.DisposeAsync(); Meeting.Reset(); }
    }
}
