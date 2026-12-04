using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using PlatoEmpire.Web;

[assembly: SupportedOSPlatform("browser")]   // this app only ever runs in a web browser

// Blazor loads the .NET runtime; there are no Razor components. The page (wwwroot/js/game.js) draws the game and
// handles touch, calling into GameInterop.
var host = WebAssemblyHostBuilder.CreateDefault(args).Build();
await JSHost.ImportAsync("game", "../js/game.js");   // relative to _framework/
GameInterop.Start();
await host.RunAsync();
