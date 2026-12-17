using System.Windows;
using System.Windows.Controls;
using Zeus.Desktop.Services;

namespace Zeus.Desktop.Views;

/// <summary>Honest placeholder for a section whose engine is delivered in a later phase. Shows no fake data.</summary>
public sealed class PlannedView : StackPanel
{
    public PlannedView(string title, int phase)
    {
        Children.Add(new TextBlock { Text = title, Style = (Style)Application.Current.FindResource("H1") });
        var card = new Border { Style = (Style)Application.Current.FindResource("Card"), HorizontalAlignment = HorizontalAlignment.Left };
        var text = new TextBlock { Text = $"{Strings.Get("PlannedFor")} {phase}.", FontSize = 14 };
        text.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        card.Child = text;
        Children.Add(card);
    }
}
