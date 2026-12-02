namespace WordGame.Api.Endpoints;

internal static class AccountEndpoints
{
    internal static void MapAccountEndpoints(this WebApplication app)
    {
        app.MapAccountAuthEndpoints();
        app.MapAccountProfileEndpoints();
    }
}
