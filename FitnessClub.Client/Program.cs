// FitnessClub.Client — клиентское приложение Blazor WebAssembly.
// Обращается к REST API сервера через тот же origin (запросы /api/** проксирует
// FitnessClub.ClientHost), поэтому HttpClient настраивается на адрес хоста.
// Формы используют те же контракты и правила валидации, что и API (Contracts DTO).

using FitnessClub.Client;
using FitnessClub.Client.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// Корневой компонент приложения (App.razor с Router) монтируется в #app из index.html
builder.RootComponents.Add<App>("#app");

builder.Services.AddScoped(sp => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
});
builder.Services.AddScoped<ClubApiClient>();

await builder.Build().RunAsync();
