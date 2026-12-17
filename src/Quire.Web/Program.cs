using Quire.Web.Configurations;
using Quire.Web.Data;

var builder = WebApplication.CreateBuilder(args);

AdminSeedEnvironmentConfiguration.AddTo(builder.Configuration, builder.Environment.ContentRootPath);

// Register everything the application needs. The details are in Configurations/ServiceRegistration.cs.
builder.Services.AddStoreOptions(builder.Configuration);
builder.Services.AddStoreDatabase(builder.Configuration);
builder.Services.AddStoreIdentity(builder.Configuration);
builder.Services.AddStoreServices();
builder.Services.AddStoreWeb(builder.Configuration);

var app = builder.Build();

await DatabaseInitializer.InitializeAsync(app.Services);

// Build the request pipeline. The order matters and is explained in Configurations/RequestPipeline.cs.
app.UseStorePipeline();

app.Run();

// Lets the test project start the real application.
public partial class Program;
