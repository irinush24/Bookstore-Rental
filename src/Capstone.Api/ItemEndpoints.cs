using Capstone.Core.Json;
using SharpQuest.Contracts;

namespace Capstone.Api;

/// <summary>
/// The four endpoints. Each one asks the container for what it needs — above all <see cref="IItemStore"/> —
/// and never makes its own, so whichever store is registered is the one they use.
/// </summary>
public static class ItemEndpoints
{
    private const string ById = ApiConventions.ItemsRoute + "/{id}";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(ApiConventions.ItemsRoute, List);
        endpoints.MapGet(ById, Get);
        endpoints.MapPost(ApiConventions.ItemsRoute, AddAsync);
        endpoints.MapDelete(ById, Delete);
    }

    /// <summary>GET /items — 200 and every book, in store order. An empty library is [] (still 200).</summary>
    private static IResult List(IItemStore store) =>
        Results.Ok(store.All().Select(BookMapper.ToDto).ToList());

    /// <summary>GET /items/{id} — 200 and the book, or 404. Never 200 with null in the body.</summary>
    private static IResult Get(string id, IItemStore store) =>
        store.FindById(id) is { } item ? Results.Ok(BookMapper.ToDto(item)) : Results.NotFound();

    /// <summary>
    /// POST /items — 201 with a Location and the book; 400 when the body isn't a book; 409 when the Id is
    /// taken; 401 without the key. The body is read as text and handed to the same mapper the tests and the
    /// file use, so whatever the client sent — wrong JSON, no JSON, the wrong content type — it is a 4xx, never a 500.
    /// </summary>
    private static async Task<IResult> AddAsync(HttpRequest request, IConfiguration configuration, IItemStore store, IItemMapper mapper)
    {
        if (!ApiKey.Allows(request, configuration))
            return Results.Unauthorized();

        using var reader = new StreamReader(request.Body);
        var body = await reader.ReadToEndAsync(request.HttpContext.RequestAborted);

        var item = mapper.FromJson(body);
        if (item is null)
            return Results.BadRequest(new { error = "The body isn't a book: it needs at least an id, a title and a kind." });

        if (store.FindById(item.Id) is not null)
            return Results.Conflict(new { error = $"There is already a book with id '{item.Id}'." });

        try
        {
            store.Add(item);
        }
        catch (ArgumentException ex)
        {
            return Results.Conflict(new { error = ex.Message });   // the store's own rules still apply
        }

        return Results.Created($"{ApiConventions.ItemsRoute}/{Uri.EscapeDataString(item.Id)}", BookMapper.ToDto(item));
    }

    /// <summary>DELETE /items/{id} — 204 when it was removed, 404 when there was nothing to remove, 401 without the key.</summary>
    private static IResult Delete(string id, HttpRequest request, IConfiguration configuration, IItemStore store)
    {
        if (!ApiKey.Allows(request, configuration))
            return Results.Unauthorized();

        return store.Remove(id) ? Results.NoContent() : Results.NotFound();
    }
}
