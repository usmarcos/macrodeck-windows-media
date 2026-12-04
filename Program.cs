using MacroDeck.Plugin.Hosting;
using MacroDeck.Plugin.Serilog;
using Microsoft.Extensions.DependencyInjection;
using WindowsMedia;
using WindowsMedia.Notifications;

var builder = MacroDeckPlugin.CreatePlugin(args)
	.UseMacroDeckLogging()
	.RegisterIntegration<PluginIntegration>();

builder.Services.AddSingleton<NotificationService>();

await builder.Build().RunAsync();
