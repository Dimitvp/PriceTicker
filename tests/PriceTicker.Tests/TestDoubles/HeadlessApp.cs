using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using PriceTicker.Tests.TestDoubles;

[assembly: AvaloniaTestApplication(typeof(HeadlessApp))]

namespace PriceTicker.Tests.TestDoubles;

/// <summary>Runs real views without a display, for the tests marked <c>[AvaloniaFact]</c>.</summary>
public sealed class HeadlessApp : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<HeadlessApp>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
