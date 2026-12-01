using System.Globalization;
using Headroom.Web.Storage;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Headroom.Web.Localization;

/// <summary>
/// Picks the language before the app starts (ADR-0014). Blazor WebAssembly loads the resources of
/// the culture that is set when the host starts, so a change of language reloads the page.
/// </summary>
public static class LanguageStartup
{
    public static async Task ApplyAsync(IJSRuntime js)
    {
        ArgumentNullException.ThrowIfNull(js);
        string? stored = null;
        string? requested = null;
        string[] browser = [];
        IJSObjectReference? page = null;
        try
        {
            stored = await new JsSettingsStore(js).GetAsync<string>(Languages.StorageKey);
        }
        catch (JSException)
        {
            // Storage refused (private window): fall back to the browser's language.
        }

        try
        {
            page = await js.InvokeAsync<IJSObjectReference>("import", "./js/page.js");
            browser = await page.InvokeAsync<string[]>("browserLanguages");
            requested = await page.InvokeAsync<string?>("languageParameter");
        }
        catch (JSException)
        {
            // English then.
        }

        var language = Languages.Pick(requested, stored, browser);
        CultureInfo.DefaultThreadCurrentCulture = language.Culture;
        CultureInfo.DefaultThreadCurrentUICulture = language.Culture;
        CultureInfo.CurrentCulture = language.Culture;
        CultureInfo.CurrentUICulture = language.Culture;

        if (page is not null)
        {
            try
            {
                await page.InvokeVoidAsync("setDocumentLanguage", language.Code);
            }
            catch (JSException)
            {
                // Only affects pronunciation and :lang() styles.
            }

            await page.DisposeAsync();
        }
    }
}

/// <summary>
/// Switches the language: stores the choice and reloads, so the new resources load. If the browser
/// refuses to store it (private window), the reload carries it in the address (?lang=de) instead.
/// </summary>
public sealed class LanguageService(ISettingsStore settings, NavigationManager navigation)
{
    public async Task ChangeAsync(string code)
    {
        if (Languages.Find(code) is not { } language || language == Languages.Current)
        {
            return;
        }

        string? carried = null;
        try
        {
            await settings.SetAsync(Languages.StorageKey, language.Code);
        }
        catch (JSException)
        {
            carried = language.Code;
        }

        navigation.NavigateTo(navigation.GetUriWithQueryParameter(Languages.QueryParameter, carried), forceLoad: true);
    }
}
