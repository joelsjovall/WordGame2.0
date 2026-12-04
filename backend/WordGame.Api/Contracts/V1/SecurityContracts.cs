namespace WordGame.Api.Contracts.V1;

// Send Token as the X-XSRF-TOKEN header on POST, PUT, PATCH and DELETE. Fetch a new one after sign-in, sign-out or guest reset.
public sealed record AntiforgeryTokenResponse(string Token);
