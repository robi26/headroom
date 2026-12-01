using Headroom.Web;
using Headroom.Web.Audio;
using Headroom.Web.Experiments;
using Headroom.Web.Listening;
using Headroom.Web.Storage;
using Headroom.Web.Training;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAudioEngine, AudioEngine>();
builder.Services.AddScoped<ISettingsStore, JsSettingsStore>();
builder.Services.AddScoped<ListeningSetupService>();
builder.Services.AddScoped<IExperimentCatalog, HttpExperimentCatalog>();
builder.Services.AddScoped<IProgressStore, JsProgressStore>();
builder.Services.AddScoped<ITrackLibrary, JsTrackLibrary>();
builder.Services.AddScoped<TrainingService>();

await builder.Build().RunAsync();
