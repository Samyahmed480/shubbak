using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
namespace Shubbak {
  public class App : Application {
    public override void Initialize() {
      Styles.Add(new FluentTheme());
      RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
    }
    public override void OnFrameworkInitializationCompleted() {
      if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
        d.MainWindow = Program.HwidGui ? (Avalonia.Controls.Window)new Ui.HwidWindow() : new Ui.MainWindow(Program.StartSection, Program.StartKind);
      base.OnFrameworkInitializationCompleted();
    }
  }
}
