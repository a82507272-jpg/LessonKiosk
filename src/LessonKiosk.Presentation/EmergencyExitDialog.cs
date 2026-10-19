using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LessonKiosk.Enforcement;
using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Presentation;

/// <summary>
/// חלונית יציאת חירום מקורית ב-WPF הפועלת ישירות ברמת מערכת ההפעלה (עוקפת לחלוטין את הדפדפן וה-JavaScript).
/// מופעלת ע"י קיצור החומרה ב-InputGuard (Ctrl + Alt + Shift + F12) ומחייבת אימות סיסמת מנהל לפני שחרור הנעילה.
/// </summary>
public class EmergencyExitDialog : Window
{
    private readonly PasswordBox _passwordBox;
    private readonly TextBlock _errorBlock;
    private readonly Button _submitBtn;
    private readonly Func<string, Task<bool>> _verifier;
    private readonly ILockdownProvider? _lockdownProvider;

    public EmergencyExitDialog(Func<string, Task<bool>> verifier, ILockdownProvider? lockdownProvider)
    {
        _verifier = verifier ?? throw new ArgumentNullException(nameof(verifier));
        _lockdownProvider = lockdownProvider;

        Title = "יציאת חירום - שמעתא";
        try
        {
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(
                new Uri("pack://application:,,,/LessonKiosk.Presentation;component/app.ico", UriKind.RelativeOrAbsolute));
        }
        catch { }
        Width = 440;
        Height = 270;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowInTaskbar = false;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = new FontFamily("Segoe UI, Tahoma, Arial");

        Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
        BorderBrush = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB));
        BorderThickness = new Thickness(2);

        var rootGrid = new Grid
        {
            Margin = new Thickness(24)
        };
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Subtitle
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // PasswordBox
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Error text
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Buttons

        var header = new TextBlock
        {
            Text = "⚠️ יציאת חירום לתחזוקת Windows",
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A)),
            Margin = new Thickness(0, 0, 0, 8)
        };
        Grid.SetRow(header, 0);
        rootGrid.Children.Add(header);

        var subtitle = new TextBlock
        {
            Text = "נא להקיש סיסמת מנהל מערכת לשחרור מיידי של הנעילה:",
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
            Margin = new Thickness(0, 0, 0, 16)
        };
        Grid.SetRow(subtitle, 1);
        rootGrid.Children.Add(subtitle);

        _passwordBox = new PasswordBox
        {
            Height = 38,
            FontSize = 16,
            Background = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)),
            Foreground = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 4, 8, 4),
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 8)
        };
        _passwordBox.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter)
            {
                OnSubmit();
            }
            else if (e.Key == Key.Escape)
            {
                Close();
            }
        };
        Grid.SetRow(_passwordBox, 2);
        rootGrid.Children.Add(_passwordBox);

        _errorBlock = new TextBlock
        {
            Text = string.Empty,
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26)),
            Margin = new Thickness(0, 0, 0, 12),
            FontWeight = FontWeights.SemiBold
        };
        Grid.SetRow(_errorBlock, 3);
        rootGrid.Children.Add(_errorBlock);

        var buttonPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom
        };

        _submitBtn = new Button
        {
            Content = "יציאה ל-Windows",
            Height = 36,
            Width = 140,
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Background = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, 12, 0)
        };
        _submitBtn.Click += (s, e) => OnSubmit();
        buttonPanel.Children.Add(_submitBtn);

        var cancelBtn = new Button
        {
            Content = "ביטול",
            Height = 36,
            Width = 90,
            FontSize = 13,
            Background = new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9)),
            Foreground = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand
        };
        cancelBtn.Click += (s, e) => Close();
        buttonPanel.Children.Add(cancelBtn);

        Grid.SetRow(buttonPanel, 4);
        rootGrid.Children.Add(buttonPanel);

        Content = rootGrid;

        Loaded += (s, e) =>
        {
            _passwordBox.Focus();
        };
    }

    private async void OnSubmit()
    {
        string pwd = _passwordBox.Password;
        if (string.IsNullOrWhiteSpace(pwd))
        {
            _errorBlock.Text = "נא להזין סיסמה.";
            _passwordBox.Focus();
            return;
        }

        _submitBtn.IsEnabled = false;
        _errorBlock.Foreground = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB));
        _errorBlock.Text = "מאמת סיסמה...";

        try
        {
            bool isValid = await _verifier(pwd);
            if (isValid)
            {
                _errorBlock.Foreground = new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A));
                _errorBlock.Text = "סיסמה אומתה! שולחן העבודה של Windows עולה כעת...";

                // הפעלת יציאה מיידית ב-OS Thread עצמאי עם עדיפות עליונה ללא תור וללא נעילות
                var exitThread = new Thread(() =>
                {
                    try
                    {
                        if (_lockdownProvider != null)
                        {
                            _lockdownProvider.ExitToMaintenanceAsync(MaintenanceExitReason.AdminRequested).GetAwaiter().GetResult();
                        }
                        else
                        {
                            try
                            {
                                Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = false });
                            }
                            catch { }

                            LessonKiosk.Core.MaintenanceSignal.CreateSignal(100, "EmergencyExit");
                            Environment.Exit(100);
                        }
                    }
                    catch
                    {
                        LessonKiosk.Core.MaintenanceSignal.CreateSignal(100, "EmergencyExitFallback");
                        Environment.Exit(100);
                    }
                })
                {
                    IsBackground = true,
                    Priority = ThreadPriority.Highest
                };

                exitThread.Start();
            }
            else
            {
                _submitBtn.IsEnabled = true;
                _errorBlock.Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26));
                _errorBlock.Text = "סיסמת מנהל שגויה! הגישה נדחתה.";
                _passwordBox.Clear();
                _passwordBox.Focus();
            }
        }
        catch (Exception ex)
        {
            _submitBtn.IsEnabled = true;
            _errorBlock.Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26));
            _errorBlock.Text = $"שגיאה באימות: {ex.Message}";
            _passwordBox.Focus();
        }
    }
}
