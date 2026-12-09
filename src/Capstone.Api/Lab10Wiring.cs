using System.Text.Json.Serialization;
using Capstone.Core.Json;
using Capstone.Core.Storage;
using Capstone.Core.Wiring;
using SharpQuest.Contracts;

namespace Capstone.Api;

/// <summary>
/// The Lab 10 wiring lives here, not in Capstone.Core: an HTTP endpoint is a front end, and the domain
/// library shouldn't know HTTP exists. <c>Program.cs</c> calls the same two methods, so the tests start
/// the app that really runs.
/// </summary>
public sealed class Lab10Wiring : ILab10Wiring
{
    private readonly Lab02Wiring _lab02 = new();
    private readonly Lab04Wiring _lab04 = new();

    public IItemStore CreateStore() => _lab02.CreateStore();

    public IItem CreateSample(int seed) => _lab02.CreateSample(seed);

    public IItemMapper CreateMapper() => _lab02.CreateMapper();

    public IReadOnlyList<Type> KindTypes => _lab04.KindTypes;

    public IItem CreateOfKind(int kindIndex, int seed) => _lab04.CreateOfKind(kindIndex, seed);

    public void AddServices(IServiceCollection services)
    {
        // One library for the life of the application, registered under the interface the endpoints ask for.
        // A factory rather than a static: two apps get two libraries, and share nothing.
        services.AddSingleton<IItemStore>(_ => new Library());
        services.AddSingleton<IItemMapper, BookMapper>();

        // The JSON ASP.NET writes is the JSON the mapper reads: camelCase, genres as words, no nulls.
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        });
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => ItemEndpoints.Map(endpoints);
}
