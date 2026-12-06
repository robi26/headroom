using Headroom.Web;
using Headroom.Web.Audio;
using Headroom.Web.Experiments;
using Headroom.Web.Listening;
using Headroom.Web.Localization;
using Headroom.Web.Storage;
using Headroom.Web.Training;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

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
builder.Services.AddScoped<Headroom.Web.Platform.IPlatform, Headroom.Web.Platform.JsPlatform>();
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddScoped<LanguageService>();

var host = builder.Build();

// Before RunAsync: the host loads the resources of the culture set now (ADR-0014).
await LanguageStartup.ApplyAsync(host.Services.GetRequiredService<IJSRuntime>());
await host.RunAsync();
