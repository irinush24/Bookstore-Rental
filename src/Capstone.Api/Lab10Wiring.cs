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
        services.AddSingleton<IItemStore>(_ => new Library());
        services.AddSingleton<IItemMapper, BookMapper>();

        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        });
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => ItemEndpoints.Map(endpoints);
}
