using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
namespace Shubbak {
  public class App : Application {
    public override void Initialize() {
      Styles.Add(new FluentTheme());
      RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
    }
    public override void OnFrameworkInitializationCompleted() {
      if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d) d.MainWindow = new Ui.MainWindow();
      base.OnFrameworkInitializationCompleted();
    }
  }
}
