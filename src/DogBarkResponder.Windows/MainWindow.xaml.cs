using System.ComponentModel;
using System.IO;
using System.Windows;
using DogBarkResponder.Core.Audio;
using DogBarkResponder.Core.Configuration;
using DogBarkResponder.Core.Detection;
using DogBarkResponder.Core.History;
using DogBarkResponder.Core.Playback;
using DogBarkResponder.Windows.Services;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace DogBarkResponder.Windows;

public partial class MainWindow : Window
{
    private const int MaxLogItems = 200;

    private readonly SettingsStore _settingsStore = new(SettingsStore.GetDefaultPath());
    private readonly TriggerHistoryStore _triggerHistoryStore = new(TriggerHistoryStore.GetDefaultPath());
    private readonly AudioPreprocessor _preprocessor = new();
    private readonly object _bufferGate = new();
    private Forms.NotifyIcon? _notifyIcon;
    private AppSettings _settings = new();
    private string _activeInputDeviceName = "默认输入设备";
    private string _activeOutputDeviceName = "系统默认输出";
    private IAudioCapture? _capture;
    private IResponsePlayer? _player;
    private IBarkDetector? _detector;
    private BarkDetectionEngine? _engine;
    private FloatRingBuffer? _ringBuffer;
    private CancellationTokenSource? _listeningCts;
    private Task? _detectionTask;
    private bool _isStopping;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        StateChanged += MainWindow_StateChanged;
        Closing += MainWindow_Closing;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        ConfigureTrayIcon();
        _settings = await _settingsStore.LoadAsync(CancellationToken.None);
        ThresholdSlider.Value = _settings.Detection.Threshold;
        ResponseAudioPathTextBox.Text = _settings.Audio.ResponseAudioPath;
        RefreshInputDevices();
        RefreshOutputDevices();
        await LoadTriggerHistoryAsync();
        SetStatus("空闲");
    }

    private void ConfigureTrayIcon()
    {
        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "犬吠回应器",
            Visible = true,
            ContextMenuStrip = new Forms.ContextMenuStrip()
        };

        _notifyIcon.ContextMenuStrip.Items.Add("显示", null, (_, _) => ShowFromTray());
        _notifyIcon.ContextMenuStrip.Items.Add("退出", null, async (_, _) =>
        {
            await StopListeningAsync();
            _notifyIcon.Visible = false;
            Close();
        });
        _notifyIcon.DoubleClick += (_, _) => ShowFromTray();
    }

    private void RefreshInputDevices()
    {
        using var capture = new WasapiAudioCapture();
        var devices = capture.ListInputDevices();
        InputDeviceComboBox.ItemsSource = devices;

        var selectedDevice = devices.FirstOrDefault(device => device.Id == _settings.Audio.InputDeviceId)
            ?? devices.FirstOrDefault(device => device.IsDefault)
            ?? devices.FirstOrDefault();

        InputDeviceComboBox.SelectedValue = selectedDevice?.Id;
    }

    private void RefreshOutputDevices()
    {
        using var capture = new WasapiAudioCapture();
        var devices = capture.ListOutputDevices();
        OutputDeviceComboBox.ItemsSource = devices;

        var selectedId = _settings.Audio.OutputDeviceId ?? string.Empty;
        var selectedDevice = devices.FirstOrDefault(device => device.Id == selectedId)
            ?? devices.FirstOrDefault(device => string.IsNullOrEmpty(device.Id))
            ?? devices.FirstOrDefault(device => device.IsDefault)
            ?? devices.FirstOrDefault();

        OutputDeviceComboBox.SelectedValue = selectedDevice?.Id ?? string.Empty;
    }

    private async void StartButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await StartListeningAsync();
        }
        catch (Exception ex)
        {
            AddLog($"启动失败: {ex.Message}");
            System.Windows.MessageBox.Show(this, ex.Message, "启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
            await StopListeningAsync();
        }
    }

    private async Task StartListeningAsync()
    {
        if (_listeningCts is not null)
        {
            return;
        }

        ReadSettingsFromUi();
        _activeInputDeviceName = GetSelectedDeviceName(InputDeviceComboBox, "默认输入设备");
        _activeOutputDeviceName = GetSelectedDeviceName(OutputDeviceComboBox, "系统默认输出");
        await _settingsStore.SaveAsync(_settings, CancellationToken.None);

        var modelPath = Path.Combine(AppContext.BaseDirectory, "models", "yamnet.onnx");
        var classMapPath = Path.Combine(AppContext.BaseDirectory, "models", "class_map.csv");
        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException("缺少 models/yamnet.onnx。请先添加与 YAMNet 兼容的 ONNX 模型再开始监听。", modelPath);
        }

        if (!File.Exists(classMapPath))
        {
            throw new FileNotFoundException("缺少 models/class_map.csv。", classMapPath);
        }

        _listeningCts = new CancellationTokenSource();
        _ringBuffer = new FloatRingBuffer(_settings.Detection.WindowSampleCount);
        _capture = new WasapiAudioCapture();
        _player = new WaveResponsePlayer(_settings.Audio.ResponseAudioPath, _settings.Audio.OutputDeviceId);
        _detector = new OnnxBarkDetector(modelPath, classMapPath, _settings.Detection);
        _engine = new BarkDetectionEngine(_detector, _player, _settings.Detection);

        _capture.FrameCaptured += Capture_FrameCaptured;
        await _capture.StartAsync(_settings.Audio.InputDeviceId, _listeningCts.Token);
        _detectionTask = Task.Run(() => DetectionLoopAsync(_listeningCts.Token));

        StartButton.IsEnabled = false;
        StopButton.IsEnabled = true;
        SetStatus("监听中");
        AddLog("监听已开始。");
    }

    private async void StopButton_Click(object sender, RoutedEventArgs e)
    {
        await StopListeningAsync();
    }

    private async Task StopListeningAsync()
    {
        if (_listeningCts is null || _isStopping)
        {
            return;
        }

        _isStopping = true;
        _listeningCts.Cancel();

        if (_capture is not null)
        {
            _capture.FrameCaptured -= Capture_FrameCaptured;
            await _capture.StopAsync(CancellationToken.None);
            await _capture.DisposeAsync();
            _capture = null;
        }

        if (_detectionTask is not null)
        {
            try
            {
                await _detectionTask;
            }
            catch (OperationCanceledException)
            {
            }

            _detectionTask = null;
        }

        if (_detector is IDisposable disposableDetector)
        {
            disposableDetector.Dispose();
        }

        _detector = null;
        _engine = null;
        _player = null;
        _ringBuffer = null;
        _listeningCts.Dispose();
        _listeningCts = null;
        _isStopping = false;

        StartButton.IsEnabled = true;
        StopButton.IsEnabled = false;
        SetStatus("空闲");
        AddLog("监听已停止。");
    }

    private void Capture_FrameCaptured(object? sender, RawAudioFrame frame)
    {
        if (_ringBuffer is null)
        {
            return;
        }

        var samples = _preprocessor.ConvertAndResample(frame.Data, frame.Format, _settings.Detection.WindowSampleRate);
        lock (_bufferGate)
        {
            _ringBuffer.Write(samples);
        }
    }

    private async Task DetectionLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_settings.Detection.DetectionInterval);
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            if (_engine is null || _ringBuffer is null)
            {
                continue;
            }

            float[] window;
            lock (_bufferGate)
            {
                window = _ringBuffer.ReadLatest(_settings.Detection.WindowSampleCount);
            }

            var decision = await _engine.ProcessAsync(window, DateTimeOffset.Now, cancellationToken);
            if (decision.Detection is null)
            {
                continue;
            }

            Exception? triggerHistoryError = null;
            if (decision.PlaybackTriggered)
            {
                var record = new TriggerHistoryRecord(
                    TriggeredAt: decision.Detection.CapturedAt,
                    Label: decision.Detection.Label,
                    Score: decision.Detection.Score,
                    ResponseAudioPath: _settings.Audio.ResponseAudioPath,
                    InputDeviceName: _activeInputDeviceName,
                    OutputDeviceName: _activeOutputDeviceName);

                try
                {
                    await _triggerHistoryStore.AppendAsync(record, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    triggerHistoryError = ex;
                }
            }

            await Dispatcher.InvokeAsync(() =>
            {
                var marker = decision.PlaybackTriggered ? "触发" : "扫描";
                AddLog($"{marker}: {GetDetectionDisplayLabel(decision.Detection.Label)} {decision.Detection.Score:P0}");
                if (decision.PlaybackTriggered)
                {
                    SetStatus("已播放回应音频");
                }

                if (triggerHistoryError is not null)
                {
                    AddLog($"触发历史写入失败: {triggerHistoryError.Message}");
                }
            });
        }
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "音频文件 (*.wav;*.mp3)|*.wav;*.mp3|所有文件 (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) == true)
        {
            ResponseAudioPathTextBox.Text = dialog.FileName;
        }
    }

    private void ThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ThresholdValueTextBlock is not null)
        {
            ThresholdValueTextBlock.Text = e.NewValue.ToString("0.00");
        }
    }

    private void ReadSettingsFromUi()
    {
        _settings.Audio.InputDeviceId = InputDeviceComboBox.SelectedValue as string;
        var outputDeviceId = OutputDeviceComboBox.SelectedValue as string;
        _settings.Audio.OutputDeviceId = string.IsNullOrWhiteSpace(outputDeviceId) ? null : outputDeviceId;
        _settings.Audio.ResponseAudioPath = string.IsNullOrWhiteSpace(ResponseAudioPathTextBox.Text)
            ? "assets/response.wav"
            : ResponseAudioPathTextBox.Text.Trim();
        _settings.Detection.Threshold = (float)ThresholdSlider.Value;
    }

    private async Task LoadTriggerHistoryAsync()
    {
        var records = await _triggerHistoryStore.LoadRecentAsync(MaxLogItems, CancellationToken.None);
        foreach (var record in records.Reverse())
        {
            AddLog($"触发: {GetDetectionDisplayLabel(record.Label)} {record.Score:P0}，输出设备：{record.OutputDeviceName}", record.TriggeredAt);
        }
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            Hide();
        }
    }

    private async void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        await StopListeningAsync();
        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void SetStatus(string status)
    {
        StatusTextBlock.Text = status;
        if (_notifyIcon is not null)
        {
            var trayText = $"犬吠回应器 - {status}";
            _notifyIcon.Text = trayText[..Math.Min(63, trayText.Length)];
        }
    }

    private static string GetSelectedDeviceName(System.Windows.Controls.Primitives.Selector selector, string fallback) =>
        selector.SelectedItem is AudioDeviceInfo device ? device.Name : fallback;

    private static string GetDetectionDisplayLabel(string label) =>
        label switch
        {
            "Dog" => "犬",
            "Bark" => "犬吠",
            "Yip" => "短促犬吠",
            "Howl" => "嚎叫",
            "Bow-wow" => "汪汪声",
            "Growling" => "低吼",
            "Whimper (dog)" => "呜咽（犬）",
            _ => label
        };

    private void AddLog(string message, DateTimeOffset? timestamp = null)
    {
        var line = $"{(timestamp ?? DateTimeOffset.Now).ToLocalTime():yyyy-MM-dd HH:mm:ss}  {message}";
        LogListBox.Items.Insert(0, line);

        while (LogListBox.Items.Count > MaxLogItems)
        {
            LogListBox.Items.RemoveAt(LogListBox.Items.Count - 1);
        }
    }
}
