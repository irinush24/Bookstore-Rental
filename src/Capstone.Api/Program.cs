using Capstone.Api;
using Capstone.Core.Storage;
using SharpQuest.Contracts;

// Lab 10: the bookshop over HTTP.
//   dotnet user-secrets set "Capstone:ApiKey" "<something long>" --project src/Capstone.Api
//   dotnet run --project src/Capstone.Api
// GET /items and GET /items/{id} are public; POST and DELETE need the X-Api-Key header.

var builder = WebApplication.CreateBuilder(args);

var wiring = new Lab10Wiring();
wiring.AddServices(builder.Services);
builder.Services.AddHostedService<DueDateReminderWorker>(); // daily "due back soon" emails

var app = builder.Build();
wiring.MapEndpoints(app);

// Start with the shop's books, read from the same file the window keeps (src/Capstone.Core/Data/library.json).
var store = app.Services.GetRequiredService<IItemStore>();
foreach (var book in await new LibraryFile().LoadAsync(LibraryFile.DefaultPath))
    store.Add(book);

if (string.IsNullOrEmpty(app.Configuration[ApiConventions.ApiKeySetting]))
    app.Logger.LogWarning("No API key is configured, so POST and DELETE will refuse everyone. " +
                          "Set one with dotnet user-secrets (see the top of Program.cs).");

await app.RunAsync();
