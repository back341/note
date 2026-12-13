using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using WpfApplication = System.Windows.Application;
using WpfMessageBox = System.Windows.MessageBox;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using IOPath = System.IO.Path;

[assembly: AssemblyTitle("桌面便签")]
[assembly: AssemblyDescription("全透明桌面便签：Alt+A 编辑，Alt+S 保存并退出")]
[assembly: AssemblyProduct("桌面便签")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace DeskNote
{
    internal static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_APPWINDOW = 0x00040000;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_FRAMECHANGED = 0x0020;
        public const uint SWP_SHOWWINDOW = 0x0040;

        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        public const int SW_SHOW = 5;

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_NOREPEAT = 0x4000;
        public const uint VK_A = 0x41;
        public const uint VK_S = 0x53;

        public const int WM_HOTKEY = 0x0312;
        public const int WM_NCHITTEST = 0x0084;
        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int WM_SYSCOMMAND = 0x0112;
        public const int SC_MINIMIZE = 0xF020;
        public const int MA_NOACTIVATE = 3;
        public const int HTTRANSPARENT = -1;

        public const int WM_APP = 0x8000;
        public const int WM_APP_OPEN = WM_APP + 1;
        public const int WM_APP_QUIT = WM_APP + 2;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr SetFocus(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);
    }

    internal static class Program
    {
        private const string MutexName = @"Local\DeskNote.StickyNote.SingleInstance.9A41D2";
        internal const string WindowTitle = "桌面便签";

        [STAThread]
        private static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    SignalExistingInstance(args);
                    return;
                }

                Forms.Application.EnableVisualStyles();
                Forms.Application.SetCompatibleTextRenderingDefault(false);

                WpfApplication application = new WpfApplication();
                application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                NoteWindow window = null;

                try
                {
                    window = new NoteWindow(args);
                    application.Run(window);
                }
                catch (Exception ex)
                {
                    WpfMessageBox.Show(
                        "桌面便签启动失败。\r\n\r\n" + ex.Message,
                        "桌面便签",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
                finally
                {
                    if (window != null)
                    {
                        window.DisposeResources();
                    }
                }
            }
        }

        internal static bool HasArg(string[] args, string value)
        {
            if (args == null)
            {
                return false;
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        internal static string GetArgValue(string[] args, string name)
        {
            if (args == null)
            {
                return null;
            }

            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }

        private static void SignalExistingInstance(string[] args)
        {
            IntPtr hwnd = IntPtr.Zero;
            for (int i = 0; i < 20; i++)
            {
                hwnd = Native.FindWindow(null, WindowTitle);
                if (hwnd != IntPtr.Zero)
                {
                    break;
                }
                Thread.Sleep(100);
            }

            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            uint message = HasArg(args, "--quit")
                ? (uint)Native.WM_APP_QUIT
                : (uint)Native.WM_APP_OPEN;

            Native.PostMessage(hwnd, message, IntPtr.Zero, IntPtr.Zero);
        }
    }

    internal sealed class NoteWindow : Window
    {
        private const int HotkeyEdit = 0x4E01;
        private const int HotkeySave = 0x4E02;
        private const int HotkeyDigitBase = 0x4E10;
        private const int HotkeyAltDigitBase = 0x4E20;

        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "DeskNoteSticky";

        private static readonly WpfColor Cream = WpfColor.FromRgb(255, 248, 232);
        private static readonly WpfColor Muted = WpfColor.FromRgb(230, 216, 192);
        private static readonly WpfColor Faint = WpfColor.FromRgb(205, 188, 160);
        private static readonly WpfColor Accent = WpfColor.FromRgb(242, 179, 92);
        private static readonly WpfColor AccentDeep = WpfColor.FromRgb(211, 145, 60);
        private static readonly WpfColor Danger = WpfColor.FromRgb(232, 122, 98);

        private enum ShortcutAction
        {
            None,
            Edit,
            SaveExit
        }

        private readonly bool startInEdit;

        private string dataDirectory;
        private string notesDirectory;
        private string legacyNotePath;
        private string notePath;
        private string currentNoteId;
        private string settingsPath;
        private string windowBoundsPath;
        private string currentText = string.Empty;
        private readonly bool isSecondaryWindow;
        private string requestedNoteId;
        private DateTime lastKnownNoteWrite = DateTime.MinValue;

        private static readonly List<NoteWindow> OpenWindows = new List<NoteWindow>();

        private Grid root;
        private Border editHitLayer;
        private Grid header;
        private Border editDragBar;
        private WpfButton menuButton;
        private Border menuHitTarget;
        private StackPanel dragGrip;
        private Ellipse accentDot;
        private TextBlock titleText;
        private WpfButton closeWindowButton;
        private TextBlock windowNumberText;
        private TextBlock noteText;
        private TextBox editor;
        private TextBlock placeholder;
        private TextBlock savedText;
        private TextBlock countText;
        private WpfButton saveButton;
        private Thumb resizeThumb;
        private Grid noteListOverlay;
        private Border noteListDismiss;
        private ScrollViewer noteListScroll;
        private StackPanel noteListItems;

        private Forms.NotifyIcon trayIcon;
        private System.Drawing.Icon applicationIcon;
        private Forms.ContextMenuStrip trayMenu;
        private Forms.ToolStripMenuItem editMenuItem;
        private Forms.ToolStripMenuItem saveMenuItem;
        private Forms.ToolStripMenuItem startupMenuItem;

        private DispatcherTimer pinTimer;
        private DispatcherTimer settingsTimer;
        private DispatcherTimer savedToastTimer;
        private DispatcherTimer shortcutTimer;
        private DispatcherTimer digitPollTimer;

        private HwndSource hwndSource;
        private IntPtr hwnd = IntPtr.Zero;
        private IntPtr previousForeground = IntPtr.Zero;
        private uint taskbarCreatedMessage;

        private bool loaded;
        private bool editing;
        private bool noteListOpen;
        private string pendingDeleteNoteId;
        private bool reallyExit;
        private bool hotkeyEditRegistered;
        private bool hotkeySaveRegistered;
        private bool startEditWhenLoaded;
        private DateTime savedToastUntil = DateTime.MinValue;
        private int windowNumber;
        private ShortcutAction pendingShortcutAction;
        private bool digitHotkeysRegistered;
        private readonly bool[] digitKeyWasDown = new bool[10];

        private double savedLeft = double.NaN;
        private double savedTop = double.NaN;
        private double savedWidth = double.NaN;
        private double savedHeight = double.NaN;
        private bool hasSavedBounds;

        public NoteWindow(string[] args)
        {
            isSecondaryWindow = Program.HasArg(args, "--new-window");
            requestedNoteId = Program.GetArgValue(args, "--note");
            windowNumber = AllocateWindowNumber();
            startInEdit = isSecondaryWindow || Program.HasArg(args, "--edit");
            startEditWhenLoaded = startInEdit;

            ResolveDataDirectory();
            LoadSettings();
            LoadNote();

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = true;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Title = isSecondaryWindow
                ? Program.WindowTitle + " · 窗口 " +
                  windowNumber.ToString(CultureInfo.InvariantCulture) + " · " +
                  BuildNoteTitle(currentText)
                : Program.WindowTitle;
            Topmost = false;
            MinWidth = 320;
            MinHeight = 220;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

            BuildUi();
            ApplyInitialBounds();
            if (!isSecondaryWindow)
            {
                CreateTray();
            }
            CreateTimers();
            OpenWindows.Add(this);

            Loaded += WindowLoaded;
            Closing += WindowClosing;
            Closed += WindowClosed;
            LocationChanged += WindowLocationChanged;
            SizeChanged += WindowSizeChanged;
            StateChanged += WindowStateChanged;
            PreviewKeyDown += WindowPreviewKeyDown;
            Deactivated += WindowDeactivated;

            if (WpfApplication.Current != null)
            {
                WpfApplication.Current.SessionEnding += ApplicationSessionEnding;
            }
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            WindowSourceInitialized(this, e);
        }

        private void WindowSourceInitialized(object sender, EventArgs e)
        {
            if (hwnd != IntPtr.Zero)
            {
                return;
            }

            hwnd = new WindowInteropHelper(this).Handle;
            hwndSource = HwndSource.FromHwnd(hwnd);
            if (hwndSource != null)
            {
                hwndSource.AddHook(WindowProc);
            }

            int style = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            style |= Native.WS_EX_APPWINDOW;
            style &= ~Native.WS_EX_TOOLWINDOW;
            Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, style);

            if (!isSecondaryWindow)
            {
                RegisterEditHotkey();
                RegisterSaveHotkey();
            }
            taskbarCreatedMessage = Native.RegisterWindowMessage("TaskbarCreated");
            ApplyIdleStyles();
        }

        private void WindowLoaded(object sender, RoutedEventArgs e)
        {
            loaded = true;
            ApplyIdleStyles();
            PinToDesktop();
            UpdateEditingVisuals();
            UpdateTrayMenuState();

            if (startEditWhenLoaded)
            {
                Dispatcher.BeginInvoke(new Action(EnterEditMode), DispatcherPriority.Input);
            }
        }

        private void WindowClosing(object sender, CancelEventArgs e)
        {
            // Closing from the taskbar, Alt+F4, or the tray all save the
            // current note and exit. Cancel only when saving fails.
            if (editing && !SaveNote())
            {
                e.Cancel = true;
                return;
            }

            reallyExit = true;
            SaveSettings();
            UnregisterAllHotkeys();
        }

        private void WindowClosed(object sender, EventArgs e)
        {
            OpenWindows.Remove(this);
            UnregisterAllHotkeys();
            DisposeResources();

            if (isSecondaryWindow)
            {
                return;
            }

            // Closing the main note quits the app, but other note windows
            // must save their content first.
            NoteWindow[] others = OpenWindows.ToArray();
            for (int i = 0; i < others.Length; i++)
            {
                others[i].Close();
            }

            if (WpfApplication.Current != null)
            {
                WpfApplication.Current.Shutdown();
            }
        }

        private void WindowLocationChanged(object sender, EventArgs e)
        {
            ScheduleSettingsSave();
        }

        private void WindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            ScheduleSettingsSave();
        }

        private void WindowStateChanged(object sender, EventArgs e)
        {
            if (!editing && WindowState == WindowState.Minimized)
            {
                // "Show desktop" may try to minimize every top-level window.
                // A desktop note must survive it, so restore without activation.
                WindowState = WindowState.Normal;
                Dispatcher.BeginInvoke(new Action(PinToDesktop), DispatcherPriority.Background);
            }
        }

        private void WindowDeactivated(object sender, EventArgs e)
        {
            if (!editing)
            {
                PinToDesktop();
            }
        }

        private void WindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!editing)
            {
                return;
            }

            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape && noteListOpen)
            {
                CloseNoteList();
                e.Handled = true;
                return;
            }

            if (key == Key.S && (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt)
            {
                SaveAndExit();
                e.Handled = true;
            }
            else if (key == Key.S && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                SaveAndExit();
                e.Handled = true;
            }
        }

        private void ApplicationSessionEnding(object sender, SessionEndingCancelEventArgs e)
        {
            reallyExit = true;
            if (editing)
            {
                SaveNote();
            }
            SaveSettings();
            UnregisterAllHotkeys();
        }

        private void BuildUi()
        {
            root = new Grid();
            root.ClipToBounds = true;
            // A nearly invisible background keeps the whole window hit-testable
            // while editing. Fully transparent (alpha 0) pixels of a layered
            // WPF window let mouse input pass through to the window below.
            // Idle click-through is still enforced by WS_EX_TRANSPARENT.
            root.Background = new SolidColorBrush(WpfColor.FromArgb(1, 0, 0, 0));
            Content = root;

            editHitLayer = new Border();
            editHitLayer.Background = Brushes.Transparent;
            // Keep the editor's hit layer below the top bar so it can never
            // interfere with the hamburger or the drag area.
            editHitLayer.Margin = new Thickness(0, 42, 0, 0);
            editHitLayer.Visibility = Visibility.Collapsed;
            editHitLayer.MouseLeftButtonDown += EditHitLayerMouseDown;
            root.Children.Add(editHitLayer);

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            root.Children.Add(layout);

            header = new Grid();
            // Leave a dedicated menu zone at the far left, then a clear gap
            // before the drag area starts.
            header.Margin = new Thickness(6, 0, 20, 0);
            header.Background = Brushes.Transparent;
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.MouseLeftButtonDown += HeaderMouseDown;
            Grid.SetRow(header, 0);
            layout.Children.Add(header);

            editDragBar = new Border();
            editDragBar.Height = 34;
            editDragBar.CornerRadius = new CornerRadius(9);
            editDragBar.Background = Brushes.Transparent;
            editDragBar.BorderThickness = new Thickness(0);
            editDragBar.VerticalAlignment = VerticalAlignment.Top;
            editDragBar.Visibility = Visibility.Collapsed;
            editDragBar.Cursor = Cursors.SizeAll;
            editDragBar.MouseLeftButtonDown += HeaderMouseDown;
            editDragBar.Margin = new Thickness(14, 0, 0, 0);
            Grid.SetColumn(editDragBar, 1);
            Grid.SetColumnSpan(editDragBar, 3);
            header.Children.Add(editDragBar);

            dragGrip = new StackPanel();
            dragGrip.Orientation = Orientation.Vertical;
            dragGrip.VerticalAlignment = VerticalAlignment.Center;
            dragGrip.HorizontalAlignment = HorizontalAlignment.Left;
            dragGrip.Width = 16;
            dragGrip.Margin = new Thickness(18, 0, 0, 0);
            dragGrip.Background = Brushes.Transparent;
            for (int i = 0; i < 3; i++)
            {
                Border gripLine = new Border();
                gripLine.Width = 16;
                gripLine.Height = 2;
                gripLine.HorizontalAlignment = HorizontalAlignment.Center;
                gripLine.CornerRadius = new CornerRadius(1);
                gripLine.Background = new SolidColorBrush(Cream);
                gripLine.Margin = new Thickness(0, 2, 0, 2);
                dragGrip.Children.Add(gripLine);
            }

            // A large, dedicated hit area in the top-left corner. It lives on
            // the root layer instead of the draggable header so the click can
            // never be mistaken for a window drag.
            menuButton = new WpfButton();
            menuButton.Content = dragGrip;
            menuButton.Width = 84;
            menuButton.Height = 44;
            menuButton.Padding = new Thickness(0);
            menuButton.Margin = new Thickness(0);
            menuButton.Background = Brushes.Transparent;
            menuButton.HorizontalAlignment = HorizontalAlignment.Left;
            menuButton.VerticalAlignment = VerticalAlignment.Top;
            menuButton.HorizontalContentAlignment = HorizontalAlignment.Left;
            menuButton.VerticalContentAlignment = VerticalAlignment.Center;
            menuButton.Cursor = Cursors.Hand;
            Panel.SetZIndex(menuButton, 60);
            menuButton.FocusVisualStyle = null;
            menuButton.Style = CreateButtonStyle();
            menuButton.Template = CreateButtonTemplate();
            menuButton.Visibility = Visibility.Collapsed;
            menuButton.Click += MenuButtonClick;
            System.Windows.Automation.AutomationProperties.SetName(menuButton, "便签列表");
            root.Children.Add(menuButton);

            // The button's transparent padding is not reliably hit-testable,
            // so put a dedicated transparent click layer over the whole area.
            menuHitTarget = new Border();
            menuHitTarget.Width = 84;
            menuHitTarget.Height = 44;
            menuHitTarget.Background = Brushes.Transparent;
            menuHitTarget.HorizontalAlignment = HorizontalAlignment.Left;
            menuHitTarget.VerticalAlignment = VerticalAlignment.Top;
            menuHitTarget.Cursor = Cursors.Hand;
            menuHitTarget.MouseLeftButtonDown += MenuHitTargetMouseDown;
            menuHitTarget.Visibility = Visibility.Collapsed;
            Panel.SetZIndex(menuHitTarget, 61);
            root.Children.Add(menuHitTarget);

            accentDot = new Ellipse();
            accentDot.Width = 7;
            accentDot.Height = 7;
            accentDot.Fill = new SolidColorBrush(Accent);
            accentDot.VerticalAlignment = VerticalAlignment.Center;
            accentDot.Margin = new Thickness(14, 0, 10, 0);
            accentDot.Effect = CreateShadow(4, 0.75, 1);
            Grid.SetColumn(accentDot, 1);
            header.Children.Add(accentDot);

            titleText = CreateText("桌面便签", 12.5, FontWeights.SemiBold, Cream);
            titleText.VerticalAlignment = VerticalAlignment.Center;
            titleText.Effect = CreateShadow(3.5, 0.9, 0);
            Grid.SetColumn(titleText, 2);
            header.Children.Add(titleText);

            closeWindowButton = new WpfButton();
            closeWindowButton.Content = "窗口 " +
                                        windowNumber.ToString(CultureInfo.InvariantCulture) +
                                        " · 关闭窗口";
            closeWindowButton.FontFamily = new FontFamily("Microsoft YaHei UI");
            closeWindowButton.FontSize = 10.5;
            closeWindowButton.Padding = new Thickness(4, 2, 4, 2);
            closeWindowButton.Height = 24;
            closeWindowButton.HorizontalAlignment = HorizontalAlignment.Right;
            closeWindowButton.VerticalAlignment = VerticalAlignment.Center;
            closeWindowButton.HorizontalContentAlignment = HorizontalAlignment.Center;
            closeWindowButton.VerticalContentAlignment = VerticalAlignment.Center;
            closeWindowButton.Cursor = Cursors.Hand;
            closeWindowButton.FocusVisualStyle = null;
            closeWindowButton.Style = CreateButtonStyle();
            closeWindowButton.Template = CreateButtonTemplate();
            closeWindowButton.Visibility = Visibility.Collapsed;
            closeWindowButton.Click += delegate { Close(); };
            System.Windows.Automation.AutomationProperties.SetName(
                closeWindowButton,
                "关闭窗口 " + windowNumber.ToString(CultureInfo.InvariantCulture));
            Grid.SetColumn(closeWindowButton, 3);
            header.Children.Add(closeWindowButton);

            Grid body = new Grid();
            body.Margin = new Thickness(20, 6, 20, 4);
            body.ClipToBounds = true;
            Grid.SetRow(body, 1);
            layout.Children.Add(body);

            noteText = CreateText(string.Empty, 15, FontWeights.Normal, Cream);
            noteText.TextWrapping = TextWrapping.Wrap;
            noteText.LineHeight = 25;
            noteText.VerticalAlignment = VerticalAlignment.Top;
            noteText.Effect = CreateShadow(3.2, 0.9, 0);
            noteText.TextTrimming = TextTrimming.CharacterEllipsis;
            body.Children.Add(noteText);

            editor = new TextBox();
            editor.FontFamily = new FontFamily("Microsoft YaHei UI");
            editor.FontSize = 15;
            editor.Foreground = new SolidColorBrush(Cream);
            editor.Background = Brushes.Transparent;
            editor.BorderThickness = new Thickness(0);
            editor.Padding = new Thickness(0);
            editor.Margin = new Thickness(0);
            editor.AcceptsReturn = true;
            editor.TextWrapping = TextWrapping.Wrap;
            editor.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            editor.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            editor.CaretBrush = new SolidColorBrush(Cream);
            editor.SelectionBrush = new SolidColorBrush(Accent);
            editor.SelectionOpacity = 0.28;
            SpellCheck.SetIsEnabled(editor, false);
            editor.Visibility = Visibility.Collapsed;
            editor.Effect = CreateShadow(3.2, 0.9, 0);
            editor.TextChanged += EditorTextChanged;
            editor.GotKeyboardFocus += EditorFocusChanged;
            editor.LostKeyboardFocus += EditorFocusChanged;
            body.Children.Add(editor);

            placeholder = CreateText("写点什么…", 15, FontWeights.Normal, Faint);
            placeholder.Margin = new Thickness(1, 1, 0, 0);
            placeholder.VerticalAlignment = VerticalAlignment.Top;
            placeholder.IsHitTestVisible = false;
            placeholder.Visibility = Visibility.Collapsed;
            placeholder.Effect = CreateShadow(4, 0.8, 0);
            body.Children.Add(placeholder);

            Grid footer = new Grid();
            footer.Margin = new Thickness(20, 0, 20, 0);
            Grid.SetRow(footer, 2);
            layout.Children.Add(footer);

            countText = CreateText("0 字", 11.5, FontWeights.Normal, Faint);
            countText.VerticalAlignment = VerticalAlignment.Center;
            countText.HorizontalAlignment = HorizontalAlignment.Left;
            countText.Effect = CreateShadow(5, 0.85, 0);
            countText.Visibility = Visibility.Collapsed;
            footer.Children.Add(countText);

            savedText = CreateText("✓ 已保存", 11.5, FontWeights.Normal, Accent);
            savedText.HorizontalAlignment = HorizontalAlignment.Right;
            savedText.VerticalAlignment = VerticalAlignment.Center;
            savedText.Effect = CreateShadow(5, 0.9, 0);
            savedText.Visibility = Visibility.Collapsed;
            footer.Children.Add(savedText);

            saveButton = new WpfButton();
            saveButton.Content = "保存并退出";
            saveButton.FontFamily = new FontFamily("Microsoft YaHei UI");
            saveButton.FontSize = 12.5;
            saveButton.FontWeight = FontWeights.SemiBold;
            saveButton.Padding = new Thickness(16, 6, 16, 6);
            saveButton.Effect = CreateShadow(3.2, 0.9, 0);
            saveButton.Width = 132;
            saveButton.Height = 34;
            saveButton.HorizontalAlignment = HorizontalAlignment.Right;
            saveButton.VerticalAlignment = VerticalAlignment.Center;
            saveButton.HorizontalContentAlignment = HorizontalAlignment.Center;
            saveButton.VerticalContentAlignment = VerticalAlignment.Center;
            saveButton.Cursor = Cursors.Hand;
            saveButton.FocusVisualStyle = null;
            saveButton.Style = CreateButtonStyle();
            saveButton.Template = CreateButtonTemplate();
            saveButton.Visibility = Visibility.Collapsed;
            saveButton.Click += SaveButtonClick;
            footer.Children.Add(saveButton);

            resizeThumb = new Thumb();
            resizeThumb.Width = 16;
            resizeThumb.Height = 16;
            resizeThumb.HorizontalAlignment = HorizontalAlignment.Right;
            resizeThumb.VerticalAlignment = VerticalAlignment.Bottom;
            resizeThumb.Margin = new Thickness(0, 0, 2, 2);
            resizeThumb.Cursor = Cursors.SizeNWSE;
            resizeThumb.Background = Brushes.Transparent;
            resizeThumb.Template = CreateGripTemplate();
            resizeThumb.Visibility = Visibility.Collapsed;
            resizeThumb.DragDelta += ResizeThumbDragDelta;
            root.Children.Add(resizeThumb);

            noteListOverlay = new Grid();
            noteListOverlay.Margin = new Thickness(0, 42, 0, 0);
            noteListOverlay.Visibility = Visibility.Collapsed;
            root.Children.Add(noteListOverlay);

            noteListDismiss = new Border();
            noteListDismiss.Background = Brushes.Transparent;
            noteListDismiss.MouseLeftButtonDown += NoteListDismissMouseDown;
            noteListOverlay.Children.Add(noteListDismiss);

            noteListScroll = new ScrollViewer();
            noteListScroll.Margin = new Thickness(20, 2, 20, 10);
            noteListScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            noteListScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            noteListScroll.Focusable = false;
            noteListOverlay.Children.Add(noteListScroll);

            noteListItems = new StackPanel();
            noteListItems.Orientation = Orientation.Vertical;
            noteListScroll.Content = noteListItems;

            windowNumberText = CreateText(
                windowNumber.ToString(CultureInfo.InvariantCulture),
                24,
                FontWeights.Bold,
                Accent);
            windowNumberText.HorizontalAlignment = HorizontalAlignment.Right;
            windowNumberText.VerticalAlignment = VerticalAlignment.Top;
            windowNumberText.Margin = new Thickness(0, 2, 14, 0);
            windowNumberText.Effect = CreateShadow(6, 0.95, 1);
            windowNumberText.IsHitTestVisible = false;
            windowNumberText.Visibility = Visibility.Collapsed;
            System.Windows.Automation.AutomationProperties.SetName(
                windowNumberText,
                "窗口编号 " + windowNumber.ToString(CultureInfo.InvariantCulture));
            Panel.SetZIndex(windowNumberText, 60);
            root.Children.Add(windowNumberText);

            noteText.Text = currentText;
            UpdateEditingVisuals();
        }

        private TextBlock CreateText(string text, double size, FontWeight weight, WpfColor color)
        {
            TextBlock block = new TextBlock();
            block.Text = text;
            block.FontFamily = new FontFamily("Microsoft YaHei UI");
            block.FontSize = size;
            block.FontWeight = weight;
            block.Foreground = new SolidColorBrush(color);
            TextOptions.SetTextFormattingMode(block, TextFormattingMode.Display);
            return block;
        }

        private static DropShadowEffect CreateShadow(double blur, double opacity, double depth)
        {
            DropShadowEffect shadow = new DropShadowEffect();
            shadow.Color = Colors.Black;
            shadow.BlurRadius = blur;
            shadow.Opacity = opacity;
            shadow.ShadowDepth = depth;
            shadow.Direction = 270;
            return shadow;
        }

        private static ControlTemplate CreateButtonTemplate()
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "bd");
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            border.SetValue(Border.BorderThicknessProperty, new Thickness(0));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(WpfButton.PaddingProperty));

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(
                ContentPresenter.HorizontalAlignmentProperty,
                new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            presenter.SetValue(
                ContentPresenter.VerticalAlignmentProperty,
                new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
            border.AppendChild(presenter);

            ControlTemplate template = new ControlTemplate(typeof(WpfButton));
            template.VisualTree = border;
            return template;
        }

        private static Style CreateButtonStyle()
        {
            Style style = new Style(typeof(WpfButton));
            style.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Cream)));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Accent)));
            style.Triggers.Add(hover);

            Trigger pressed = new Trigger();
            pressed.Property = ButtonBase.IsPressedProperty;
            pressed.Value = true;
            pressed.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(AccentDeep)));
            style.Triggers.Add(pressed);

            return style;
        }

        private static Style CreateDangerButtonStyle()
        {
            Style style = new Style(typeof(WpfButton));
            style.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Faint)));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Danger)));
            style.Triggers.Add(hover);

            Trigger pressed = new Trigger();
            pressed.Property = ButtonBase.IsPressedProperty;
            pressed.Value = true;
            pressed.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(Danger)));
            style.Triggers.Add(pressed);

            return style;
        }

        private void MenuButtonClick(object sender, RoutedEventArgs e)
        {
            ToggleNoteList();
        }

        private void MenuHitTargetMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!editing || e.ChangedButton != MouseButton.Left)
            {
                return;
            }

            e.Handled = true;
            ToggleNoteList();
        }

        private void ToggleNoteList()
        {
            if (!editing)
            {
                return;
            }

            if (noteListOpen)
            {
                CloseNoteList();
            }
            else
            {
                OpenNoteList();
            }
        }

        private void NoteListDismissMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (editing && noteListOpen && e.ChangedButton == MouseButton.Left)
            {
                e.Handled = true;
                CloseNoteList();
            }
        }

        private void OpenNoteList()
        {
            if (!editing || noteListOpen)
            {
                return;
            }

            if (!SaveNote())
            {
                return;
            }

            noteListOpen = true;
            pendingDeleteNoteId = null;
            RefreshNoteList();
            UpdateEditingVisuals();
        }

        private void CloseNoteList()
        {
            if (!noteListOpen)
            {
                return;
            }

            noteListOpen = false;
            pendingDeleteNoteId = null;
            UpdateEditingVisuals();

            if (editing)
            {
                editor.Focus();
                Keyboard.Focus(editor);
            }
        }

        private void RefreshNoteList()
        {
            if (noteListItems == null)
            {
                return;
            }

            noteListItems.Children.Clear();

            if (!string.IsNullOrEmpty(pendingDeleteNoteId) &&
                !IsValidNoteId(pendingDeleteNoteId))
            {
                pendingDeleteNoteId = null;
            }

            WpfButton newButton = CreateNoteListButton("＋   新建便签", null, false);
            newButton.FontWeight = FontWeights.SemiBold;
            newButton.Click += delegate { CreateNewNote(); };
            noteListItems.Children.Add(newButton);

            string[] files = Directory.GetFiles(notesDirectory, "*.txt");
            Array.Sort(files, delegate(string left, string right)
            {
                return File.GetLastWriteTime(right).CompareTo(File.GetLastWriteTime(left));
            });

            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                string id = IOPath.GetFileName(file);
                string content = string.Empty;
                try
                {
                    content = File.ReadAllText(file, Encoding.UTF8);
                }
                catch
                {
                }

                string title = BuildNoteTitle(content);
                string marker = id == currentNoteId ? "● " : "○ ";
                WpfButton item = CreateNoteListButton(marker + title, id, id == currentNoteId);
                string noteId = id;
                item.Click += delegate { SwitchToNote(noteId); };

                Grid row = new Grid();
                row.HorizontalAlignment = HorizontalAlignment.Stretch;
                row.Margin = new Thickness(0, 0, 0, 1);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                Grid.SetColumn(item, 0);
                row.Children.Add(item);

                WpfButton openWindowButton = CreateOpenWindowButton(id, title);
                Grid.SetColumn(openWindowButton, 1);
                row.Children.Add(openWindowButton);

                WpfButton deleteButton = CreateDeleteButton(id, title);
                Grid.SetColumn(deleteButton, 2);
                row.Children.Add(deleteButton);

                noteListItems.Children.Add(row);
            }
        }

        private WpfButton CreateNoteListButton(string text, string noteId, bool current)
        {
            WpfButton button = new WpfButton();
            button.Content = text;
            button.Tag = noteId;
            button.Style = CreateButtonStyle();
            button.Template = CreateButtonTemplate();
            button.FontFamily = new FontFamily("Microsoft YaHei UI");
            button.FontSize = 12;
            button.FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.VerticalContentAlignment = VerticalAlignment.Center;
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.Height = 27;
            button.Padding = new Thickness(2, 3, 2, 3);
            button.Margin = new Thickness(0, 1, 0, 1);
            button.Cursor = Cursors.Hand;
            button.FocusVisualStyle = null;
            button.Effect = CreateShadow(5, 0.95, 0);
            return button;
        }

        private WpfButton CreateDeleteButton(string noteId, string noteTitle)
        {
            bool pending = string.Equals(pendingDeleteNoteId, noteId, StringComparison.Ordinal);
            WpfButton button = new WpfButton();
            button.Content = pending ? "确认删除" : "删除";
            button.Tag = noteId;
            button.Style = CreateDangerButtonStyle();
            button.Template = CreateButtonTemplate();
            button.FontFamily = new FontFamily("Microsoft YaHei UI");
            button.FontSize = 11;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.VerticalContentAlignment = VerticalAlignment.Center;
            button.Width = 58;
            button.Height = 27;
            button.Padding = new Thickness(2, 3, 2, 3);
            button.Margin = new Thickness(4, 1, 0, 1);
            button.Cursor = Cursors.Hand;
            button.FocusVisualStyle = null;
            button.Effect = CreateShadow(4, 0.9, 0);
            if (pending)
            {
                button.Foreground = new SolidColorBrush(Danger);
            }
            System.Windows.Automation.AutomationProperties.SetName(
                button,
                (pending ? "确认删除 " : "删除 ") + noteTitle);
            button.Click += delegate { HandleDeleteClick(noteId); };
            return button;
        }

        private WpfButton CreateOpenWindowButton(string noteId, string noteTitle)
        {
            WpfButton button = new WpfButton();
            button.Content = "新窗口";
            button.Tag = noteId;
            button.Style = CreateButtonStyle();
            button.Template = CreateButtonTemplate();
            button.FontFamily = new FontFamily("Microsoft YaHei UI");
            button.FontSize = 11;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.VerticalContentAlignment = VerticalAlignment.Center;
            button.Width = 58;
            button.Height = 27;
            button.Padding = new Thickness(2, 3, 2, 3);
            button.Margin = new Thickness(4, 1, 0, 1);
            button.Cursor = Cursors.Hand;
            button.FocusVisualStyle = null;
            button.Effect = CreateShadow(4, 0.9, 0);
            System.Windows.Automation.AutomationProperties.SetName(
                button,
                "在新窗口打开 " + noteTitle);
            button.Click += delegate { OpenNoteInNewWindow(noteId); };
            return button;
        }

        private void OpenNoteInNewWindow(string noteId)
        {
            if (!IsValidNoteId(noteId))
            {
                RefreshNoteList();
                return;
            }

            if (OpenWindows.Count >= 9)
            {
                WpfMessageBox.Show(
                    this,
                    "最多同时打开 9 个便签窗口。\r\n请先关闭一个窗口再试。",
                    "桌面便签",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (editing && !SaveNote())
            {
                return;
            }

            try
            {
                NoteWindow window = new NoteWindow(new string[]
                {
                    "--new-window",
                    "--note",
                    noteId
                });
                window.Show();
            }
            catch (Exception ex)
            {
                LogError(ex);
                WpfMessageBox.Show(
                    this,
                    "在新窗口打开便签失败。\r\n\r\n" + ex.Message,
                    "桌面便签",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private void HandleDeleteClick(string noteId)
        {
            if (string.Equals(pendingDeleteNoteId, noteId, StringComparison.Ordinal))
            {
                DeleteNote(noteId);
            }
            else
            {
                pendingDeleteNoteId = noteId;
                RefreshNoteList();
            }
        }

        private void DeleteNote(string noteId)
        {
            if (!IsValidNoteId(noteId))
            {
                pendingDeleteNoteId = null;
                RefreshNoteList();
                return;
            }

            bool wasCurrent = string.Equals(noteId, currentNoteId, StringComparison.Ordinal);
            string path = IOPath.Combine(notesDirectory, noteId);

            try
            {
                File.Delete(path);
                pendingDeleteNoteId = null;

                if (wasCurrent)
                {
                    string nextId = NewestNoteId();
                    if (string.IsNullOrEmpty(nextId))
                    {
                        nextId = NewNoteFileName();
                        File.WriteAllText(
                            IOPath.Combine(notesDirectory, nextId),
                            string.Empty,
                            new UTF8Encoding(false));
                    }

                    currentNoteId = nextId;
                    notePath = IOPath.Combine(notesDirectory, nextId);
                    currentText = File.ReadAllText(notePath, Encoding.UTF8);
                    lastKnownNoteWrite = File.GetLastWriteTimeUtc(notePath);
                    editor.Text = currentText;
                    editor.CaretIndex = EditorLength;
                    noteText.Text = currentText;
                    SaveSettings();
                }
            }
            catch (Exception ex)
            {
                LogError(ex);
                WpfMessageBox.Show(
                    this,
                    "删除便签失败。\r\n\r\n" + ex.Message,
                    "桌面便签",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            RefreshNoteList();
            UpdateEditingVisuals();
        }

        private static string BuildNoteTitle(string text)
        {
            string title = "空便签";
            if (!string.IsNullOrEmpty(text))
            {
                string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] lines = normalized.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length > 0)
                    {
                        title = line;
                        break;
                    }
                }
            }

            title = title.Replace("\t", " ").Trim();
            if (title.Length == 0)
            {
                title = "空便签";
            }
            if (title.Length > 20)
            {
                title = title.Substring(0, 20) + "…";
            }
            return title;
        }

        private void CreateNewNote()
        {
            if (!editing)
            {
                return;
            }

            if (!SaveNote())
            {
                return;
            }

            try
            {
                string id = NewNoteFileName();
                File.WriteAllText(
                    IOPath.Combine(notesDirectory, id),
                    string.Empty,
                    new UTF8Encoding(false));

                currentNoteId = id;
                notePath = IOPath.Combine(notesDirectory, id);
                currentText = string.Empty;
                lastKnownNoteWrite = File.GetLastWriteTimeUtc(notePath);
                editor.Text = string.Empty;
                editor.CaretIndex = 0;
                noteText.Text = string.Empty;
                noteListOpen = false;
                pendingDeleteNoteId = null;
                SaveSettings();
                UpdateEditingVisuals();
                editor.Focus();
                Keyboard.Focus(editor);
            }
            catch (Exception ex)
            {
                LogError(ex);
                WpfMessageBox.Show(
                    this,
                    "新建便签失败。\r\n\r\n" + ex.Message,
                    "桌面便签",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private void SwitchToNote(string noteId)
        {
            if (!editing || string.IsNullOrEmpty(noteId))
            {
                return;
            }

            if (noteId == currentNoteId)
            {
                CloseNoteList();
                return;
            }

            if (!IsValidNoteId(noteId))
            {
                RefreshNoteList();
                return;
            }

            if (!SaveNote())
            {
                return;
            }

            try
            {
                string path = IOPath.Combine(notesDirectory, noteId);
                currentText = File.ReadAllText(path, Encoding.UTF8);
                lastKnownNoteWrite = File.GetLastWriteTimeUtc(path);
                currentNoteId = noteId;
                notePath = path;
                editor.Text = currentText;
                editor.CaretIndex = EditorLength;
                noteText.Text = currentText;
                noteListOpen = false;
                pendingDeleteNoteId = null;
                SaveSettings();
                UpdateEditingVisuals();
                editor.Focus();
                Keyboard.Focus(editor);
            }
            catch (Exception ex)
            {
                LogError(ex);
                WpfMessageBox.Show(
                    this,
                    "切换便签失败。\r\n\r\n" + ex.Message,
                    "桌面便签",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private static ControlTemplate CreateGripTemplate()
        {
            FrameworkElementFactory grid = new FrameworkElementFactory(typeof(Grid));
            grid.SetValue(Grid.BackgroundProperty, Brushes.Transparent);

            AddGripLine(grid, 5, 13, 13, 5);
            AddGripLine(grid, 9, 13, 13, 9);
            AddGripLine(grid, 12, 13, 13, 12);

            ControlTemplate template = new ControlTemplate(typeof(Thumb));
            template.VisualTree = grid;
            return template;
        }

        private static void AddGripLine(FrameworkElementFactory parent, double x1, double y1, double x2, double y2)
        {
            FrameworkElementFactory line = new FrameworkElementFactory(typeof(Line));
            line.SetValue(Line.X1Property, x1);
            line.SetValue(Line.Y1Property, y1);
            line.SetValue(Line.X2Property, x2);
            line.SetValue(Line.Y2Property, y2);
            line.SetValue(Line.StrokeProperty, new SolidColorBrush(WpfColor.FromArgb(155, 242, 179, 92)));
            line.SetValue(Line.StrokeThicknessProperty, 1.2);
            parent.AppendChild(line);
        }

        private void ApplyInitialBounds()
        {
            double width = hasSavedBounds ? savedWidth : 380;
            double height = hasSavedBounds ? savedHeight : 300;
            if (width < 320)
            {
                width = 380;
            }
            if (height < 220)
            {
                height = 300;
            }

            if (isSecondaryWindow)
            {
                double storedLeft;
                double storedTop;
                double storedWidth;
                double storedHeight;
                if (TryGetWindowBounds(
                        currentNoteId,
                        out storedLeft,
                        out storedTop,
                        out storedWidth,
                        out storedHeight))
                {
                    if (storedWidth >= MinWidth)
                    {
                        width = storedWidth;
                    }
                    if (storedHeight >= MinHeight)
                    {
                        height = storedHeight;
                    }
                    if (IsOnScreen(storedLeft, storedTop, width, height))
                    {
                        Width = width;
                        Height = height;
                        Left = storedLeft;
                        Top = storedTop;
                        return;
                    }
                }

                Rect workArea = SystemParameters.WorkArea;
                double baseLeft = hasSavedBounds ? savedLeft : workArea.Right - width - 32;
                double baseTop = hasSavedBounds ? savedTop : workArea.Top + 36;
                int offset = 24 * OpenWindows.Count;

                Width = width;
                Height = height;
                Left = Math.Min(baseLeft + offset, Math.Max(workArea.Left, workArea.Right - width));
                Top = Math.Min(baseTop + offset, Math.Max(workArea.Top, workArea.Bottom - height));
                return;
            }

            Width = width;
            Height = height;

            if (hasSavedBounds &&
                IsOnScreen(savedLeft, savedTop, width, height))
            {
                Left = savedLeft;
                Top = savedTop;
            }
            else
            {
                Rect area = SystemParameters.WorkArea;
                Left = area.Right - width - 32;
                Top = area.Top + 36;
            }
        }

        private bool IsOnScreen(double left, double top, double width, double height)
        {
            Rect virtualScreen = new Rect(
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight);

            double visibleWidth = Math.Min(left + width, virtualScreen.Right) - Math.Max(left, virtualScreen.Left);
            double visibleHeight = Math.Min(top + height, virtualScreen.Bottom) - Math.Max(top, virtualScreen.Top);
            return visibleWidth >= 80 && visibleHeight >= 50;
        }

        private void ResolveDataDirectory()
        {
            string baseDirectory = IOPath.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            if (string.IsNullOrEmpty(baseDirectory))
            {
                baseDirectory = Environment.CurrentDirectory;
            }

            string preferred = IOPath.Combine(baseDirectory, "data");
            try
            {
                Directory.CreateDirectory(preferred);
                string probe = IOPath.Combine(preferred, ".write-test");
                File.WriteAllText(probe, "ok", Encoding.ASCII);
                File.Delete(probe);
                dataDirectory = preferred;
            }
            catch
            {
                dataDirectory = IOPath.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DeskNote");
                Directory.CreateDirectory(dataDirectory);
            }

            notesDirectory = IOPath.Combine(dataDirectory, "notes");
            legacyNotePath = IOPath.Combine(dataDirectory, "note.txt");
            settingsPath = IOPath.Combine(dataDirectory, "settings.ini");
            windowBoundsPath = IOPath.Combine(dataDirectory, "windows.ini");
        }

        private void LoadNote()
        {
            try
            {
                Directory.CreateDirectory(notesDirectory);

                if (!Directory.Exists(notesDirectory))
                {
                    currentText = string.Empty;
                    return;
                }

                string[] files = Directory.GetFiles(notesDirectory, "*.txt");
                if (files.Length == 0)
                {
                    string initialText = string.Empty;
                    if (File.Exists(legacyNotePath))
                    {
                        try
                        {
                            initialText = File.ReadAllText(legacyNotePath, Encoding.UTF8);
                            string migratedPath = legacyNotePath + ".migrated";
                            if (File.Exists(migratedPath))
                            {
                                File.Delete(migratedPath);
                            }
                            File.Move(legacyNotePath, migratedPath);
                        }
                        catch
                        {
                            try
                            {
                                initialText = File.ReadAllText(legacyNotePath, Encoding.UTF8);
                            }
                            catch
                            {
                            }
                        }
                    }

                    string firstId = NewNoteFileName();
                    File.WriteAllText(
                        IOPath.Combine(notesDirectory, firstId),
                        initialText,
                        new UTF8Encoding(false));
                    currentNoteId = firstId;
                }

                if (!string.IsNullOrEmpty(requestedNoteId) && IsValidNoteId(requestedNoteId))
                {
                    currentNoteId = requestedNoteId;
                }
                else if (!IsValidNoteId(currentNoteId))
                {
                    currentNoteId = NewestNoteId();
                }

                if (!IsValidNoteId(currentNoteId))
                {
                    string fallbackId = NewNoteFileName();
                    File.WriteAllText(
                        IOPath.Combine(notesDirectory, fallbackId),
                        string.Empty,
                        new UTF8Encoding(false));
                    currentNoteId = fallbackId;
                }

                notePath = IOPath.Combine(notesDirectory, currentNoteId);
                currentText = File.ReadAllText(notePath, Encoding.UTF8);
                lastKnownNoteWrite = File.GetLastWriteTimeUtc(notePath);
            }
            catch (Exception ex)
            {
                currentText = string.Empty;
                currentNoteId = null;
                LogError(ex);
            }
        }

        private bool IsValidNoteId(string id)
        {
            if (string.IsNullOrEmpty(id) ||
                !id.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
                id.IndexOfAny(IOPath.GetInvalidFileNameChars()) >= 0 ||
                id.IndexOf('\\') >= 0 ||
                id.IndexOf('/') >= 0)
            {
                return false;
            }

            return File.Exists(IOPath.Combine(notesDirectory, id));
        }

        private string NewestNoteId()
        {
            string[] files = Directory.GetFiles(notesDirectory, "*.txt");
            if (files.Length == 0)
            {
                return null;
            }

            Array.Sort(files, delegate(string left, string right)
            {
                return File.GetLastWriteTime(right).CompareTo(File.GetLastWriteTime(left));
            });

            return IOPath.GetFileName(files[0]);
        }

        private string NewNoteFileName()
        {
            string baseName = "note-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            string candidate = baseName + ".txt";
            int suffix = 1;

            while (File.Exists(IOPath.Combine(notesDirectory, candidate)))
            {
                candidate = baseName + "-" + suffix.ToString(CultureInfo.InvariantCulture) + ".txt";
                suffix++;
            }

            return candidate;
        }

        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(settingsPath))
                {
                    return;
                }

                string[] lines = File.ReadAllLines(settingsPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int equals = line.IndexOf('=');
                    if (equals <= 0)
                    {
                        continue;
                    }

                    string key = line.Substring(0, equals).Trim();
                    string value = line.Substring(equals + 1).Trim();

                    if (string.Equals(key, "x", StringComparison.OrdinalIgnoreCase))
                    {
                        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out savedLeft);
                    }
                    else if (string.Equals(key, "y", StringComparison.OrdinalIgnoreCase))
                    {
                        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out savedTop);
                    }
                    else if (string.Equals(key, "w", StringComparison.OrdinalIgnoreCase))
                    {
                        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out savedWidth);
                    }
                    else if (string.Equals(key, "h", StringComparison.OrdinalIgnoreCase))
                    {
                        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out savedHeight);
                    }
                    else if (string.Equals(key, "current", StringComparison.OrdinalIgnoreCase))
                    {
                        currentNoteId = value;
                    }

                }

                hasSavedBounds = !double.IsNaN(savedLeft) &&
                                 !double.IsNaN(savedTop) &&
                                 !double.IsNaN(savedWidth) &&
                                 !double.IsNaN(savedHeight) &&
                                 savedWidth > 0 &&
                                 savedHeight > 0;
            }
            catch (Exception ex)
            {
                LogError(ex);
            }
        }

        private void CreateTray()
        {
            try
            {
                applicationIcon = System.Drawing.Icon.ExtractAssociatedIcon(
                    System.Reflection.Assembly.GetExecutingAssembly().Location);
            }
            catch
            {
                applicationIcon = null;
            }

            trayMenu = new Forms.ContextMenuStrip();
            trayMenu.ShowImageMargin = false;

            editMenuItem = new Forms.ToolStripMenuItem("编辑便签");
            editMenuItem.ShortcutKeyDisplayString = "Alt+A+数字";
            editMenuItem.Click += delegate { Dispatcher.BeginInvoke(new Action(EnterEditMode)); };
            trayMenu.Items.Add(editMenuItem);

            saveMenuItem = new Forms.ToolStripMenuItem("保存并退出");
            saveMenuItem.ShortcutKeyDisplayString = "Alt+S+数字";
            saveMenuItem.Enabled = false;
            saveMenuItem.Click += delegate
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    NoteWindow target = FindEditingWindow();
                    if (target != null)
                    {
                        target.SaveAndExit();
                    }
                }));
            };
            trayMenu.Items.Add(saveMenuItem);

            trayMenu.Items.Add(new Forms.ToolStripSeparator());

            Forms.ToolStripMenuItem folderItem = new Forms.ToolStripMenuItem("打开便签文件夹");
            folderItem.Click += delegate { Dispatcher.BeginInvoke(new Action(OpenDataFolder)); };
            trayMenu.Items.Add(folderItem);

            startupMenuItem = new Forms.ToolStripMenuItem("开机自动启动");
            startupMenuItem.CheckOnClick = false;
            startupMenuItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ToggleStartup)); };
            trayMenu.Items.Add(startupMenuItem);

            trayMenu.Items.Add(new Forms.ToolStripSeparator());

            Forms.ToolStripMenuItem aboutItem = new Forms.ToolStripMenuItem("关于桌面便签");
            aboutItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ShowAbout)); };
            trayMenu.Items.Add(aboutItem);

            Forms.ToolStripMenuItem exitItem = new Forms.ToolStripMenuItem("退出便签");
            exitItem.Click += delegate { Dispatcher.BeginInvoke(new Action(ExitApplication)); };
            trayMenu.Items.Add(exitItem);

            trayMenu.Opening += delegate { UpdateTrayMenuState(); };

            trayIcon = new Forms.NotifyIcon();
            trayIcon.Icon = applicationIcon ?? System.Drawing.SystemIcons.Application;
            trayIcon.Text = "桌面便签 · Alt+A+数字 编辑";
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.Visible = true;
            trayIcon.DoubleClick += delegate { Dispatcher.BeginInvoke(new Action(EnterEditMode)); };
        }

        private void CreateTimers()
        {
            pinTimer = new DispatcherTimer();
            pinTimer.Interval = TimeSpan.FromMilliseconds(2800);
            pinTimer.Tick += PinTimerTick;

            settingsTimer = new DispatcherTimer();
            settingsTimer.Interval = TimeSpan.FromMilliseconds(700);
            settingsTimer.Tick += SettingsTimerTick;

            savedToastTimer = new DispatcherTimer();
            savedToastTimer.Interval = TimeSpan.FromMilliseconds(2100);
            savedToastTimer.Tick += SavedToastTimerTick;

            if (!isSecondaryWindow)
            {
                shortcutTimer = new DispatcherTimer();
                shortcutTimer.Interval = TimeSpan.FromSeconds(3);
                shortcutTimer.Tick += ShortcutTimerTick;

                digitPollTimer = new DispatcherTimer();
                digitPollTimer.Interval = TimeSpan.FromMilliseconds(40);
                digitPollTimer.Tick += DigitPollTimerTick;
            }

            pinTimer.Start();
        }

        private void RegisterEditHotkey()
        {
            hotkeyEditRegistered = Native.RegisterHotKey(
                hwnd,
                HotkeyEdit,
                Native.MOD_ALT | Native.MOD_NOREPEAT,
                Native.VK_A);

            if (!hotkeyEditRegistered)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    WpfMessageBox.Show(
                        this,
                        "快捷键 Alt+A 注册失败，可能已被其他程序占用。\r\n" +
                        "你仍然可以双击托盘里的便签图标来编辑。",
                        "桌面便签",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }));
            }
        }

        private void RegisterSaveHotkey()
        {
            if (hotkeySaveRegistered)
            {
                return;
            }

            hotkeySaveRegistered = Native.RegisterHotKey(
                hwnd,
                HotkeySave,
                Native.MOD_ALT | Native.MOD_NOREPEAT,
                Native.VK_S);
        }

        private void UnregisterSaveHotkey()
        {
            if (hotkeySaveRegistered)
            {
                Native.UnregisterHotKey(hwnd, HotkeySave);
                hotkeySaveRegistered = false;
            }
        }

        private void UnregisterAllHotkeys()
        {
            if (hotkeyEditRegistered)
            {
                Native.UnregisterHotKey(hwnd, HotkeyEdit);
                hotkeyEditRegistered = false;
            }
            UnregisterSaveHotkey();
        }

        private static int AllocateWindowNumber()
        {
            for (int number = 1; number <= 9; number++)
            {
                bool used = false;
                for (int i = 0; i < OpenWindows.Count; i++)
                {
                    if (OpenWindows[i].windowNumber == number)
                    {
                        used = true;
                        break;
                    }
                }

                if (!used)
                {
                    return number;
                }
            }

            return 0;
        }

        private static NoteWindow FindWindowByNumber(int number)
        {
            NoteWindow[] windows = OpenWindows.ToArray();
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i].windowNumber == number)
                {
                    return windows[i];
                }
            }

            return null;
        }

        private static NoteWindow FindEditingWindow()
        {
            NoteWindow[] windows = OpenWindows.ToArray();
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i].editing)
                {
                    return windows[i];
                }
            }

            return null;
        }

        private static void SetWindowNumbersVisible(bool visible)
        {
            NoteWindow[] windows = OpenWindows.ToArray();
            for (int i = 0; i < windows.Length; i++)
            {
                TextBlock label = windows[i].windowNumberText;
                if (label != null)
                {
                    label.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        private void BeginShortcutSequence(ShortcutAction action)
        {
            if (isSecondaryWindow)
            {
                return;
            }

            CancelShortcutSequence();
            pendingShortcutAction = action;
            RegisterDigitHotkeys();

            for (int i = 0; i < digitKeyWasDown.Length; i++)
            {
                digitKeyWasDown[i] = false;
            }

            if (shortcutTimer != null)
            {
                shortcutTimer.Stop();
                shortcutTimer.Start();
            }
            if (digitPollTimer != null)
            {
                digitPollTimer.Stop();
                digitPollTimer.Start();
            }

            SetWindowNumbersVisible(true);
        }

        private void CancelShortcutSequence()
        {
            pendingShortcutAction = ShortcutAction.None;
            if (shortcutTimer != null)
            {
                shortcutTimer.Stop();
            }
            if (digitPollTimer != null)
            {
                digitPollTimer.Stop();
            }

            UnregisterDigitHotkeys();
            SetWindowNumbersVisible(false);
        }

        private void ShortcutTimerTick(object sender, EventArgs e)
        {
            CancelShortcutSequence();
        }

        private void DigitPollTimerTick(object sender, EventArgs e)
        {
            if (pendingShortcutAction == ShortcutAction.None)
            {
                if (digitPollTimer != null)
                {
                    digitPollTimer.Stop();
                }
                return;
            }

            for (int digit = 1; digit <= 9; digit++)
            {
                bool down = (Native.GetAsyncKeyState(0x30 + digit) & 0x8000) != 0;
                if (down && !digitKeyWasDown[digit])
                {
                    digitKeyWasDown[digit] = true;
                    ShortcutAction action = pendingShortcutAction;
                    PerformShortcut(action, digit);
                    return;
                }

                if (!down)
                {
                    digitKeyWasDown[digit] = false;
                }
            }
        }

        private void RegisterDigitHotkeys()
        {
            UnregisterDigitHotkeys();

            for (int digit = 1; digit <= 9; digit++)
            {
                uint virtualKey = (uint)(0x30 + digit);
                Native.RegisterHotKey(
                    hwnd,
                    HotkeyDigitBase + digit,
                    Native.MOD_NOREPEAT,
                    virtualKey);
                Native.RegisterHotKey(
                    hwnd,
                    HotkeyAltDigitBase + digit,
                    Native.MOD_ALT | Native.MOD_NOREPEAT,
                    virtualKey);
            }

            digitHotkeysRegistered = true;
        }

        private void UnregisterDigitHotkeys()
        {
            if (!digitHotkeysRegistered || hwnd == IntPtr.Zero)
            {
                digitHotkeysRegistered = false;
                return;
            }

            for (int digit = 1; digit <= 9; digit++)
            {
                Native.UnregisterHotKey(hwnd, HotkeyDigitBase + digit);
                Native.UnregisterHotKey(hwnd, HotkeyAltDigitBase + digit);
            }

            digitHotkeysRegistered = false;
        }

        private static int DigitFromHotkeyId(int id)
        {
            if (id >= HotkeyDigitBase + 1 && id <= HotkeyDigitBase + 9)
            {
                return id - HotkeyDigitBase;
            }
            if (id >= HotkeyAltDigitBase + 1 && id <= HotkeyAltDigitBase + 9)
            {
                return id - HotkeyAltDigitBase;
            }

            return 0;
        }

        private void PerformShortcut(ShortcutAction action, int number)
        {
            NoteWindow target = FindWindowByNumber(number);
            CancelShortcutSequence();

            if (target == null)
            {
                return;
            }

            if (action == ShortcutAction.Edit)
            {
                target.EnterEditMode();
            }
            else if (action == ShortcutAction.SaveExit && target.editing)
            {
                target.SaveAndExit();
            }
        }

        private void ApplyIdleStyles()
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            int style = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            style |= Native.WS_EX_APPWINDOW |
                     Native.WS_EX_NOACTIVATE |
                     Native.WS_EX_TRANSPARENT;
            style &= ~Native.WS_EX_TOOLWINDOW;
            Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, style);

            Native.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                0,
                0,
                0,
                0,
                Native.SWP_NOMOVE |
                Native.SWP_NOSIZE |
                Native.SWP_NOZORDER |
                Native.SWP_NOACTIVATE |
                Native.SWP_FRAMECHANGED);

            if (root != null)
            {
                root.IsHitTestVisible = false;
            }
        }

        private void ApplyEditorStyles()
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            int style = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            style &= ~(Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW);
            style |= Native.WS_EX_APPWINDOW;
            Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, style);

            Native.SetWindowPos(
                hwnd,
                IntPtr.Zero,
                0,
                0,
                0,
                0,
                Native.SWP_NOMOVE |
                Native.SWP_NOSIZE |
                Native.SWP_NOZORDER |
                Native.SWP_NOACTIVATE |
                Native.SWP_FRAMECHANGED);

            if (root != null)
            {
                root.IsHitTestVisible = true;
            }
        }

        private void PinToDesktop()
        {
            if (hwnd == IntPtr.Zero || editing)
            {
                return;
            }

            Native.SetWindowPos(
                hwnd,
                Native.HWND_BOTTOM,
                0,
                0,
                0,
                0,
                Native.SWP_NOMOVE |
                Native.SWP_NOSIZE |
                Native.SWP_NOACTIVATE);
        }

        private void PinTimerTick(object sender, EventArgs e)
        {
            if (!editing)
            {
                PinToDesktop();
                RefreshIdleTextFromDisk();
            }
        }

        private void RefreshIdleTextFromDisk()
        {
            if (string.IsNullOrEmpty(notePath))
            {
                return;
            }

            if (isSecondaryWindow && !File.Exists(notePath))
            {
                Close();
                return;
            }

            try
            {
                DateTime writeTime = File.GetLastWriteTimeUtc(notePath);
                if (writeTime == lastKnownNoteWrite)
                {
                    return;
                }

                lastKnownNoteWrite = writeTime;
                string text = File.ReadAllText(notePath, Encoding.UTF8);
                if (text != currentText)
                {
                    currentText = text;
                    noteText.Text = text;
                }
            }
            catch
            {
            }
        }

        private void EnterEditMode()
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            if (isSecondaryWindow && !File.Exists(notePath))
            {
                Close();
                return;
            }

            if (editing)
            {
                if (noteListOpen)
                {
                    CloseNoteList();
                }
                Activate();
                ForceForeground();
                Keyboard.Focus(editor);
                return;
            }

            // Only one note is editable at a time, so typing and the save
            // shortcut stay unambiguous.
            ExitOtherEditingWindows();

            IntPtr foreground = Native.GetForegroundWindow();
            previousForeground = foreground != hwnd ? foreground : IntPtr.Zero;

            editing = true;
            ApplyEditorStyles();
            Topmost = true;
            Show();
            Activate();

            editor.Text = currentText;
            editor.CaretIndex = EditorLength;
            UpdateEditingVisuals();

            Native.SetWindowPos(
                hwnd,
                Native.HWND_TOPMOST,
                0,
                0,
                0,
                0,
                Native.SWP_NOMOVE |
                Native.SWP_NOSIZE |
                Native.SWP_NOACTIVATE |
                Native.SWP_SHOWWINDOW);

            ForceForeground();
            editor.Focus();
            Keyboard.Focus(editor);
            UpdateTrayMenuState();
        }

        private void ExitOtherEditingWindows()
        {
            NoteWindow[] windows = OpenWindows.ToArray();
            for (int i = 0; i < windows.Length; i++)
            {
                NoteWindow window = windows[i];
                if (window == this || !window.editing)
                {
                    continue;
                }

                if (window.SaveNote())
                {
                    window.ExitEditMode();
                }
            }
        }

        private void ForceForeground()
        {
            IntPtr foreground = Native.GetForegroundWindow();
            uint foregroundThread = Native.GetWindowThreadProcessId(foreground, IntPtr.Zero);
            uint currentThread = Native.GetCurrentThreadId();
            bool attached = false;

            if (foregroundThread != 0 && foregroundThread != currentThread)
            {
                attached = Native.AttachThreadInput(currentThread, foregroundThread, true);
            }

            Native.ShowWindow(hwnd, Native.SW_SHOW);
            Native.BringWindowToTop(hwnd);
            Native.SetForegroundWindow(hwnd);
            Activate();

            if (attached)
            {
                Native.AttachThreadInput(currentThread, foregroundThread, false);
            }
        }

        private void ExitEditMode()
        {
            if (!editing)
            {
                return;
            }

            editing = false;
            noteListOpen = false;
            Topmost = false;
            ApplyIdleStyles();
            UpdateEditingVisuals();
            PinToDesktop();

            SaveSettings();
            ShowSavedToast();
            RestorePreviousForeground();
            UpdateTrayMenuState();
        }

        private void RestorePreviousForeground()
        {
            IntPtr foreground = Native.GetForegroundWindow();
            IntPtr target = foreground == hwnd ? previousForeground : foreground;
            previousForeground = IntPtr.Zero;

            if (target != IntPtr.Zero &&
                target != hwnd &&
                Native.IsWindow(target) &&
                Native.IsWindowVisible(target))
            {
                Native.SetForegroundWindow(target);
            }
        }

        private void SaveAndExit()
        {
            if (!editing)
            {
                return;
            }

            if (!SaveNote())
            {
                return;
            }

            ExitEditMode();
        }

        private bool SaveNote()
        {
            try
            {
                Directory.CreateDirectory(notesDirectory);

                if (!IsValidNoteId(currentNoteId))
                {
                    currentNoteId = NewNoteFileName();
                    notePath = IOPath.Combine(notesDirectory, currentNoteId);
                }

                File.WriteAllText(notePath, editor.Text, new UTF8Encoding(false));
                currentText = editor.Text;
                lastKnownNoteWrite = File.GetLastWriteTimeUtc(notePath);
                noteText.Text = currentText;
                SaveSettings();
                UpdateEditingVisuals();
                return true;
            }
            catch (Exception ex)
            {
                LogError(ex);
                WpfMessageBox.Show(
                    this,
                    "便签保存失败。\r\n\r\n" + ex.Message +
                    "\r\n\r\n请检查 data 文件夹是否存在、是否可写。",
                    "桌面便签",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }
        }

        private void UpdateEditingVisuals()
        {
            if (editor == null)
            {
                return;
            }

            bool on = editing;
            bool menu = on && noteListOpen;

            editor.Visibility = on && !menu ? Visibility.Visible : Visibility.Collapsed;
            noteText.Visibility = !on ? Visibility.Visible : Visibility.Collapsed;
            countText.Visibility = on && !menu ? Visibility.Visible : Visibility.Collapsed;
            saveButton.Visibility = on && !menu ? Visibility.Visible : Visibility.Collapsed;
            resizeThumb.Visibility = on && !menu ? Visibility.Visible : Visibility.Collapsed;
            editHitLayer.Visibility = on && !menu ? Visibility.Visible : Visibility.Collapsed;
            editDragBar.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            menuButton.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            menuHitTarget.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            header.Cursor = on ? Cursors.SizeAll : Cursors.Arrow;

            noteListOverlay.Visibility = menu ? Visibility.Visible : Visibility.Collapsed;

            int count = EditorLength;
            countText.Text = count.ToString(CultureInfo.InvariantCulture) + " 字";

            titleText.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            accentDot.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            titleText.Text = menu ? "便签列表" : "正在编辑";
            closeWindowButton.Visibility = on ? Visibility.Visible : Visibility.Collapsed;

            bool showSaved = !on && DateTime.UtcNow < savedToastUntil;
            savedText.Visibility = showSaved ? Visibility.Visible : Visibility.Collapsed;

            if (isSecondaryWindow)
            {
                Title = Program.WindowTitle + " · 窗口 " +
                        windowNumber.ToString(CultureInfo.InvariantCulture) + " · " +
                        BuildNoteTitle(noteText.Text);
            }

            UpdatePlaceholder();
        }

        private int EditorLength
        {
            get { return editor == null || editor.Text == null ? 0 : editor.Text.Length; }
        }

        private void UpdatePlaceholder()
        {
            if (placeholder == null || editor == null)
            {
                return;
            }

            bool show = editing &&
                        EditorLength == 0 &&
                        !editor.IsKeyboardFocusWithin;
            placeholder.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        }

        private void EditorTextChanged(object sender, TextChangedEventArgs e)
        {
            if (countText != null)
            {
                countText.Text = EditorLength.ToString(CultureInfo.InvariantCulture) + " 字";
            }
            UpdatePlaceholder();
        }

        private void EditorFocusChanged(object sender, KeyboardFocusChangedEventArgs e)
        {
            UpdatePlaceholder();
        }

        private void SaveButtonClick(object sender, RoutedEventArgs e)
        {
            SaveAndExit();
        }

        private void EditHitLayerMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (editing && e.ChangedButton == MouseButton.Left)
            {
                editor.Focus();
                Keyboard.Focus(editor);
            }
        }

        private void HeaderMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!editing || e.ChangedButton != MouseButton.Left)
            {
                return;
            }

            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
            }

            ClampWindowToScreen();
            ScheduleSettingsSave();
            e.Handled = true;
        }

        private void ClampWindowToScreen()
        {
            Rect virtualScreen = new Rect(
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight);

            double visibleWidth = Math.Min(80, Width);
            double visibleHeight = Math.Min(40, Height);

            if (Left + Width < virtualScreen.Left + visibleWidth)
            {
                Left = virtualScreen.Left + visibleWidth - Width;
            }
            if (Left > virtualScreen.Right - visibleWidth)
            {
                Left = virtualScreen.Right - visibleWidth;
            }
            if (Top + Height < virtualScreen.Top + visibleHeight)
            {
                Top = virtualScreen.Top + visibleHeight - Height;
            }
            if (Top > virtualScreen.Bottom - visibleHeight)
            {
                Top = virtualScreen.Bottom - visibleHeight;
            }
        }

        private void ResizeThumbDragDelta(object sender, DragDeltaEventArgs e)
        {
            if (!editing)
            {
                return;
            }

            Width = Math.Max(MinWidth, Width + e.HorizontalChange);
            Height = Math.Max(MinHeight, Height + e.VerticalChange);
            ScheduleSettingsSave();
        }

        private void ShowSavedToast()
        {
            savedToastUntil = DateTime.UtcNow.AddSeconds(2.1);
            if (savedToastTimer != null)
            {
                savedToastTimer.Stop();
                savedToastTimer.Start();
            }
            UpdateEditingVisuals();
        }

        private void SavedToastTimerTick(object sender, EventArgs e)
        {
            savedToastTimer.Stop();
            UpdateEditingVisuals();
        }

        private void ScheduleSettingsSave()
        {
            if (!loaded || settingsTimer == null)
            {
                return;
            }

            settingsTimer.Stop();
            settingsTimer.Start();
        }

        private void SettingsTimerTick(object sender, EventArgs e)
        {
            settingsTimer.Stop();
            SaveSettings();
        }

        private void SaveSettings()
        {
            if (isSecondaryWindow)
            {
                SaveWindowBounds();
                return;
            }

            try
            {
                Directory.CreateDirectory(dataDirectory);
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("# 桌面便签设置");
                builder.AppendLine("x=" + Left.ToString("0.##", CultureInfo.InvariantCulture));
                builder.AppendLine("y=" + Top.ToString("0.##", CultureInfo.InvariantCulture));
                builder.AppendLine("w=" + Width.ToString("0.##", CultureInfo.InvariantCulture));
                builder.AppendLine("h=" + Height.ToString("0.##", CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(currentNoteId))
                {
                    builder.AppendLine("current=" + currentNoteId);
                }
                File.WriteAllText(settingsPath, builder.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                LogError(ex);
            }
        }

        private bool TryGetWindowBounds(
            string noteId,
            out double left,
            out double top,
            out double width,
            out double height)
        {
            left = 0;
            top = 0;
            width = 0;
            height = 0;

            if (string.IsNullOrEmpty(noteId) ||
                string.IsNullOrEmpty(windowBoundsPath) ||
                !File.Exists(windowBoundsPath))
            {
                return false;
            }

            try
            {
                string[] lines = File.ReadAllLines(windowBoundsPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int equals = line.IndexOf('=');
                    if (equals <= 0)
                    {
                        continue;
                    }

                    if (!string.Equals(
                            line.Substring(0, equals).Trim(),
                            noteId,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }

                    string[] parts = line.Substring(equals + 1).Split(',');
                    if (parts.Length != 4)
                    {
                        return false;
                    }

                    bool parsed =
                        double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out left) &&
                        double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out top) &&
                        double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out width) &&
                        double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out height);
                    return parsed && width > 0 && height > 0;
                }
            }
            catch (Exception ex)
            {
                LogError(ex);
            }

            return false;
        }

        private void SaveWindowBounds()
        {
            if (string.IsNullOrEmpty(windowBoundsPath) ||
                string.IsNullOrEmpty(currentNoteId))
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(dataDirectory);

                Dictionary<string, string> entries =
                    new Dictionary<string, string>(StringComparer.Ordinal);
                if (File.Exists(windowBoundsPath))
                {
                    string[] lines = File.ReadAllLines(windowBoundsPath, Encoding.UTF8);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].Trim();
                        if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        int equals = line.IndexOf('=');
                        if (equals <= 0)
                        {
                            continue;
                        }

                        string key = line.Substring(0, equals).Trim();
                        if (key.Length > 0)
                        {
                            entries[key] = line.Substring(equals + 1).Trim();
                        }
                    }
                }

                entries[currentNoteId] =
                    Left.ToString("0.##", CultureInfo.InvariantCulture) + "," +
                    Top.ToString("0.##", CultureInfo.InvariantCulture) + "," +
                    Width.ToString("0.##", CultureInfo.InvariantCulture) + "," +
                    Height.ToString("0.##", CultureInfo.InvariantCulture);

                StringBuilder builder = new StringBuilder();
                builder.AppendLine("# 便签窗口位置");
                foreach (KeyValuePair<string, string> entry in entries)
                {
                    builder.AppendLine(entry.Key + "=" + entry.Value);
                }

                File.WriteAllText(windowBoundsPath, builder.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                LogError(ex);
            }
        }

        private void LogError(Exception ex)
        {
            try
            {
                if (string.IsNullOrEmpty(dataDirectory))
                {
                    return;
                }

                Directory.CreateDirectory(dataDirectory);
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") +
                              "  " + ex.ToString() + Environment.NewLine;
                File.AppendAllText(IOPath.Combine(dataDirectory, "error.log"), line, Encoding.UTF8);
            }
            catch
            {
            }
        }

        private IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HotkeyEdit)
                {
                    BeginShortcutSequence(ShortcutAction.Edit);
                    handled = true;
                    return IntPtr.Zero;
                }

                if (id == HotkeySave)
                {
                    BeginShortcutSequence(ShortcutAction.SaveExit);
                    handled = true;
                    return IntPtr.Zero;
                }

                int number = DigitFromHotkeyId(id);
                if (number > 0)
                {
                    ShortcutAction action = pendingShortcutAction;
                    if (action != ShortcutAction.None)
                    {
                        PerformShortcut(action, number);
                    }
                    else
                    {
                        UnregisterDigitHotkeys();
                    }

                    handled = true;
                    return IntPtr.Zero;
                }
            }

            if (msg == Native.WM_APP_OPEN)
            {
                Dispatcher.BeginInvoke(new Action(EnterEditMode));
                handled = true;
                return IntPtr.Zero;
            }

            if (msg == Native.WM_APP_QUIT)
            {
                Dispatcher.BeginInvoke(new Action(ExitApplication));
                handled = true;
                return IntPtr.Zero;
            }

            if (msg == Native.WM_NCHITTEST && !editing)
            {
                handled = true;
                return new IntPtr(Native.HTTRANSPARENT);
            }

            if (msg == Native.WM_MOUSEACTIVATE && !editing)
            {
                handled = true;
                return new IntPtr(Native.MA_NOACTIVATE);
            }

            if (msg == Native.WM_SYSCOMMAND &&
                !editing &&
                (wParam.ToInt32() & 0xFFF0) == Native.SC_MINIMIZE)
            {
                handled = true;
                PinToDesktop();
                return IntPtr.Zero;
            }

            if (taskbarCreatedMessage != 0 && (uint)msg == taskbarCreatedMessage)
            {
                if (trayIcon != null)
                {
                    trayIcon.Visible = false;
                    trayIcon.Visible = true;
                }
                PinToDesktop();
                handled = true;
                return IntPtr.Zero;
            }

            return IntPtr.Zero;
        }

        private void UpdateTrayMenuState()
        {
            if (editMenuItem == null)
            {
                return;
            }

            editMenuItem.Text = editing ? "继续编辑便签" : "编辑便签";
            saveMenuItem.Enabled = FindEditingWindow() != null;
            startupMenuItem.Checked = IsStartupEnabled();
        }

        private string BuildStartupCommand()
        {
            string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
            string baseDirectory = IOPath.GetDirectoryName(exePath);
            string launcherExePath = IOPath.Combine(baseDirectory, "启动便签.exe");
            string launcherVbsPath = IOPath.Combine(baseDirectory, "启动便签.vbs");
            string wscriptPath = IOPath.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                "wscript.exe");

            if (File.Exists(launcherExePath))
            {
                return "\"" + launcherExePath + "\"";
            }

            // Fallback for systems where the exe launcher is unavailable.
            if (File.Exists(launcherVbsPath) && File.Exists(wscriptPath))
            {
                return "\"" + wscriptPath + "\" \"" + launcherVbsPath + "\"";
            }

            return "\"" + exePath + "\" --startup";
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    string value = key.GetValue(RunValueName) as string;
                    return !string.IsNullOrEmpty(value);
                }
            }
            catch
            {
                return false;
            }
        }

        private void ToggleStartup()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (key == null)
                    {
                        throw new InvalidOperationException("无法打开启动项注册表。");
                    }

                    if (IsStartupEnabled())
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                    else
                    {
                        key.SetValue(RunValueName, BuildStartupCommand(), RegistryValueKind.String);
                    }
                }
            }
            catch (Exception ex)
            {
                LogError(ex);
                WpfMessageBox.Show(
                    this,
                    "设置开机启动失败。\r\n\r\n" + ex.Message,
                    "桌面便签",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            UpdateTrayMenuState();
        }

        private void OpenDataFolder()
        {
            try
            {
                Directory.CreateDirectory(dataDirectory);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + dataDirectory + "\"");
            }
            catch (Exception ex)
            {
                LogError(ex);
                WpfMessageBox.Show(
                    this,
                    "无法打开便签文件夹。\r\n\r\n" + ex.Message,
                    "桌面便签",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private void ShowAbout()
        {
            WpfMessageBox.Show(
                this,
                "桌面便签 1.0（全透明版）\r\n\r\n" +
                "Alt+A + 数字    编辑对应窗口\r\n" +
                "Alt+S + 数字    保存并退出对应窗口\r\n\r\n" +
                "按 Alt+A 或 Alt+S 后，各窗口会短暂显示编号。\r\n" +
                "不编辑时，便签完全透明并鼠标穿透，\r\n" +
                "不会影响桌面图标和其他窗口的操作。\r\n\r\n" +
                "便签内容保存在：\r\n" + notePath,
                "桌面便签",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void ExitApplication()
        {
            if (reallyExit)
            {
                return;
            }

            if (editing && !SaveNote())
            {
                return;
            }

            reallyExit = true;
            SaveSettings();
            UnregisterAllHotkeys();

            if (pinTimer != null)
            {
                pinTimer.Stop();
            }
            if (settingsTimer != null)
            {
                settingsTimer.Stop();
            }
            if (savedToastTimer != null)
            {
                savedToastTimer.Stop();
            }

            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
                trayIcon = null;
            }

            Close();
        }

        public void DisposeResources()
        {
            if (pinTimer != null)
            {
                pinTimer.Stop();
                pinTimer = null;
            }
            if (settingsTimer != null)
            {
                settingsTimer.Stop();
                settingsTimer = null;
            }
            if (savedToastTimer != null)
            {
                savedToastTimer.Stop();
                savedToastTimer = null;
            }
            if (shortcutTimer != null)
            {
                shortcutTimer.Stop();
                shortcutTimer = null;
            }
            if (digitPollTimer != null)
            {
                digitPollTimer.Stop();
                digitPollTimer = null;
            }

            UnregisterDigitHotkeys();

            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                trayIcon.Dispose();
                trayIcon = null;
            }

            if (trayMenu != null)
            {
                trayMenu.Dispose();
                trayMenu = null;
            }

            if (applicationIcon != null)
            {
                applicationIcon.Dispose();
                applicationIcon = null;
            }

            if (hwndSource != null)
            {
                hwndSource.RemoveHook(WindowProc);
                hwndSource = null;
            }
        }
    }
}
