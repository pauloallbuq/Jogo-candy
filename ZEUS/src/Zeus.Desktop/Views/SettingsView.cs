using System.Windows;
using System.Windows.Controls;
using Zeus.Core.Configuration;
using Zeus.Desktop.Services;

namespace Zeus.Desktop.Views;

public sealed class SettingsView : StackPanel
{
    public SettingsView()
    {
        var rt = App.Runtime;
        var s = rt.Settings.Current;
        Children.Add(new TextBlock { Text = Strings.Get("Settings"), Style = (Style)Application.Current.FindResource("H1") });
        var card = new Border { Style = (Style)Application.Current.FindResource("Card"), HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 420 };
        var body = new StackPanel();
        card.Child = body;
        Children.Add(card);

        var lang = Combo(body, "Idioma / Language", ["Português", "English"], (int)s.Language);
        lang.SelectionChanged += (_, _) =>
        {
            rt.Settings.Update(x => x.Language = (AppLanguage)lang.SelectedIndex);
            Strings.Language = (AppLanguage)lang.SelectedIndex;
            (Window.GetWindow(this) as MainWindow)?.BuildNav();
        };

        var theme = Combo(body, "Tema", ["Escuro", "Claro"], (int)s.Theme);
        theme.SelectionChanged += (_, _) =>
        {
            rt.Settings.Update(x => x.Theme = (AppTheme)theme.SelectedIndex);
            App.ApplyTheme((AppTheme)theme.SelectedIndex);
        };

        var startup = Check(body, "Iniciar com o Windows", StartupRegistration.IsEnabled());
        startup.Click += (_, _) =>
        {
            try
            {
                StartupRegistration.Apply(startup.IsChecked == true);
                rt.Settings.Update(x => x.StartWithWindows = startup.IsChecked == true);
            }
            catch (Exception ex)
            {
                rt.Logger.For("Settings").Error("Failed to change startup registration.", ex);
                startup.IsChecked = StartupRegistration.IsEnabled();
            }
        };

        var minimized = Check(body, "Iniciar minimizado", s.StartMinimized);
        minimized.Click += (_, _) => rt.Settings.Update(x => x.StartMinimized = minimized.IsChecked == true);

        var path = new TextBlock { Text = $"Dados: {rt.Paths.Root}", Margin = new Thickness(0, 16, 0, 0), FontSize = 12 };
        path.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        body.Children.Add(path);
    }

    private static ComboBox Combo(Panel p, string label, string[] items, int selected)
    {
        var l = new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 4) };
        l.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        p.Children.Add(l);
        var c = new ComboBox { ItemsSource = items, SelectedIndex = selected, Width = 220, HorizontalAlignment = HorizontalAlignment.Left };
        p.Children.Add(c);
        return c;
    }

    private static CheckBox Check(Panel p, string label, bool value)
    {
        var c = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 12, 0, 0) };
        c.SetResourceReference(Control.ForegroundProperty, "Text");
        p.Children.Add(c);
        return c;
    }
}
