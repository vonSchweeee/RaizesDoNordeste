namespace RaizesDoNordeste.Api.Endpoints;

public static class IdempotencyHeaders
{
    public const string Key = "Idempotency-Key";
    public const string Replayed = "Idempotent-Replayed";

    public static void MarkReplayed(HttpResponse response) => response.Headers[Replayed] = "true";
}
