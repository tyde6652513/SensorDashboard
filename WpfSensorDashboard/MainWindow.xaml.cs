using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace WpfSensorDashboard
{
    public partial class MainWindow : Window
    {
        // ── Simu 模擬參數 ─────────────────────────────────────────────────
        private const int SimuStep            = 150;
        private const int SimuRateOneSecond   = 60;

        // ── Named Pipe 設定 ───────────────────────────────────────────────
        private const string PipeName = "TPStudioSensorPipe";

        // ── RawData 範圍 DependencyProperty ──────────────────────────────
        public static readonly DependencyProperty RawDataMaxProperty =
            DependencyProperty.Register("RawDataMax", typeof(int), typeof(MainWindow),
                new PropertyMetadata(13000));

        public int RawDataMax
        {
            get { return (int)GetValue(RawDataMaxProperty); }
            set { SetValue(RawDataMaxProperty, value); }
        }

        public static readonly DependencyProperty RawDataMinProperty =
            DependencyProperty.Register("RawDataMin", typeof(int), typeof(MainWindow),
                new PropertyMetadata(0));

        public int RawDataMin
        {
            get { return (int)GetValue(RawDataMinProperty); }
            set { SetValue(RawDataMinProperty, value); }
        }

        // ── 照度檔位範圍 DependencyProperty ──────────────────────────────
        public static readonly DependencyProperty LightLevelMinProperty =
            DependencyProperty.Register("LightLevelMin", typeof(int), typeof(MainWindow),
                new PropertyMetadata(1));

        public int LightLevelMin
        {
            get { return (int)GetValue(LightLevelMinProperty); }
            set { SetValue(LightLevelMinProperty, value); }
        }

        public static readonly DependencyProperty LightLevelMaxProperty =
            DependencyProperty.Register("LightLevelMax", typeof(int), typeof(MainWindow),
                new PropertyMetadata(3));

        public int LightLevelMax
        {
            get { return (int)GetValue(LightLevelMaxProperty); }
            set { SetValue(LightLevelMaxProperty, value); }
        }

        // ── Simu 模式欄位 ─────────────────────────────────────────────────
        private DispatcherTimer _simuTimer;
        private readonly double[] _simuValues     = new double[3];
        private readonly int[]  _simuLightLevels = new int[3];
        private readonly Random _random = new Random();

        // ── Monitor 模式欄位 ──────────────────────────────────────────────
        private Thread _pipeThread;
        private volatile bool _monitorRunning;
        private volatile NamedPipeClientStream _currentClientPipe;

        /// <summary>
        /// true  = 收到 pipe 資料後更新面板（Monitor 模式）。
        /// false = 繼續讀取 pipe 以防 buffer 填滿，但不更新面板（Simu 模式）。
        /// </summary>
        private volatile bool _applyPipeData = true;

        /// <summary>Pipe 是否已成功連上 Server（Connect 成功後才為 true）</summary>
        private volatile bool _isPipeConnected = false;

        // ── 燈號閃爍 ──────────────────────────────────────────────────────
        private DispatcherTimer _blinkTimer;
        private bool _blinkState;

        // ─────────────────────────────────────────────────────────────────

        public MainWindow()
        {
            InitializeComponent();
            StateChanged += (_, __) => UpdateMaximizeIcon();
        }

        // ── 視窗關閉 ──────────────────────────────────────────────────────
        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            if (_simuTimer != null) _simuTimer.Stop();
            StopMonitorMode();
            Application.Current.Shutdown();
        }

        // ── 最大化 / 還原 ─────────────────────────────────────────────────
        // 最大化圖示：視窗框 + 標題列（代表「可放大」）
        private const string IconMaximize = "M 1,1 L 15,1 L 15,15 L 1,15 Z  M 1,4.5 L 15,4.5";
        // 還原圖示：兩個交疊視窗（代表「可縮小」）
        private const string IconRestore  =
            "M 5,1 L 15,1 L 15,11  M 5,4 L 15,4" +   // 後層視窗（右上角）
            " M 1,5 L 11,5 L 11,15 L 1,15 Z  M 1,8 L 11,8"; // 前層視窗

        private void MaximizeButton_Click(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Normal)
                WindowState = WindowState.Maximized;
            else
                WindowState = WindowState.Normal;

            UpdateMaximizeIcon();
        }

        private void UpdateMaximizeIcon()
        {
            if (MaxIconPath == null) return;
            MaxIconPath.Data = Geometry.Parse(
                WindowState == WindowState.Maximized ? IconRestore : IconMaximize);
        }

        // ── 拖曳視窗 ──────────────────────────────────────────────────────
        private void TopBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var original = e.OriginalSource as DependencyObject;
            if (original != null && IsInteractiveElement(original))
                return;
            DragMove();
        }

        // ── Alt+A 切換 Range 輸入欄 ───────────────────────────────────────
        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.System && e.SystemKey == Key.A)
            {
                RangePanel.Visibility = RangePanel.Visibility == Visibility.Visible
                    ? Visibility.Collapsed
                    : Visibility.Visible;
                e.Handled = true;
            }
        }

        // ════════════════════════════════════════════════════════════════
        // ComboBox 切換
        // ════════════════════════════════════════════════════════════════
        private void ModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var combo = (ComboBox)sender;
            if (combo.SelectedIndex == 1) // Simu
            {
                // pipe 保持連線繼續讀取（防止 Server buffer 填滿），只停止更新面板
                _applyPipeData = false;
                SetConnectionState(ConnectionState.Idle);
                StartSimulation();
            }
            else // Monitor Tool
            {
                StopSimulation();
                _applyPipeData = true;

                if (!_monitorRunning)
                {
                    // pipe thread 已結束（例如 Server 中途斷線），重新啟動
                    StartMonitorMode();
                }
                else
                {
                    // pipe thread 仍在執行，只需更新 UI 狀態
                    SetConnectionState(_isPipeConnected
                        ? ConnectionState.Connected
                        : ConnectionState.Searching);
                }
            }
        }

        // ════════════════════════════════════════════════════════════════
        // Simu 模式
        // ════════════════════════════════════════════════════════════════
        private void StartSimulation()
        {
            double range = RawDataMax - RawDataMin;
            for (int i = 0; i < 3; i++)
            {
                _simuValues[i]      = RawDataMin + _random.NextDouble() * range;
                _simuLightLevels[i] = LightLevelMin;
            }

            if (_simuTimer == null)
            {
                _simuTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(1000.0 / SimuRateOneSecond)
                };
                _simuTimer.Tick += SimuTimer_Tick;
            }
            _simuTimer.Start();
        }

        private void StopSimulation()
        {
            if (_simuTimer != null) _simuTimer.Stop();
        }

        private void SimuTimer_Tick(object sender, EventArgs e)
        {
            for (int i = 0; i < 3; i++)
            {
                _simuValues[i] += SimuStep;
                if (_simuValues[i] > RawDataMax)
                {
                    _simuValues[i] = RawDataMin;
                    _simuLightLevels[i]++;
                    if (_simuLightLevels[i] > LightLevelMax)
                        _simuLightLevels[i] = LightLevelMin;
                }
            }

            CardB.RawData    = ((int)_simuValues[0]).ToString();
            CardG.RawData    = ((int)_simuValues[1]).ToString();
            CardR.RawData    = ((int)_simuValues[2]).ToString();
            CardB.LightLevel = _simuLightLevels[0].ToString();
            CardG.LightLevel = _simuLightLevels[1].ToString();
            CardR.LightLevel = _simuLightLevels[2].ToString();
        }

        // ════════════════════════════════════════════════════════════════
        // Monitor 模式（Named Pipe Client）
        // ════════════════════════════════════════════════════════════════
        private void StartMonitorMode()
        {
            _monitorRunning = true;
            SetConnectionState(ConnectionState.Searching);

            _pipeThread = new Thread(PipeClientLoop) { IsBackground = true };
            _pipeThread.Start();
        }

        private void StopMonitorMode()
        {
            _monitorRunning = false;
            NamedPipeClientStream pipe = _currentClientPipe;
            if (pipe != null)
                try { pipe.Close(); } catch { }

            SetConnectionState(ConnectionState.Idle);
        }

        // ── Pipe 接收迴圈（背景執行緒）───────────────────────────────────
        private void PipeClientLoop()
        {
            while (_monitorRunning)
            {
                NamedPipeClientStream pipe = null;
                try
                {
                    pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.In);
                    _currentClientPipe = pipe;

                    // 嘗試連線，1 秒 timeout，失敗則 continue 重試
                    try
                    {
                        pipe.Connect(1000);
                    }
                    catch (TimeoutException)
                    {
                        continue;
                    }

                    if (!_monitorRunning) break;

                    _isPipeConnected = true;
                    Dispatcher.BeginInvoke(new Action(() =>
                        SetConnectionState(ConnectionState.Connected)));

                    var reader = new StreamReader(pipe);
                    string line;
                    while (_monitorRunning && (line = reader.ReadLine()) != null)
                    {
                        if (_applyPipeData)
                            ParseAndUpdate(line);
                        // else：Simu 模式中，持續讀取以避免 Server buffer 填滿，但不更新面板
                    }
                }
                catch (ObjectDisposedException) { }
                catch (IOException) { }
                finally
                {
                    _isPipeConnected = false;
                    _currentClientPipe = null;
                    if (pipe != null)
                        try { pipe.Dispose(); } catch { }
                }

                if (_monitorRunning)
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                        SetConnectionState(ConnectionState.Searching)));
                    Thread.Sleep(500);
                }
            }
        }

        // ── 解析一行 CSV 並更新 UI ────────────────────────────────────────
        private void ParseAndUpdate(string line)
        {
            var parts = line.Split(',');
            if (parts.Length != 6) return;

            int r, g, b, lr, lg, lb;
            if (!int.TryParse(parts[0], out r)  ||
                !int.TryParse(parts[1], out g)  ||
                !int.TryParse(parts[2], out b)  ||
                !int.TryParse(parts[3], out lr) ||
                !int.TryParse(parts[4], out lg) ||
                !int.TryParse(parts[5], out lb))
                return;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                CardB.RawData    = r.ToString();
                CardG.RawData    = g.ToString();
                CardR.RawData    = b.ToString();
                CardB.LightLevel = lr.ToString();
                CardG.LightLevel = lg.ToString();
                CardR.LightLevel = lb.ToString();
            }));
        }

        // ════════════════════════════════════════════════════════════════
        // 連線狀態燈號
        // ════════════════════════════════════════════════════════════════
        private enum ConnectionState { Idle, Searching, Connected }

        private void SetConnectionState(ConnectionState state)
        {
            switch (state)
            {
                case ConnectionState.Idle:
                    StatusPanel.Visibility = Visibility.Collapsed;
                    StopBlink();
                    break;

                case ConnectionState.Searching:
                    StatusPanel.Visibility = Visibility.Visible;
                    StatusText.Text = "Searching TP Studio......";
                    StartBlink();
                    break;

                case ConnectionState.Connected:
                    StatusPanel.Visibility = Visibility.Visible;
                    StatusText.Text = "Connect";
                    StopBlink();
                    StatusLight.Opacity = 1.0;
                    break;
            }
        }

        private void StartBlink()
        {
            if (_blinkTimer == null)
            {
                _blinkTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(500)
                };
                _blinkTimer.Tick += (s, e) =>
                {
                    _blinkState = !_blinkState;
                    StatusLight.Opacity = _blinkState ? 1.0 : 0.0;
                };
            }
            _blinkState = true;
            StatusLight.Opacity = 1.0;
            _blinkTimer.Start();
        }

        private void StopBlink()
        {
            if (_blinkTimer != null) _blinkTimer.Stop();
        }

        // ════════════════════════════════════════════════════════════════
        // Range TextBox 驗證
        // ════════════════════════════════════════════════════════════════
        private void RangeTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }

        private void RangeTextBox_Pasting(object sender, DataObjectPastingEventArgs e)
        {
            if (e.DataObject.GetDataPresent(typeof(string)))
            {
                var text = (string)e.DataObject.GetData(typeof(string));
                if (!text.All(char.IsDigit))
                    e.CancelCommand();
            }
            else
            {
                e.CancelCommand();
            }
        }

        private void RangeTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            var tb = (TextBox)sender;
            int value;
            if (int.TryParse(tb.Text, out value))
            {
                int clamped = Math.Max(0, Math.Min(65535, value));
                if (clamped != value)
                    tb.Text = clamped.ToString();
            }
            else
            {
                tb.Text = (tb.Name == "MaxTextBox" ? RawDataMax : RawDataMin).ToString();
            }
        }

        private void LvlTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            var tb = (TextBox)sender;
            int value;
            if (int.TryParse(tb.Text, out value))
            {
                int clamped = Math.Max(1, Math.Min(100, value));
                if (clamped != value)
                    tb.Text = clamped.ToString();
            }
            else
            {
                tb.Text = (tb.Name == "LvlMaxTextBox" ? LightLevelMax : LightLevelMin).ToString();
            }
        }

        // ════════════════════════════════════════════════════════════════
        // 工具方法
        // ════════════════════════════════════════════════════════════════
        private static bool IsInteractiveElement(DependencyObject source)
        {
            return FindAncestor<ButtonBase>(source) != null ||
                   FindAncestor<ComboBox>(source) != null ||
                   FindAncestor<ComboBoxItem>(source) != null ||
                   FindAncestor<TextBoxBase>(source) != null ||
                   FindAncestor<Selector>(source) != null ||
                   FindAncestor<ScrollBar>(source) != null ||
                   FindAncestor<Slider>(source) != null;
        }

        private static T FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T)
                    return (T)current;
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }
    }
}
