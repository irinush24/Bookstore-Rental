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
builder.Services.AddHostedService<DueDateReminderWorker>();

// Registered after the wiring's empty store, so this one wins: the saved shop, customers included.
builder.Services.AddSingleton<IItemStore>(await new LibraryFile().LoadAsync(LibraryFile.DefaultPath));

var app = builder.Build();
wiring.MapEndpoints(app);

if (string.IsNullOrEmpty(app.Configuration[ApiConventions.ApiKeySetting]))
    app.Logger.LogWarning("No API key is configured, so POST and DELETE will refuse everyone. " +
                          "Set one with dotnet user-secrets (see the top of Program.cs).");

await app.RunAsync();
