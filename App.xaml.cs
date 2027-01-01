
using System;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SilkroadBot.DependencyInjection;
using SilkroadBot.Infrastructure.Data;

namespace SilkroadBot;

public partial class App : System.Windows.Application
{
    private IHost? _host;
    private IServiceScope? _windowScope;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _host = Host.CreateDefaultBuilder()
                .ConfigureServices((context, services) =>
                {
                    services.AddSilkroadBot();
                    services.AddScoped<MainWindow>();
                })
                .Build();

            await _host.StartAsync();

            using (var databaseScope = _host.Services.CreateScope())
            {
                var dbContext = databaseScope.ServiceProvider
                    .GetRequiredService<SilkroadBotDbContext>();

                await dbContext.Database.MigrateAsync();
            }

            _windowScope = _host.Services.CreateScope();

            var mainWindow = _windowScope.ServiceProvider
                .GetRequiredService<MainWindow>();

            mainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Application startup failed:\n\n{ex}",
                "Silkroad Bot",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown();
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        _windowScope?.Dispose();

        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }

        base.OnExit(e);
    }
}
