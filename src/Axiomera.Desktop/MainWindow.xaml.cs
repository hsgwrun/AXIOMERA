using System.Windows;
using System.Windows.Input;

namespace Axiomera.Desktop;

public partial class MainWindow : Window
{
    private ConversationWindow? _conversationWindow;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - Width - 24;
            Top = area.Bottom - Height - 24;
        };
    }

    private void Character_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount >= 2)
        {
            OpenConversation();
            return;
        }

        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try { DragMove(); }
            catch (InvalidOperationException) { }
        }
    }

    private void OpenConversation_Click(object sender, RoutedEventArgs e) => OpenConversation();

    private void OpenConversation()
    {
        if (_conversationWindow is { IsVisible: true })
        {
            _conversationWindow.Activate();
            return;
        }

        _conversationWindow = new ConversationWindow { Owner = this };
        _conversationWindow.Closed += (_, _) => _conversationWindow = null;
        _conversationWindow.Show();
        _conversationWindow.Activate();
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}